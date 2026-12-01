using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 아래 패널: [원 강화] [SP 강화] 탭 + 강화 횟수 선택(1회·10회·최대) + 스탯 줄 목록 (01_game_design §4·§13).
    /// 장비·뽑기 탭은 2단계에서 추가한다.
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
        }

        const float RowHeight = 46;
        const float RowGap = 2;
        const float TabHeight = 34;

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

            wonTab = Ui.Button(panel, "WonTab", "원 강화", () => SetTab(Tab.Won), 12);
            Ui.TopLeft(wonTab.Image.rectTransform, 8, 6, 84, TabHeight - 8);
            spTab = Ui.Button(panel, "SpTab", "SP 강화", () => SetTab(Tab.Sp), 12);
            Ui.TopLeft(spTab.Image.rectTransform, 96, 6, 92, TabHeight - 8);

            string[] labels = { "1회", "10회", "최대" };
            for (int i = 0; i < 3; i++)
            {
                var a = (BuyAmount)i;
                amountButtons[i] = Ui.Button(panel, "Amount" + i, labels[i], () => amount = a, 11);
                Ui.TopRight(amountButtons[i].Image.rectTransform, 8 + (2 - i) * 46, 6, 44, TabHeight - 8);
            }

            // 스크롤 목록
            var viewport = Ui.Box(panel, "Viewport", new Color(0, 0, 0, 0), raycast: true).rectTransform;
            Ui.TopLeft(viewport, 0, TabHeight + 2, width, height - TabHeight - 2);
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
                wonRows[i] = MakeRow(wonList, i, width, () => session.Buy(id, amount));
            }

            spList = Ui.TopLeft(Ui.Rect(content, "SpList"), 0, 0, width, 10);
            spHeader = Ui.Label(spList, "SpHeader", 12, Ui.Text, TextAnchor.MiddleLeft, bold: true);
            Ui.TopLeft(spHeader.rectTransform, 12, 2, width - 24, 24);
            for (int i = 0; i < SpOrder.Length; i++)
            {
                var id = SpOrder[i];
                spRows[i] = MakeRow(spList, i, width, () => session.SpendSp(id, SpCount()), topOffset: 28);
            }

            SetTab(Tab.Won);
        }

        Row MakeRow(RectTransform list, int index, float width, UnityEngine.Events.UnityAction onBuy, float topOffset = 0)
        {
            var bg = Ui.Box(list, "Row" + index, Ui.RowColor);
            var row = new Row { Root = bg.rectTransform };
            Ui.TopLeft(row.Root, 8, topOffset + index * (RowHeight + RowGap), width - 16, RowHeight);
            row.Name = Ui.Label(row.Root, "Name", 13, Ui.Text, bold: true);
            Ui.TopLeft(row.Name.rectTransform, 10, 5, width - 140, 18);
            row.Value = Ui.Label(row.Root, "Value", 11, Ui.SubText);
            Ui.TopLeft(row.Value.rectTransform, 10, 24, width - 140, 16);
            row.Button = Ui.Button(row.Root, "Buy", "", onBuy, 12, twoLines: true);
            Ui.TopRight(row.Button.Image.rectTransform, 5, 4, 104, RowHeight - 8);
            return row;
        }

        void SetTab(Tab t)
        {
            tab = t;
            wonList.gameObject.SetActive(t == Tab.Won);
            spList.gameObject.SetActive(t == Tab.Sp);
            int rows = t == Tab.Won ? WonOrder.Length : SpOrder.Length;
            float h = (t == Tab.Sp ? 28 : 0) + rows * (RowHeight + RowGap) + 6;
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
            wonTab.Image.color = tab == Tab.Won ? Ui.TabOn : Ui.TabOff;
            spTab.Image.color = tab == Tab.Sp ? Ui.TabOn : Ui.TabOff;
            int sp = session.Player.SpUnspent;
            Ui.SetText(spTab.Label, sp > 0 ? $"SP 강화 <color=#FFD148>{sp}</color>" : "SP 강화");
            for (int i = 0; i < 3; i++) amountButtons[i].Image.color = (int)amount == i ? Ui.TabOn : Ui.TabOff;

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
                Ui.SetText(row.Name, $"{def.Name} <size=11><color=#A0A8BA>Lv.{level}{maxText}</color></size>");

                string now = FormatStat(id, WonStatMath.Value(def, level));
                if (q.MaxedOut)
                {
                    Ui.SetText(row.Value, now + "  (최대 레벨)");
                    Ui.SetText(row.Button.Label, "최대 레벨");
                    Ui.SetText(row.Button.Sub, "");
                    row.Button.Button.interactable = false;
                    row.Button.Image.color = Ui.ButtonOff;
                    continue;
                }
                Ui.SetText(row.Value, $"{now} → {FormatStat(id, WonStatMath.Value(def, level + q.Count))}");
                Ui.SetText(row.Button.Label, q.Count > 1 ? $"강화 ×{q.Count}" : "강화");
                Ui.SetText(row.Button.Sub, KoreanNumberFormatter.Format(q.Cost) + " 원");
                row.Button.Button.interactable = q.Affordable;
                row.Button.Image.color = q.Affordable ? Ui.ButtonColor : Ui.ButtonOff;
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
                Ui.SetText(row.Name, $"{def.Name} <size=11><color=#A0A8BA>{points} SP</color></size>");
                string unit = id == SpStatId.CritDmg ? "%p" : "%";
                Ui.SetText(row.Value, $"+{FormatPercentNumber(points * def.PerPoint)}{unit} → +{FormatPercentNumber((points + use) * def.PerPoint)}{unit}");
                Ui.SetText(row.Button.Label, use > 1 ? $"SP ×{use}" : "SP 1");
                Ui.SetText(row.Button.Sub, "사용");
                bool can = sp > 0;
                row.Button.Button.interactable = can;
                row.Button.Image.color = can ? Ui.ButtonColor : Ui.ButtonOff;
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
