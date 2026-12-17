using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// "성장" 탭 내용 (UI v1, 05_ui_design.md): 위에 [원 강화]·[SP 강화] 탭 칩과 강화 횟수 분절 버튼(×1·×10·최대),
    /// 아래에 스탯 줄 목록 — 줄마다 아이콘 칸, 이름·레벨, 지금 값 → 다음 값, 비용이 붙은 강화 버튼 (01_game_design §4·§13).
    /// 장비·뽑기·도감 탭은 2단계에서 아래 탭 바에 열린다.
    /// </summary>
    public sealed class UpgradePanel
    {
        enum Tab
        {
            Won,
            Sp,
        }

        sealed class Row
        {
            public RectTransform Root;
            public Text Name;
            public Text Value;
            public Ui.ButtonParts Button;
            public Image CostIcon;
            public Image Flash;
            public float FlashLeft;
            public bool Known;
            public bool WasActive;
            public float LayoutScale;
        }

        const float RowHeight = 46;
        const float RowGap = 3;
        const float HeaderHeight = 32;
        const float SpHeaderHeight = 24;
        const float AmountWidth = 122;
        const float FlashTime = 0.15f;
        /// <summary>비용 아이콘 아래 끝 (버튼 아래에서): 버튼 아래 턱(2px) 바로 위.</summary>
        const float CostIconY = 3;

        static readonly Color ChipOnText = new Color32(58, 32, 14, 255);
        static readonly Color CantAfford = new Color32(255, 128, 120, 255);

        static readonly StatId[] WonOrder =
        {
            StatId.Atk, StatId.Hp, StatId.CritRate, StatId.CritDmg, StatId.AtkSpeed, StatId.MoveSpeed, StatId.WonGain, StatId.ExpGain,
        };

        static readonly SpStatId[] SpOrder = { SpStatId.Atk, SpStatId.Hp, SpStatId.CritDmg };

        readonly GameSession session;
        readonly RectTransform wonList;
        readonly RectTransform spList;
        readonly ScrollRect scroll;
        readonly Row[] wonRows = new Row[WonOrder.Length];
        readonly Row[] spRows = new Row[SpOrder.Length];
        readonly Ui.ButtonParts wonTab;
        readonly Ui.ButtonParts spTab;
        readonly Image spBadge;
        readonly Image[] amountOn = new Image[3];
        readonly Text[] amountLabels = new Text[3];
        readonly Text spHeader;

        Tab tab = Tab.Won;
        BuyAmount amount = BuyAmount.One;

        public UpgradePanel(GameSession session, RectTransform parent, float width, float height)
        {
            this.session = session;
            var panel = Ui.TopLeft(Ui.Rect(parent, "UpgradePanel"), 0, 0, width, height);

            // 목록을 바꾸는 탭 칩 (그림은 24px, 누르는 범위는 머리 줄 32px 전체)
            wonTab = Chip(panel, "WonTab", "원 강화", () => SetTab(Tab.Won));
            Ui.TopLeft(wonTab.Image.rectTransform, 6, 4, 74, 24);
            spTab = Chip(panel, "SpTab", "SP 강화", () => SetTab(Tab.Sp));
            Ui.TopLeft(spTab.Image.rectTransform, 84, 4, 86, 24);
            // 남은 SP가 있는데 원 강화 탭에 있으면 SP 칩에 "!" (보스 버튼과 같은 자리, 깜박이지 않음 — 깜박임은 지금 할 일인 보스 버튼만)
            spBadge = UiSkin.Icon(spTab.Image.rectTransform, "Badge", "badge");
            var sb = spBadge.rectTransform;
            sb.anchorMin = sb.anchorMax = new Vector2(1f, 1f);
            sb.pivot = new Vector2(0.5f, 0.5f);
            sb.anchoredPosition = new Vector2(-3, -3);
            spBadge.enabled = false;

            // 강화 횟수: 한 덩어리 분절 버튼 (탭 칩과 같은 무게로 겹쳐 보이지 않게, 고른 칸만 금색). 누르는 범위는 칸마다 40×32
            var seg = UiSkin.Frame(panel, "Amount", "pill");
            Ui.TopRight(seg.rectTransform, 6, 6, AmountWidth, 20);
            float segLeft = width - 6 - AmountWidth;
            string[] labels = { "×1", "×10", "최대" };
            for (int i = 0; i < 3; i++)
            {
                var a = (BuyAmount)i;
                amountOn[i] = UiSkin.Frame(seg.rectTransform, "On" + i, "chip_on");
                Ui.TopLeft(amountOn[i].rectTransform, 2 + 40 * i, 2, 38, 16);
                amountLabels[i] = Ui.Label(seg.rectTransform, "Label" + i, 10, Ui.SubText, TextAnchor.MiddleCenter, bold: true, shadow: false);
                Ui.TopLeft(amountLabels[i].rectTransform, 2 + 40 * i, 2, 38, 16);
                amountLabels[i].text = labels[i];
                var hit = Ui.Box(panel, "AmountHit" + i, new Color(0, 0, 0, 0), raycast: true);
                Ui.TopLeft(hit.rectTransform, segLeft + 1 + 40 * i, 0, 40, HeaderHeight);
                var button = hit.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() =>
                {
                    amount = a;
                    Refresh();
                });
            }

            // 스크롤 목록
            var viewport = Ui.Box(panel, "Viewport", new Color(0, 0, 0, 0), raycast: true).rectTransform;
            Ui.TopLeft(viewport, 0, HeaderHeight + 2, width, height - HeaderHeight - 2);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.TopLeft(Ui.Rect(viewport, "Content"), 0, 0, width, 10);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20;

            wonList = Ui.TopLeft(Ui.Rect(content, "WonList"), 0, 0, width, 10);
            for (int i = 0; i < WonOrder.Length; i++)
            {
                var id = WonOrder[i];
                wonRows[i] = MakeRow(wonList, i, width, "ico_stat_" + StatKeys.Key(id), "ico_coin", () => session.Buy(id, amount));
            }

            spList = Ui.TopLeft(Ui.Rect(content, "SpList"), 0, 0, width, 10);
            spHeader = Ui.Label(spList, "SpHeader", 12, Ui.Text, TextAnchor.MiddleLeft, bold: true);
            Ui.TopLeft(spHeader.rectTransform, 12, 2, width - 24, 20);
            for (int i = 0; i < SpOrder.Length; i++)
            {
                var id = SpOrder[i];
                spRows[i] = MakeRow(spList, i, width, "ico_stat_" + StatKeys.Key(id), "ico_sp", () => session.SpendSp(id, SpCount()),
                    topOffset: SpHeaderHeight);
            }

            SetTab(Tab.Won);
        }

        static Ui.ButtonParts Chip(RectTransform parent, string name, string label, UnityAction onClick)
        {
            var chip = UiSkin.Button(parent, name, "chip_off", label, onClick, 12);
            Ui.NoShadow(chip.Label);   // 고르면 금색 칩 위 진한 글씨가 되는데, 그림자가 번져 보인다
            var hit = Ui.Box(chip.Image.transform, "Hit", new Color(0, 0, 0, 0), raycast: true);
            Ui.Stretch(hit.rectTransform, 0, -4, 0, -4);
            return chip;
        }

        static void SetChip(Ui.ButtonParts chip, bool on)
        {
            UiSkin.SetFrame(chip.Image, on ? "chip_on" : "chip_off");
            chip.Label.color = on ? ChipOnText : Ui.Text;
        }

        Row MakeRow(RectTransform list, int index, float width, string icon, string costIcon, UnityAction onBuy, float topOffset = 0)
        {
            var bg = UiSkin.Frame(list, "Row" + index, "row");
            var row = new Row { Root = bg.rectTransform };
            Ui.TopLeft(row.Root, 6, topOffset + index * (RowHeight + RowGap), width - 12, RowHeight);

            var slot = UiSkin.Frame(row.Root, "Slot", "slot");
            Ui.TopLeft(slot.rectTransform, 5, 5, 36, 36);
            var ico = UiSkin.Icon(slot.rectTransform, "Icon", icon);
            var irt = ico.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = Vector2.zero;

            row.Name = Ui.Label(row.Root, "Name", 12, Ui.Text, bold: true);
            Ui.TopLeft(row.Name.rectTransform, 48, 6, width - 180, 16);
            row.Value = Ui.Label(row.Root, "Value", 12, Ui.SubText);
            Ui.TopLeft(row.Value.rectTransform, 48, 24, width - 180, 16);

            // 강화 버튼: 윗줄 "강화"(굵게), 아랫줄 [비용 아이콘][숫자]를 한 덩어리로 가운데 (LayoutCost)
            row.Button = UiSkin.Button(row.Root, "Buy", "btn_green", "", onBuy, 12, twoLines: true);
            Ui.TopRight(row.Button.Image.rectTransform, 4, 4, 106, RowHeight - 8);
            row.Button.Label.fontSize = 10;
            row.Button.Label.fontStyle = FontStyle.Bold;
            row.Button.Sub.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            // 아랫줄 글씨 칸을 1px 올린다 (버튼 아래 3~20px): 숫자와 아이콘의 세로 가운데가 맞게 (게임 화면에서 픽셀을 재서 맞춤)
            var srt = row.Button.Sub.rectTransform;
            srt.offsetMin = new Vector2(srt.offsetMin.x, 3);
            srt.offsetMax = new Vector2(srt.offsetMax.x, 1);
            row.CostIcon = UiSkin.Icon(row.Button.Content, "CostIcon", costIcon);
            var crt = row.CostIcon.rectTransform;
            crt.anchorMin = crt.anchorMax = Vector2.zero;
            crt.pivot = Vector2.zero;
            crt.anchoredPosition = new Vector2(6, CostIconY);
            // 회색이던 버튼이 누를 수 있게 바뀌는 순간 0.15초 금테 (03 규칙 9: 반투명 번쩍임 대신 단색 테)
            row.Flash = UiSkin.Frame(row.Button.Image.rectTransform, "Flash", "tab_on");
            Ui.Stretch(row.Flash.rectTransform);
            row.Flash.enabled = false;
            return row;
        }

        /// <summary>버튼 아랫줄: [아이콘 16][2px][숫자]를 한 덩어리로 버튼 가운데에 둔다. 아이콘이 없으면(MAX) 글씨만 가운데.</summary>
        static void LayoutCost(Row row, bool icon)
        {
            var sub = row.Button.Sub;
            row.CostIcon.enabled = icon;
            if (!icon)
            {
                sub.alignment = TextAnchor.MiddleCenter;
                Ui.SetLeft(sub.rectTransform, 2);
                return;
            }
            float bw = row.Button.Image.rectTransform.sizeDelta.x;
            int tw = Mathf.CeilToInt(sub.preferredWidth);
            float gx = Mathf.Floor((bw - (18 + tw)) / 2);
            row.CostIcon.rectTransform.anchoredPosition = new Vector2(gx, CostIconY);
            sub.alignment = TextAnchor.MiddleLeft;
            Ui.SetLeft(sub.rectTransform, gx + 18);
            row.LayoutScale = Ui.CanvasScale(sub);
        }

        /// <summary>비용 글씨가 바뀌었거나, 아이콘이 꺼져 있었거나, 잰 뒤 캔버스 배율이 바뀌었으면 다시 배치한다.</summary>
        static bool NeedsCostLayout(Row row, bool textChanged)
        {
            return textChanged || !row.CostIcon.enabled || row.LayoutScale != Ui.CanvasScale(row.Button.Sub);
        }

        /// <summary>회색이던 버튼이 누를 수 있게 바뀐 순간을 잡아 금테를 잠깐 켠다 (처음 그릴 때는 빼고).</summary>
        static void Track(Row row, bool active)
        {
            if (active && row.Known && !row.WasActive) row.FlashLeft = FlashTime;
            row.WasActive = active;
            row.Known = true;
        }

        void SetTab(Tab t)
        {
            tab = t;
            wonList.gameObject.SetActive(t == Tab.Won);
            spList.gameObject.SetActive(t == Tab.Sp);
            int rows = t == Tab.Won ? WonOrder.Length : SpOrder.Length;
            float h = (t == Tab.Sp ? SpHeaderHeight : 0) + rows * (RowHeight + RowGap) + 6;
            var content = scroll.content;
            content.sizeDelta = new Vector2(content.sizeDelta.x, h);
            content.anchoredPosition = Vector2.zero;
        }

        int SpCount()
        {
            switch (amount)
            {
                case BuyAmount.Ten: return 10;
                case BuyAmount.Max: return int.MaxValue;
                default: return 1;
            }
        }

        public void Refresh()
        {
            SetChip(wonTab, tab == Tab.Won);
            SetChip(spTab, tab == Tab.Sp);
            int sp = session.Player.SpUnspent;
            string spColor = tab == Tab.Sp ? "#9A3A10" : "#FFD148";
            Ui.SetText(spTab.Label, sp > 0 ? $"SP 강화 <color={spColor}>{sp}</color>" : "SP 강화");
            bool badge = sp > 0 && tab == Tab.Won;
            if (spBadge.enabled != badge) spBadge.enabled = badge;
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)amount == i;
                if (amountOn[i].enabled != on) amountOn[i].enabled = on;
                amountLabels[i].color = on ? ChipOnText : Ui.SubText;
            }

            if (tab == Tab.Won) RefreshWon();
            else RefreshSp();
        }

        /// <summary>매 프레임: 버튼 금테가 켜져 있는 시간.</summary>
        public void Tick(float dt)
        {
            Fade(wonRows, dt);
            Fade(spRows, dt);
        }

        static void Fade(Row[] rows, float dt)
        {
            foreach (var row in rows)
            {
                if (row.FlashLeft > 0) row.FlashLeft -= dt;
                bool on = row.FlashLeft > 0;
                if (row.Flash.enabled != on) row.Flash.enabled = on;
            }
        }

        void RefreshWon()
        {
            var cfg = session.Config;
            for (int i = 0; i < WonOrder.Length; i++)
            {
                var id = WonOrder[i];
                var def = cfg.WonStat(id);
                int level = session.LevelOf(id);
                var row = wonRows[i];
                var q = session.Quote(id, amount);
                string maxText = def.HasMax ? $"/{def.MaxLevel}" : "";
                Ui.SetText(row.Name, $"{def.Name}  <size=10><color=#A0A8BA>Lv.{level}{maxText}</color></size>");

                string now = FormatStat(id, WonStatMath.Value(def, level));
                if (q.MaxedOut)
                {
                    Ui.SetText(row.Value, now);
                    Ui.SetText(row.Button.Label, "최대 레벨");
                    if (Ui.SetText(row.Button.Sub, "MAX") || row.CostIcon.enabled) LayoutCost(row, false);
                    row.Button.Sub.color = Color.white;
                    row.Button.Button.interactable = false;
                    UiSkin.SetStyle(row.Button, "btn_gold");
                    Track(row, false);
                    continue;
                }
                Ui.SetText(row.Value, $"{now} → <color=#8CF08C>{FormatStat(id, WonStatMath.Value(def, level + q.Count))}</color>");
                Ui.SetText(row.Button.Label, q.Count > 1 ? $"강화 ×{q.Count}" : "강화");
                if (NeedsCostLayout(row, Ui.SetText(row.Button.Sub, KoreanNumberFormatter.Format(q.Cost)))) LayoutCost(row, true);
                row.Button.Sub.color = q.Affordable ? Color.white : CantAfford;
                row.Button.Button.interactable = q.Affordable;
                UiSkin.SetStyle(row.Button, q.Affordable ? "btn_green" : "btn_gray");
                Track(row, q.Affordable);
            }
        }

        void RefreshSp()
        {
            var cfg = session.Config;
            int sp = session.Player.SpUnspent;
            Ui.SetText(spHeader, $"남은 SP <color=#FFD148>{sp}</color>  <size=10><color=#A0A8BA>레벨업마다 {cfg.Level.SpPerLevel} SP</color></size>");
            int want = SpCount();
            int use = System.Math.Max(1, System.Math.Min(want, sp));
            for (int i = 0; i < SpOrder.Length; i++)
            {
                var id = SpOrder[i];
                var def = cfg.SpStat(id);
                int points = session.Player.SpLevels[(int)id];
                var row = spRows[i];
                Ui.SetText(row.Name, $"{def.Name}  <size=10><color=#A0A8BA>{points} SP</color></size>");
                string unit = id == SpStatId.CritDmg ? "%p" : "%";
                Ui.SetText(row.Value,
                    $"+{FormatPercentNumber(points * def.PerPoint)}{unit} → <color=#8CF08C>+{FormatPercentNumber((points + use) * def.PerPoint)}{unit}</color>");
                // 원 강화와 같은 규칙: 윗줄 "사용"(×n), 아랫줄 [SP 아이콘][쓸 SP]
                Ui.SetText(row.Button.Label, use > 1 ? $"사용 ×{use}" : "사용");
                if (NeedsCostLayout(row, Ui.SetText(row.Button.Sub, use.ToString()))) LayoutCost(row, true);
                bool can = sp > 0;
                row.Button.Sub.color = Color.white;
                row.Button.Button.interactable = can;
                UiSkin.SetStyle(row.Button, can ? "btn_blue" : "btn_gray");
                Track(row, can);
            }
        }

        static string FormatPercentNumber(double ratio)
        {
            string s = KoreanNumberFormatter.Percent(ratio);
            return s.EndsWith("%") ? s.Substring(0, s.Length - 1) : s;
        }

        /// <summary>스탯 값 표기: 공격력·체력은 짧은 표기, 비율은 %, 공격 속도는 초당 횟수.</summary>
        public static string FormatStat(StatId id, double v)
        {
            switch (id)
            {
                case StatId.Atk:
                case StatId.Hp:
                    return KoreanNumberFormatter.Format(v);
                case StatId.AtkSpeed:
                    return v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "/초";
                default:
                    return KoreanNumberFormatter.Percent(v);
            }
        }
    }
}
