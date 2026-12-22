using System.Collections.Generic;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// "뽑기" 탭 (2단계, 01 §6.6·D79): 1회·10회 뽑기 버튼(루비), 천장까지 남은 횟수, 마지막 결과 10칸, 확률표 창.
    /// 결과 칸은 등급 색 띠와 이름, 처음 얻은 장비는 NEW 표시. 마지막 결과는 화면을 다시 만들어도 남는다 (Stage2UiState).
    /// </summary>
    public sealed class GachaPanel
    {
        const int Columns = 5;
        const int MaxShown = 10;

        static readonly Color CantAfford = new Color32(255, 128, 120, 255);

        readonly GameSession session;
        readonly Stage2UiState state;
        readonly Text pity;
        readonly Text empty;
        readonly ItemCell[] cells = new ItemCell[MaxShown];
        readonly Ui.ButtonParts one;
        readonly Ui.ButtonParts ten;
        readonly Image oneIcon;
        readonly Image tenIcon;
        readonly RectTransform rates;
        readonly List<RectTransform> ratesFlow = new List<RectTransform>();
        RectTransform ratesContent;
        float ratesWidth;
        float ratesViewHeight;
        bool ratesLaidOut;
        readonly List<int> buffer = new List<int>();
        readonly float[] costLayoutScale = new float[2];

        List<int> Last => state.GachaLast;
        List<bool> LastNew => state.GachaLastNew;

        public GachaPanel(GameSession session, RectTransform parent, float width, float height, Stage2UiState state)
        {
            this.session = session;
            this.state = state;
            var panel = Ui.TopLeft(Ui.Rect(parent, "GachaPanel"), 0, 0, width, height);

            var title = Ui.Label(panel, "Title", 14, Ui.Text, bold: true);
            Ui.TopLeft(title.rectTransform, 12, 6, 200, 20);
            title.text = "장비 뽑기";
            var ratesButton = UiSkin.Button(panel, "RatesButton", "chip_off", "확률표", () => ShowRates(true), 10);
            Ui.TopRight(ratesButton.Image.rectTransform, 6, 7, 60, 20);

            pity = Ui.Label(panel, "Pity", 12, Ui.SubText);
            Ui.TopLeft(pity.rectTransform, 12, 30, width - 24, 16);

            // 뽑기 버튼은 패널 아래에 붙인다 (논리 세로 640 같은 작은 화면에서도 탭 바에 가려지지 않게).
            // 마지막 결과 10칸(5 × 2)은 그 위에 남은 높이에 맞춰 줄 간격을 줄이고(최대 66), 그래도 두 줄이 다 들어가지 않으면
            // (아이패드처럼 낮은 화면) 결과 칸만 위아래로 스크롤한다
            float by = height - 58;
            const float gridTop = 52;
            const float labelH = 13;
            float avail = Mathf.Max(0, by - 4 - gridTop);
            float slot = avail >= 2 * (44 + labelH) + 8 ? 44 : 40;
            float rowH = slot + labelH;
            float pitch = Mathf.Clamp(Mathf.Floor(avail - 4 - rowH), rowH + 4, 66);
            var view = Ui.Box(panel, "Results", new Color(0, 0, 0, 0), raycast: true).rectTransform;
            Ui.TopLeft(view, 0, gridTop, width, avail);
            view.gameObject.AddComponent<RectMask2D>();
            var grid = Ui.TopLeft(Ui.Rect(view, "Grid"), 0, 0, width, Mathf.Max(avail, 4 + pitch + rowH));
            var gridScroll = view.gameObject.AddComponent<ScrollRect>();
            gridScroll.viewport = view;
            gridScroll.content = grid;
            gridScroll.horizontal = false;
            gridScroll.vertical = true;
            gridScroll.movementType = ScrollRect.MovementType.Clamped;
            gridScroll.scrollSensitivity = 20;
            float cellW = Mathf.Floor((width - 12) / Columns);
            for (int i = 0; i < MaxShown; i++)
            {
                var c = new ItemCell(grid, "Result" + i, slot, withLabel: true);
                float x = 6 + (i % Columns) * cellW + Mathf.Floor((cellW - slot) / 2);
                float y = 4 + (i / Columns) * pitch;
                Ui.TopLeft(c.Root, x, y, slot, slot);
                c.SetActive(false);
                cells[i] = c;
            }
            empty = Ui.Label(view, "Empty", 12, Ui.SubText, TextAnchor.MiddleCenter);
            Ui.TopLeft(empty.rectTransform, 0, Mathf.Floor(Mathf.Max(0, avail - 40) / 2), width, 40);
            empty.text = "장비를 뽑으면 여기에 나와요\n<size=10>처음 얻은 장비는 도감에 등록되고 루비를 받아요</size>";

            float bw = Mathf.Floor((width - 18) / 2);
            one = Button(panel, "One", "btn_blue", "1회 뽑기", () => Pull(1), 6, by, bw, out oneIcon);
            ten = Button(panel, "Ten", "btn_gold", "10회 뽑기", () => Pull(10), 12 + bw, by, bw, out tenIcon);

            // 확률표 창 (01 §6.6: 48종 각각의 최종 확률. 유상 루비 도입 시 법적 의무라 MVP부터 넣어 둠)
            rates = UiSkin.Frame(panel, "Rates", "panel", raycast: true).rectTransform;
            Ui.Stretch(rates, 4, 2, 4, 2);
            BuildRates(rates, width - 8, height - 4);
            rates.gameObject.SetActive(false);
            ShowResults();   // 화면을 다시 만들었으면 마지막 결과를 다시 보여 준다
        }

        // ------------------------------------------------------------ 확률표

        void BuildRates(RectTransform frame, float w, float h)
        {
            var d = session.Config.Equipment;
            var g = d.Gacha;
            var title = Ui.Label(frame, "Title", 14, Ui.Text, bold: true);
            Ui.TopLeft(title.rectTransform, 14, 10, w - 28, 20);
            title.text = "확률표";
            var close = UiSkin.Button(frame, "Close", "btn_gray", "닫기", () => ShowRates(false), 12);
            Ui.TopLeft(close.Image.rectTransform, Mathf.Floor((w - 100) / 2), h - 44, 100, 32);

            // 내용은 작은 화면(논리 세로 640)에서도 다 볼 수 있게 스크롤
            const float top = 34;
            ratesWidth = w - 24;
            ratesViewHeight = Mathf.Max(40, h - top - 50);
            var viewport = Ui.Box(frame, "Viewport", new Color(0, 0, 0, 0), raycast: true).rectTransform;
            Ui.TopLeft(viewport, 12, top, ratesWidth, ratesViewHeight);
            viewport.gameObject.AddComponent<RectMask2D>();
            ratesContent = Ui.TopLeft(Ui.Rect(viewport, "Content"), 0, 0, ratesWidth, ratesViewHeight);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = ratesContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20;

            Para("<b>장비 하나가 나올 확률</b>  <size=10>무기·방어구 각각 (둘 다 같은 확률)</size>", 12);
            Table(d);
            var steps = new System.Text.StringBuilder("<size=10>등급 합계는 무기·방어구를 합친 확률 (48종 합 100%) · 같은 등급 안에서 ");
            for (int i = 0; i < g.StepRates.Length; i++)
            {
                if (i > 0) steps.Append(" · ");
                steps.Append(EquipmentMath.StepFromPick(i)).Append("단계 ").Append(Pct(g.StepRates[i]));
            }
            Para(steps.Append("</size>").ToString(), 12);

            if (g.PityCount > 0)
            {
                string min = EquipmentCatalog.GradeNames[g.PityMinGrade];
                var pityText = new System.Text.StringBuilder();
                pityText.Append($"<b>천장</b>  {min} 이상이 {g.PityCount - 1}번 연속 나오지 않으면 {g.PityCount}번째 뽑기는 {min} 이상 확정\n<size=10>천장 뽑기의 등급: ");
                for (int i = g.PityMinGrade; i < EquipmentCatalog.GradeCount; i++)
                {
                    if (i > g.PityMinGrade) pityText.Append(" · ");
                    pityText.Append(EquipmentCatalog.GradeNames[i]).Append(' ').Append(Pct(EquipmentMath.PityGradeChance(g, i)));
                }
                pityText.Append(" (단계 확률은 위와 같음) · 10회 뽑기 안에서도 한 번씩 세요</size>");
                Para(pityText.ToString(), 12);
            }
            Para(DropText(d.Drop), 12);
        }

        /// <summary>확률표 창에 글 한 덩어리를 더한다 (줄 바꿈, 높이는 창을 처음 열 때 잰다).</summary>
        void Para(string text, int size)
        {
            var t = Ui.Label(ratesContent, "Para" + ratesFlow.Count, size, Ui.Text, TextAnchor.UpperLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.text = text;
            Ui.TopLeft(t.rectTransform, 0, 0, ratesWidth, 16);
            ratesFlow.Add(t.rectTransform);
        }

        /// <summary>등급 6줄 × [4단계 … 1단계, 등급 합계] (EquipmentMath.GachaChance, 천장 제외).</summary>
        void Table(EquipmentDef d)
        {
            const float rowH = 16;
            const float nameW = 58;
            const float totalW = 62;
            float colW = Mathf.Floor((ratesWidth - nameW - totalW) / EquipmentCatalog.StepsPerGrade);
            var table = Ui.TopLeft(Ui.Rect(ratesContent, "Table"), 0, 0, ratesWidth, rowH * (EquipmentCatalog.GradeCount + 1) + 2);

            Text Cell(string s, float x, float y, float cw, Color c, bool bold, TextAnchor a)
            {
                var t = Ui.Label(table, "Cell", 10, c, a, bold, shadow: false);   // 05 §2.1 크기 (10·12·14·18)
                Ui.TopLeft(t.rectTransform, x, y, cw, rowH);
                t.text = s;
                return t;
            }

            Cell("등급", 4, 0, nameW - 4, Ui.SubText, false, TextAnchor.MiddleLeft).fontSize = 10;
            for (int k = 0; k < EquipmentCatalog.StepsPerGrade; k++)
            {
                Cell($"{EquipmentCatalog.StepsPerGrade - k}단계", nameW + k * colW, 0, colW - 4, Ui.SubText, false, TextAnchor.MiddleRight).fontSize = 10;
            }
            Cell("등급 합계", nameW + EquipmentCatalog.StepsPerGrade * colW, 0, totalW - 4, Ui.SubText, false, TextAnchor.MiddleRight).fontSize = 10;

            for (int grade = 0; grade < EquipmentCatalog.GradeCount; grade++)
            {
                float y = (grade + 1) * rowH;
                if (grade % 2 == 0)
                {
                    var stripe = Ui.Box(table, "Stripe", Ui.RowColor);
                    Ui.TopLeft(stripe.rectTransform, 0, y, ratesWidth, rowH);
                }
                Cell(EquipmentCatalog.GradeNames[grade], 4, y, nameW - 4, EquipView.GradeColor(grade), true, TextAnchor.MiddleLeft);
                for (int k = 0; k < EquipmentCatalog.StepsPerGrade; k++)
                {
                    int index = EquipmentCatalog.Index(EquipSlot.Weapon, grade, EquipmentCatalog.StepsPerGrade - k);
                    Cell(PctExact(EquipmentMath.GachaChance(d, index)), nameW + k * colW, y, colW - 4, Ui.Text, false, TextAnchor.MiddleRight);
                }
                Cell(PctExact(d.Gacha.GradeRates[grade]), nameW + EquipmentCatalog.StepsPerGrade * colW, y, totalW - 4, Ui.Text, true,
                    TextAnchor.MiddleRight);
            }
            ratesFlow.Add(table);
        }

        void LayoutRates()
        {
            float y = 0;
            foreach (var rt in ratesFlow)
            {
                var t = rt.GetComponent<Text>();
                float h = t != null ? Mathf.Ceil(t.preferredHeight) : rt.sizeDelta.y;
                Ui.TopLeft(rt, 0, y, ratesWidth, h);
                y += h + 8;
            }
            ratesContent.sizeDelta = new Vector2(ratesWidth, Mathf.Max(ratesViewHeight, y));
            ratesContent.anchoredPosition = Vector2.zero;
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

        /// <summary>몬스터 드롭 확률 (01 §6.2: 유료 상품은 아니지만 투명성을 위해 함께 보여 줌).</summary>
        static string DropText(DropDef d)
        {
            var sb = new System.Text.StringBuilder("<b>몬스터 드롭</b>  일반 몬스터 ");
            sb.Append(Pct(d.MonsterChance)).Append(" · 보스 ").Append(Pct(d.BossChance)).Append("\n<size=10>드롭 등급: ");
            bool first = true;
            for (int i = 0; i < EquipmentCatalog.GradeCount; i++)
            {
                if (!(d.GradeRates[i] > 0)) continue;
                if (!first) sb.Append(" · ");
                sb.Append(EquipmentCatalog.GradeNames[i]).Append(' ').Append(Pct(d.GradeRates[i]));
                first = false;
            }
            sb.Append(" · 무기·방어구 반반</size>");
            return sb.ToString();
        }

        static string Pct(double r)
        {
            double p = r * 100;
            return (p >= 1 ? p.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                : p.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)) + "%";
        }

        /// <summary>확률표용: 반올림하지 않고 소수 넷째 자리까지 (예: 3.75%, 0.0025%).</summary>
        static string PctExact(double r) =>
            (r * 100).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "%";

        void ShowRates(bool on)
        {
            rates.gameObject.SetActive(on);
            if (on && !ratesLaidOut)
            {
                ratesLaidOut = true;
                LayoutRates();
            }
        }

        void Pull(int n)
        {
            var inv = session.Equipment;
            var seen = (bool[])inv.Registered.Clone();
            buffer.Clear();
            if (!session.Gacha(n, buffer)) return;
            Last.Clear();
            LastNew.Clear();
            foreach (int index in buffer)
            {
                Last.Add(index);
                LastNew.Add(!seen[index]);
                seen[index] = true;
            }
            ShowResults();
        }

        void ShowResults()
        {
            int start = Mathf.Max(0, Last.Count - MaxShown);
            for (int i = 0; i < MaxShown; i++)
            {
                int k = start + i;
                bool on = k < Last.Count;
                cells[i].SetActive(on);
                if (on) cells[i].Set(Last[k], true, LastNew[k]);
            }
            empty.enabled = Last.Count == 0;
        }

        public void Refresh()
        {
            int remain = session.PityRemaining;
            var g = session.Config.Equipment.Gacha;
            Ui.SetText(pity, g.PityCount > 0
                ? $"{EquipmentCatalog.GradeNames[g.PityMinGrade]} 이상 확정까지 <color=#FFD148>{remain}</color>회"
                : "");
            RefreshButton(one, oneIcon, 1, "btn_blue", 0);
            RefreshButton(ten, tenIcon, 10, "btn_gold", 1);
            empty.enabled = Last.Count == 0;
        }

        void RefreshButton(Ui.ButtonParts b, Image icon, int pulls, string style, int which)
        {
            long cost = session.GachaCost(pulls);
            bool can = session.CanGacha(pulls);
            // 비용 글씨가 바뀌었거나 잰 뒤 캔버스 배율이 바뀌면 다시 잰다 (화면을 다시 만든 직후에는 배율 1로 잼 — 성장 탭과 같은 방식)
            if (Ui.SetText(b.Sub, cost.ToString("#,0")) || costLayoutScale[which] != Ui.CanvasScale(b.Sub))
            {
                costLayoutScale[which] = Ui.CanvasScale(b.Sub);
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
