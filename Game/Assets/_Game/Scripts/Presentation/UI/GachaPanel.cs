using System.Collections.Generic;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// "뽑기" 탭 (2단계, 01 §6.6·D79): 1회·10회 뽑기 버튼(루비), 천장까지 남은 횟수, 마지막 결과 10칸, 확률표 창.
    /// 결과 칸은 등급 색 띠와 이름, 처음 얻은 장비는 NEW 표시.
    /// </summary>
    public sealed class GachaPanel
    {
        const int Columns = 5;
        const int MaxShown = 10;

        static readonly Color ChipOnText = new Color32(58, 32, 14, 255);
        static readonly Color CantAfford = new Color32(255, 128, 120, 255);

        readonly GameSession session;
        readonly Text pity;
        readonly Text empty;
        readonly ItemCell[] cells = new ItemCell[MaxShown];
        readonly Ui.ButtonParts one;
        readonly Ui.ButtonParts ten;
        readonly Image oneIcon;
        readonly Image tenIcon;
        readonly RectTransform rates;
        readonly List<int> last = new List<int>();
        readonly List<bool> lastNew = new List<bool>();
        readonly List<int> buffer = new List<int>();

        public GachaPanel(GameSession session, RectTransform parent, float width, float height)
        {
            this.session = session;
            var panel = Ui.TopLeft(Ui.Rect(parent, "GachaPanel"), 0, 0, width, height);

            var title = Ui.Label(panel, "Title", 14, Ui.Text, bold: true);
            Ui.TopLeft(title.rectTransform, 12, 6, 200, 20);
            title.text = "장비 뽑기";
            var ratesButton = UiSkin.Button(panel, "RatesButton", "chip_off", "확률표", () => ShowRates(true), 10);
            Ui.TopRight(ratesButton.Image.rectTransform, 6, 7, 60, 20);

            pity = Ui.Label(panel, "Pity", 12, Ui.SubText);
            Ui.TopLeft(pity.rectTransform, 12, 30, width - 24, 16);

            // 마지막 결과 10칸 (5 × 2)
            float cellW = Mathf.Floor((width - 12) / Columns);
            const float slot = 44;
            for (int i = 0; i < MaxShown; i++)
            {
                var c = new ItemCell(panel, "Result" + i, slot, withLabel: true);
                float x = 6 + (i % Columns) * cellW + Mathf.Floor((cellW - slot) / 2);
                float y = 56 + (i / Columns) * 66;
                Ui.TopLeft(c.Root, x, y, slot, slot);
                c.SetActive(false);
                cells[i] = c;
            }
            empty = Ui.Label(panel, "Empty", 12, Ui.SubText, TextAnchor.MiddleCenter);
            Ui.TopLeft(empty.rectTransform, 0, 80, width, 40);
            empty.text = "장비를 뽑으면 여기에 나와요\n<size=10>처음 얻은 장비는 도감에 등록되고 루비를 받아요</size>";

            // 뽑기 버튼 (아래)
            float bw = Mathf.Floor((width - 18) / 2);
            float by = Mathf.Max(196, height - 58);
            one = Button(panel, "One", "btn_blue", "1회 뽑기", () => Pull(1), 6, by, bw, out oneIcon);
            ten = Button(panel, "Ten", "btn_gold", "10회 뽑기", () => Pull(10), 12 + bw, by, bw, out tenIcon);

            // 확률표 창 (01 §6.6: 유상 루비 도입 시 법적 의무, MVP부터 넣어 둠)
            rates = UiSkin.Frame(panel, "Rates", "panel", raycast: true).rectTransform;
            Ui.Stretch(rates, 4, 2, 4, 2);
            var rt = Ui.Label(rates, "Text", 12, Ui.Text, TextAnchor.UpperLeft);
            Ui.Stretch(rt.rectTransform, 14, 12, 14, 48);
            rt.text = RatesText(session.Config.Equipment.Gacha) + DropText(session.Config.Equipment.Drop);
            var close = UiSkin.Button(rates, "Close", "btn_gray", "닫기", () => ShowRates(false), 12);
            Ui.TopLeft(close.Image.rectTransform, Mathf.Floor((width - 8 - 100) / 2), height - 4 - 44, 100, 32);
            rates.gameObject.SetActive(false);
        }

        static Ui.ButtonParts Button(RectTransform parent, string name, string style, string label, UnityEngine.Events.UnityAction onClick,
            float x, float y, float w, out Image icon)
        {
            var b = UiSkin.Button(parent, name, style, label, onClick, 14, twoLines: true);
            Ui.TopLeft(b.Image.rectTransform, x, y, w, 50);
            b.Label.fontSize = 12;
            b.Label.fontStyle = FontStyle.Bold;
            b.Sub.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            var srt = b.Sub.rectTransform;
            srt.offsetMin = new Vector2(srt.offsetMin.x, 3);
            srt.offsetMax = new Vector2(srt.offsetMax.x, 1);
            icon = UiSkin.Icon(b.Content, "Ruby", "ico_ruby");
            var irt = icon.rectTransform;
            irt.anchorMin = irt.anchorMax = Vector2.zero;
            irt.pivot = Vector2.zero;
            irt.anchoredPosition = new Vector2(8, 4);
            return b;
        }

        static string RatesText(GachaDef g)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>장비 뽑기 확률</b>\n");
            for (int i = 0; i < EquipmentCatalog.GradeCount; i++)
            {
                sb.Append($"<color={EquipView.GradeHex(i)}>{EquipmentCatalog.GradeNames[i]}</color> {Pct(g.GradeRates[i])}");
                sb.Append(i % 3 == 2 ? "\n" : "   ");
            }
            sb.Append("\n<b>등급 안 단계</b>\n");
            sb.Append($"4단계 {Pct(g.StepRates[0])}   3단계 {Pct(g.StepRates[1])}   2단계 {Pct(g.StepRates[2])}   1단계 {Pct(g.StepRates[3])}\n");
            sb.Append("무기·방어구는 반반\n\n");
            sb.Append("<b>장비 하나의 확률</b> = 등급 × 단계 × ½\n<size=10>예: 일반 4단계 무기 = 50% × 50% × ½ = 12.5%</size>\n\n");
            if (g.PityCount > 0)
            {
                sb.Append($"<b>천장</b>: {EquipmentCatalog.GradeNames[g.PityMinGrade]} 이상이 {g.PityCount - 1}번 동안 나오지 않으면\n");
                sb.Append($"{g.PityCount}번째 뽑기는 {EquipmentCatalog.GradeNames[g.PityMinGrade]} 이상 확정");
            }
            return sb.ToString();
        }

        /// <summary>몬스터 드롭 확률 (01 §6.2: 유료 상품은 아니지만 투명성을 위해 함께 보여 줌).</summary>
        static string DropText(DropDef d)
        {
            var sb = new System.Text.StringBuilder("\n\n<b>몬스터 드롭</b>  일반 몬스터 ");
            sb.Append(Pct(d.MonsterChance)).Append(" · 보스 ").Append(Pct(d.BossChance)).Append("\n<size=10>");
            bool first = true;
            for (int i = 0; i < EquipmentCatalog.GradeCount; i++)
            {
                if (!(d.GradeRates[i] > 0)) continue;
                if (!first) sb.Append(" · ");
                sb.Append(EquipmentCatalog.GradeNames[i]).Append(' ').Append(Pct(d.GradeRates[i]));
                first = false;
            }
            sb.Append("</size>");
            return sb.ToString();
        }

        static string Pct(double r)
        {
            double p = r * 100;
            return (p >= 1 ? p.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                : p.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)) + "%";
        }

        void ShowRates(bool on) => rates.gameObject.SetActive(on);

        void Pull(int n)
        {
            var inv = session.Equipment;
            var seen = (bool[])inv.Registered.Clone();
            buffer.Clear();
            if (!session.Gacha(n, buffer)) return;
            last.Clear();
            lastNew.Clear();
            foreach (int index in buffer)
            {
                last.Add(index);
                lastNew.Add(!seen[index]);
                seen[index] = true;
            }
            ShowResults();
        }

        void ShowResults()
        {
            int start = Mathf.Max(0, last.Count - MaxShown);
            for (int i = 0; i < MaxShown; i++)
            {
                int k = start + i;
                bool on = k < last.Count;
                cells[i].SetActive(on);
                if (on) cells[i].Set(last[k], true, lastNew[k]);
            }
            empty.enabled = last.Count == 0;
        }

        public void Refresh()
        {
            int remain = session.PityRemaining;
            var g = session.Config.Equipment.Gacha;
            Ui.SetText(pity, g.PityCount > 0
                ? $"{EquipmentCatalog.GradeNames[g.PityMinGrade]} 이상 확정까지 <color=#FFD148>{remain}</color>회"
                : "");
            RefreshButton(one, oneIcon, 1, "btn_blue");
            RefreshButton(ten, tenIcon, 10, "btn_gold");
            empty.enabled = last.Count == 0;
        }

        void RefreshButton(Ui.ButtonParts b, Image icon, int pulls, string style)
        {
            long cost = session.GachaCost(pulls);
            bool can = session.CanGacha(pulls);
            if (Ui.SetText(b.Sub, cost.ToString("#,0")))
            {
                // [루비][비용]을 한 덩어리로 가운데에
                int tw = Mathf.CeilToInt(b.Sub.preferredWidth);
                float bw = b.Image.rectTransform.sizeDelta.x;
                float gx = Mathf.Floor((bw - (18 + tw)) / 2);
                icon.rectTransform.anchoredPosition = new Vector2(gx, 4);
                b.Sub.alignment = TextAnchor.MiddleLeft;
                Ui.SetLeft(b.Sub.rectTransform, gx + 18);
            }
            b.Sub.color = can ? Color.white : CantAfford;
            b.Button.interactable = can;
            UiSkin.SetStyle(b, can ? style : "btn_gray");
        }
    }
}
