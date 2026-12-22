using System.Collections.Generic;
using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// "장비" 탭 (2단계, 01 §6, D77): 위 줄 [무기]·[방어구] 칩과 강화 횟수(×1·×10·최대, 성장 탭과 같은 모양),
    /// 둘째 줄 장착 요약과 [일괄 합성], 아래 장비 목록.
    /// 목록은 가진 적 있는 장비를 높은 순위부터, 그 아래에 아직 얻지 못한 장비("?")를 둔다.
    /// 줄마다 장비 칸·이름·수량·레벨·장착/보유 효과, [장착] 버튼과 [강화] 버튼 (원, 꾹 누르면 연속 강화 — 성장 탭과 같은 규칙).
    /// </summary>
    public sealed class EquipmentPanel
    {
        const float RowHeight = 46;
        const float RowGap = 3;
        const float HeaderHeight = 32;
        const float SummaryHeight = 30;
        const float CellSize = 40;
        const float AmountWidth = 122;

        static readonly Color ChipOnText = new Color32(58, 32, 14, 255);
        static readonly Color CantAfford = new Color32(255, 128, 120, 255);

        sealed class Row
        {
            public RectTransform Root;
            public ItemCell Cell;
            public Text Name;
            public Text Value;
            public Ui.ButtonParts Equip;
            public Ui.ButtonParts Enhance;
            public Image CostIcon;
            public HoldRepeat Hold;
            public int Index = -1;
        }

        readonly GameSession session;
        readonly Row[] rows = new Row[EquipmentCatalog.PerSlot];
        readonly Ui.ButtonParts weaponTab;
        readonly Ui.ButtonParts armorTab;
        readonly Ui.ButtonParts synthAll;
        readonly Image[] amountOn = new Image[3];
        readonly Text[] amountLabels = new Text[3];
        readonly Text summary;
        readonly ScrollRect scroll;
        readonly List<int> order = new List<int>();
        EquipSlot slot = EquipSlot.Weapon;
        BuyAmount amount = BuyAmount.One;

        public EquipmentPanel(GameSession session, RectTransform parent, float width, float height)
        {
            this.session = session;
            var panel = Ui.TopLeft(Ui.Rect(parent, "EquipmentPanel"), 0, 0, width, height);

            weaponTab = Chip(panel, "Weapon", "무기", () => SetSlot(EquipSlot.Weapon));
            Ui.TopLeft(weaponTab.Image.rectTransform, 6, 4, 64, 24);
            armorTab = Chip(panel, "Armor", "방어구", () => SetSlot(EquipSlot.Armor));
            Ui.TopLeft(armorTab.Image.rectTransform, 74, 4, 64, 24);

            // 강화 횟수 (성장 탭 UpgradePanel과 같은 분절 버튼, 누르는 범위는 칸마다 40×32)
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

            summary = Ui.Label(panel, "Summary", 12, Ui.SubText, TextAnchor.MiddleLeft);
            Ui.TopLeft(summary.rectTransform, 12, HeaderHeight, width - 24 - 92, SummaryHeight);
            synthAll = UiSkin.Button(panel, "SynthAll", "btn_blue", "일괄 합성", () => session.SynthesizeAll(), 12);
            Ui.TopRight(synthAll.Image.rectTransform, 6, HeaderHeight + 2, 86, 26);

            var viewport = Ui.Box(panel, "Viewport", new Color(0, 0, 0, 0), raycast: true).rectTransform;
            float top = HeaderHeight + SummaryHeight + 2;
            Ui.TopLeft(viewport, 0, top, width, height - top);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.TopLeft(Ui.Rect(viewport, "Content"), 0, 0, width, rows.Length * (RowHeight + RowGap) + 6);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20;
            scroll.onValueChanged.AddListener(_ => StopHolds());   // 목록이 움직이면 꾹 누르기 반복을 멈춘다

            for (int i = 0; i < rows.Length; i++) rows[i] = MakeRow(content, i, width);
        }

        static Ui.ButtonParts Chip(RectTransform parent, string name, string label, UnityEngine.Events.UnityAction onClick)
        {
            var chip = UiSkin.Button(parent, name, "chip_off", label, onClick, 12);
            Ui.NoShadow(chip.Label);
            var hit = Ui.Box(chip.Image.transform, "Hit", new Color(0, 0, 0, 0), raycast: true);
            Ui.Stretch(hit.rectTransform, 0, -4, 0, -4);
            return chip;
        }

        Row MakeRow(RectTransform list, int i, float width)
        {
            var bg = UiSkin.Frame(list, "Row" + i, "row");
            var row = new Row { Root = bg.rectTransform };
            Ui.TopLeft(row.Root, 6, i * (RowHeight + RowGap), width - 12, RowHeight);

            row.Cell = new ItemCell(row.Root, "Cell", CellSize, withLabel: false);
            Ui.TopLeft(row.Cell.Root, 3, 3, CellSize, CellSize);

            row.Name = Ui.Label(row.Root, "Name", 12, Ui.Text, bold: true);
            Ui.TopLeft(row.Name.rectTransform, 50, 6, width - 232, 16);
            row.Value = Ui.Label(row.Root, "Value", 12, Ui.SubText);
            Ui.TopLeft(row.Value.rectTransform, 50, 24, width - 232, 16);

            // 강화 버튼: 윗줄 "강화"(×10이면 "강화 ×10"), 아랫줄 [원 아이콘][비용]. 꾹 누르면 연속 강화, 반복한 뒤 손을 뗄 때의 클릭은 버린다
            row.Enhance = UiSkin.Button(row.Root, "Enhance", "btn_green", "강화", null, 12, twoLines: true);
            var hold = row.Enhance.Image.gameObject.AddComponent<HoldRepeat>();
            hold.Init(row.Enhance.Button, () => OnEnhance(row));
            row.Hold = hold;
            row.Enhance.Button.onClick.AddListener(() =>
            {
                if (!hold.ConsumeClick()) OnEnhance(row);
            });
            Ui.TopRight(row.Enhance.Image.rectTransform, 4, 4, 96, RowHeight - 8);
            row.Enhance.Label.fontSize = 10;
            row.Enhance.Label.fontStyle = FontStyle.Bold;
            row.Enhance.Sub.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            var srt = row.Enhance.Sub.rectTransform;
            srt.offsetMin = new Vector2(srt.offsetMin.x, 3);
            srt.offsetMax = new Vector2(srt.offsetMax.x, 1);
            row.CostIcon = UiSkin.Icon(row.Enhance.Content, "CostIcon", "ico_coin");
            var crt = row.CostIcon.rectTransform;
            crt.anchorMin = crt.anchorMax = Vector2.zero;
            crt.pivot = Vector2.zero;

            row.Equip = UiSkin.Button(row.Root, "Equip", "btn_blue", "장착", () => OnEquip(row), 12);
            Ui.TopRight(row.Equip.Image.rectTransform, 104, 9, 58, 28);
            return row;
        }

        void OnEquip(Row row)
        {
            if (row.Index >= 0) session.Equip(row.Index);
        }

        void OnEnhance(Row row)
        {
            if (row.Index >= 0) session.Enhance(row.Index, amount);
        }

        void StopHolds()
        {
            foreach (var r in rows) r?.Hold?.Stop();
        }

        void SetSlot(EquipSlot s)
        {
            if (slot == s) return;
            slot = s;
            StopHolds();
            scroll.content.anchoredPosition = Vector2.zero;
            Refresh();
        }

        public void Refresh()
        {
            var inv = session.Equipment;
            var d = session.Config.Equipment;
            SetChip(weaponTab, slot == EquipSlot.Weapon);
            SetChip(armorTab, slot == EquipSlot.Armor);
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)amount == i;
                if (amountOn[i].enabled != on) amountOn[i].enabled = on;
                amountLabels[i].color = on ? ChipOnText : Ui.SubText;
            }

            int equipped = inv.Equipped(slot);
            double own = StatCalculator.OwnPercent(session.Config, inv, slot);
            string stat = slot == EquipSlot.Weapon ? "공격력" : "체력";
            string eq = equipped < 0
                ? "장착한 장비 없음"
                : $"장착 <color={EquipView.GradeHex(EquipmentCatalog.GradeOf(equipped))}>{EquipView.ShortName(equipped)}</color> Lv.{inv.Level[equipped]} · {stat} +{EquipView.Percent(EquipmentMath.EquipEffect(d, equipped, inv.Level[equipped]))}";
            Ui.SetText(summary, $"{eq}\n<size=10>보유 효과 합 {stat} +{EquipView.Percent(own)}</size>");

            // 가진 적 있는 장비(높은 순위부터) → 아직 얻지 못한 장비(높은 순위부터)
            order.Clear();
            int start = (int)slot * EquipmentCatalog.PerSlot;
            for (int r = EquipmentCatalog.MaxRank; r >= 0; r--)
            {
                if (inv.Registered[start + r]) order.Add(start + r);
            }
            for (int r = EquipmentCatalog.MaxRank; r >= 0; r--)
            {
                if (!inv.Registered[start + r]) order.Add(start + r);
            }
            bool canSynth = false;
            for (int i = 0; i < rows.Length; i++)
            {
                Bind(rows[i], order[i]);
                if (!EquipmentCatalog.IsTop(order[i]) && inv.Spare(order[i]) >= d.SynthesizeCount) canSynth = true;
            }
            synthAll.Button.interactable = canSynth;
            UiSkin.SetStyle(synthAll, canSynth ? "btn_blue" : "btn_gray");
        }

        void Bind(Row row, int index)
        {
            var inv = session.Equipment;
            var d = session.Config.Equipment;
            bool known = inv.Registered[index];
            bool changed = row.Index != index;
            if (changed) row.Hold.Stop();   // 줄이 다른 장비로 바뀌면(새 장비 등록으로 순서가 바뀜) 연속 강화를 멈춘다
            row.Index = index;
            row.Cell.Set(index, known, false);
            int grade = EquipmentCatalog.GradeOf(index);
            string name = $"<color={EquipView.GradeHex(grade)}>{EquipView.ShortName(index)}</color>";
            if (!known)
            {
                Ui.SetText(row.Name, name);
                Ui.SetText(row.Value, "아직 얻지 못함");
                SetVisible(row.Equip, false);
                SetVisible(row.Enhance, false);
                return;
            }
            int level = inv.Level[index];
            Ui.SetText(row.Name, $"{name}  ×{inv.Count[index]}  <size=10><color=#A0A8BA>Lv.{level}</color></size>");
            Ui.SetText(row.Value,
                $"장착 +{EquipView.Percent(EquipmentMath.EquipEffect(d, index, level))} · 보유 +{EquipView.Percent(EquipmentMath.OwnEffect(d, index, level))}");

            // 장착: 가진 장비만. 장착 중이면 "장착 중"
            bool isEquipped = inv.Equipped(EquipmentCatalog.SlotOf(index)) == index;
            bool owned = inv.Count[index] > 0;
            SetVisible(row.Equip, owned);
            if (owned)
            {
                Ui.SetText(row.Equip.Label, isEquipped ? "장착 중" : "장착");
                row.Equip.Button.interactable = !isEquipped;
                UiSkin.SetStyle(row.Equip, isEquipped ? "btn_gold" : "btn_blue");
            }

            // 강화 (원). ×10·최대는 실제로 올릴 횟수를 보여 준다
            SetVisible(row.Enhance, true);
            var q = session.EnhanceQuote(index, amount);
            if (q.MaxedOut)
            {
                Ui.SetText(row.Enhance.Label, "최대 레벨");
                Ui.SetText(row.Enhance.Sub, "MAX");
                row.CostIcon.enabled = false;
                row.Enhance.Sub.alignment = TextAnchor.MiddleCenter;
                Ui.SetLeft(row.Enhance.Sub.rectTransform, 2);
                row.Enhance.Sub.color = Color.white;
                row.Enhance.Button.interactable = false;
                UiSkin.SetStyle(row.Enhance, "btn_gold");
                return;
            }
            Ui.SetText(row.Enhance.Label, amount == BuyAmount.One ? "강화" : $"강화 ×{q.Count}");
            if (Ui.SetText(row.Enhance.Sub, KoreanNumberFormatter.Format(q.Cost)) || changed || !row.CostIcon.enabled)
            {
                row.CostIcon.enabled = true;
                int tw = Mathf.CeilToInt(row.Enhance.Sub.preferredWidth);
                float bw = row.Enhance.Image.rectTransform.sizeDelta.x;
                float gx = Mathf.Floor((bw - (18 + tw)) / 2);
                row.CostIcon.rectTransform.anchoredPosition = new Vector2(gx, 3);
                row.Enhance.Sub.alignment = TextAnchor.MiddleLeft;
                Ui.SetLeft(row.Enhance.Sub.rectTransform, gx + 18);
            }
            row.Enhance.Sub.color = q.Affordable ? Color.white : CantAfford;
            row.Enhance.Button.interactable = q.Affordable;
            UiSkin.SetStyle(row.Enhance, q.Affordable ? "btn_green" : "btn_gray");
        }

        static void SetVisible(Ui.ButtonParts b, bool on)
        {
            if (b.Image.gameObject.activeSelf != on) b.Image.gameObject.SetActive(on);
        }

        static void SetChip(Ui.ButtonParts chip, bool on)
        {
            UiSkin.SetFrame(chip.Image, on ? "chip_on" : "chip_off");
            chip.Label.color = on ? ChipOnText : Ui.Text;
        }
    }
}
