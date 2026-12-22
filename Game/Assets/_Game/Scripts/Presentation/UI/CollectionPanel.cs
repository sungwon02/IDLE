using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// "도감" 탭 (2단계, 01 §10): 장비 48칸 (무기·방어구마다 등급 6열 × 단계 4줄), 등록 수, 보유 효과 합, 첫 등록 루비 안내.
    /// 등록된 장비는 아이콘과 등급 색, 아직 없는 장비는 "?".
    /// </summary>
    public sealed class CollectionPanel
    {
        const float Cell = 40;
        const float CellGapY = 16;

        readonly GameSession session;
        readonly ItemCell[] cells = new ItemCell[EquipmentCatalog.Count];
        readonly Text count;
        readonly Text summary;

        public CollectionPanel(GameSession session, RectTransform parent, float width, float height)
        {
            this.session = session;
            var panel = Ui.TopLeft(Ui.Rect(parent, "CollectionPanel"), 0, 0, width, height);

            var title = Ui.Label(panel, "Title", 14, Ui.Text, bold: true);
            Ui.TopLeft(title.rectTransform, 12, 6, 120, 20);
            title.text = "장비 도감";
            count = Ui.Label(panel, "Count", 12, Ui.SubText, TextAnchor.MiddleRight, bold: true);
            Ui.TopRight(count.rectTransform, 12, 6, 120, 20);
            summary = Ui.Label(panel, "Summary", 12, Ui.SubText);
            Ui.TopLeft(summary.rectTransform, 12, 28, width - 24, 30);

            var viewport = Ui.Box(panel, "Viewport", new Color(0, 0, 0, 0), raycast: true).rectTransform;
            const float top = 60;
            Ui.TopLeft(viewport, 0, top, width, height - top);
            viewport.gameObject.AddComponent<RectMask2D>();

            float colW = Mathf.Floor((width - 12) / EquipmentCatalog.GradeCount);
            float rowH = Cell + CellGapY;
            float sectionH = 20 + EquipmentCatalog.StepsPerGrade * rowH;
            const float noteH = 56;   // 10px 글씨 4줄 (가로 360에서 줄바꿈)
            var content = Ui.TopLeft(Ui.Rect(viewport, "Content"), 0, 0, width, sectionH * 2 + 4 + noteH + 6);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20;

            for (int s = 0; s < EquipmentCatalog.SlotCount; s++)
            {
                float y0 = s * sectionH;
                var head = Ui.Label(content, "Head" + s, 12, Ui.Text, bold: true);
                Ui.TopLeft(head.rectTransform, 12, y0, 200, 18);
                head.text = s == 0 ? "무기 (공격력)" : "방어구 (체력)";
                for (int grade = 0; grade < EquipmentCatalog.GradeCount; grade++)
                {
                    for (int step = EquipmentCatalog.StepsPerGrade; step >= 1; step--)
                    {
                        int index = EquipmentCatalog.Index((EquipSlot)s, grade, step);
                        var c = new ItemCell(content, "Cell" + index, Cell, withLabel: true);
                        float x = 6 + grade * colW + Mathf.Floor((colW - Cell) / 2);
                        float y = y0 + 20 + (EquipmentCatalog.StepsPerGrade - step) * rowH;
                        Ui.TopLeft(c.Root, x, y, Cell, Cell);
                        cells[index] = c;
                    }
                }
            }

            var note = Ui.Label(content, "Note", 10, Ui.SubText, TextAnchor.UpperLeft);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;   // 가로 360·375에서 오른쪽이 잘리지 않게 (검토 UI F4)
            Ui.TopLeft(note.rectTransform, 12, sectionH * 2 + 4, width - 24, noteH);
            var r = session.Config.Equipment.CollectionRuby;
            note.text = $"처음 등록하면 루비: 일반 {r[0]} · 희귀 {r[1]} · 에픽 {r[2]} · 유니크 {r[3]} · 레전더리 {r[4]} · 초월 {r[5]}\n" +
                        "보유 효과는 등록된 장비마다 한 번 적용되고, 합성으로 수량이 0이 되어도 남아요";
        }

        public void Refresh()
        {
            var inv = session.Equipment;
            int n = 0;
            for (int i = 0; i < EquipmentCatalog.Count; i++)
            {
                bool known = inv.Registered[i];
                if (known) n++;
                cells[i].Set(i, known, false);
            }
            Ui.SetText(count, $"{n} / {EquipmentCatalog.Count}");
            double atk = StatCalculator.OwnPercent(session.Config, inv, EquipSlot.Weapon);
            double hp = StatCalculator.OwnPercent(session.Config, inv, EquipSlot.Armor);
            Ui.SetText(summary, $"보유 효과 합  공격력 <color=#8CF08C>+{EquipView.Percent(atk)}</color> · 체력 <color=#8CF08C>+{EquipView.Percent(hp)}</color>");
        }
    }
}
