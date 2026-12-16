using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// "성장" 탭 내용 (UI v1, 05_ui_design.md): 위에 [원 강화]·[SP 강화] 칩과 강화 횟수 칩(1회·10회·최대),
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
        }

        const float RowHeight = 46;
        const float RowGap = 3;
        const float HeaderHeight = 32;
        const float SpHeaderHeight = 24;

        static readonly Color ChipOnText = new Color32(58, 32, 14, 255);
        static readonly Color GainColor = new Color32(140, 240, 140, 255);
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
        readonly Ui.ButtonParts[] amountButtons = new Ui.ButtonParts[3];
        readonly Text spHeader;

        Tab tab = Tab.Won;
        BuyAmount amount = BuyAmount.One;

        public UpgradePanel(GameSession session, RectTransform parent, float width, float height)
        {
            this.session = session;
            var panel = Ui.TopLeft(Ui.Rect(parent, "UpgradePanel"), 0, 0, width, height);

            wonTab = Chip(panel, "WonTab", "원 강화", () => SetTab(Tab.Won));
            Ui.TopLeft(wonTab.Image.rectTransform, 6, 4, 74, 24);
            spTab = Chip(panel, "SpTab", "SP 강화", () => SetTab(Tab.Sp));
            Ui.TopLeft(spTab.Image.rectTransform, 84, 4, 86, 24);

            string[] labels = { "1회", "10회", "최대" };
            for (int i = 0; i < 3; i++)
            {
                var a = (BuyAmount)i;
                amountButtons[i] = Chip(panel, "Amount" + i, labels[i], () => amount = a);
                Ui.TopRight(amountButtons[i].Image.rectTransform, 6 + (2 - i) * 44, 4, 42, 24);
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
            spHeader = Ui.Label(spList, "SpHeader", 11, Ui.Text, TextAnchor.MiddleLeft, bold: true);
            Ui.TopLeft(spHeader.rectTransform, 12, 2, width - 24, 20);
            for (int i = 0; i < SpOrder.Length; i++)
            {
                var id = SpOrder[i];
                spRows[i] = MakeRow(spList, i, width, "ico_stat_" + StatKeys.Key(id), "ico_sp", () => session.SpendSp(id, SpCount()),
                    topOffset: SpHeaderHeight);
            }

            SetTab(Tab.Won);
        }

        static Ui.ButtonParts Chip(RectTransform parent, string name, string label, UnityEngine.Events.UnityAction onClick)
        {
            var chip = UiSkin.Button(parent, name, "chip_off", label, onClick, 11);
            return chip;
        }

        static void SetChip(Ui.ButtonParts chip, bool on)
        {
            UiSkin.SetFrame(chip.Image, on ? "chip_on" : "chip_off");
            chip.Label.color = on ? ChipOnText : Ui.Text;
        }

        Row MakeRow(RectTransform list, int index, float width, string icon, string costIcon, UnityEngine.Events.UnityAction onBuy,
            float topOffset = 0)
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
            row.Value = Ui.Label(row.Root, "Value", 11, Ui.SubText);
            Ui.TopLeft(row.Value.rectTransform, 48, 24, width - 180, 15);

            row.Button = UiSkin.Button(row.Root, "Buy", "btn_green", "", onBuy, 12, twoLines: true);
            Ui.TopRight(row.Button.Image.rectTransform, 4, 4, 106, RowHeight - 8);
            row.Button.Label.fontSize = 10;
            row.Button.Sub.alignment = TextAnchor.MiddleCenter;
            row.Button.Sub.rectTransform.offsetMin = new Vector2(16, row.Button.Sub.rectTransform.offsetMin.y);
            row.Button.Sub.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            row.CostIcon = UiSkin.Icon(row.Button.Image.rectTransform, "CostIcon", costIcon);
            var crt = row.CostIcon.rectTransform;
            crt.anchorMin = crt.anchorMax = Vector2.zero;
            crt.pivot = Vector2.zero;
            crt.anchoredPosition = new Vector2(6, 5);
            return row;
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
            for (int i = 0; i < 3; i++) SetChip(amountButtons[i], (int)amount == i);

            if (tab == Tab.Won) RefreshWon();
            else RefreshSp();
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
                    Ui.SetText(row.Button.Sub, "MAX");
                    row.Button.Button.interactable = false;
                    UiSkin.SetFrame(row.Button.Image, "btn_gold");
                    row.CostIcon.enabled = false;
                    continue;
                }
                row.CostIcon.enabled = true;
                Ui.SetText(row.Value, $"{now} → <color=#8CF08C>{FormatStat(id, WonStatMath.Value(def, level + q.Count))}</color>");
                Ui.SetText(row.Button.Label, q.Count > 1 ? $"강화 ×{q.Count}" : "강화");
                Ui.SetText(row.Button.Sub, KoreanNumberFormatter.Format(q.Cost));
                row.Button.Sub.color = q.Affordable ? Color.white : CantAfford;
                row.Button.Button.interactable = q.Affordable;
                UiSkin.SetFrame(row.Button.Image, q.Affordable ? "btn_green" : "btn_gray");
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
                Ui.SetText(row.Button.Label, use > 1 ? $"SP ×{use}" : "SP 1");
                Ui.SetText(row.Button.Sub, "사용");
                bool can = sp > 0;
                row.Button.Sub.color = Color.white;
                row.Button.Button.interactable = can;
                UiSkin.SetFrame(row.Button.Image, can ? "btn_blue" : "btn_gray");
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
