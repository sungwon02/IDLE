using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 장비 표시 공통 (2단계 화면): 등급 색, 짧은 이름, 장비 칸(아이콘 칸 + 등급 색 띠 + 이름 + NEW).
    /// 아이콘은 장비 그림 48종(ItemIcons, D78·D82). 그림 시트가 없을 때만 임시 아이콘(무기 칼 · 방어구 투구)을 쓴다.
    /// </summary>
    public static class EquipView
    {
        /// <summary>등급 색 (03_art_guide §1 📝: 일반 회색 · 희귀 파랑 · 에픽 보라 · 유니크 노랑 · 레전더리 주황 · 초월 빨강).</summary>
        static readonly Color[] GradeColors =
        {
            new Color32(190, 195, 210, 255),   // 일반 회색
            new Color32(100, 170, 255, 255),   // 희귀 파랑
            new Color32(190, 120, 255, 255),   // 에픽 보라
            new Color32(255, 222, 80, 255),    // 유니크 노랑
            new Color32(255, 150, 50, 255),    // 레전더리 주황
            new Color32(255, 86, 86, 255),     // 초월 빨강
        };

        public static Color GradeColor(int grade) => GradeColors[Mathf.Clamp(grade, 0, GradeColors.Length - 1)];

        public static string GradeHex(int grade) => "#" + ColorUtility.ToHtmlStringRGB(GradeColor(grade));

        /// <summary>임시 아이콘 이름 (장비 아이콘 시트가 없을 때만).</summary>
        public static string IconOf(int index) => EquipmentCatalog.SlotOf(index) == EquipSlot.Weapon ? "ico_stat_atk" : "ico_tab_equip";

        /// <summary>"희귀 3" (등급 + 단계).</summary>
        public static string ShortName(int index) =>
            EquipmentCatalog.GradeNames[EquipmentCatalog.GradeOf(index)] + " " + EquipmentCatalog.StepOf(index);

        /// <summary>"공격력" 또는 "체력" (장비가 올리는 스탯).</summary>
        public static string StatName(int index) => EquipmentCatalog.SlotOf(index) == EquipSlot.Weapon ? "공격력" : "체력";

        public static string Percent(double ratio) => KoreanNumberFormatter.Percent(ratio);
    }

    /// <summary>장비 칸 하나: 아이콘 칸(slot) + 아래 등급 색 띠 2px + 아래 이름 + 오른쪽 위 NEW 표시.</summary>
    public sealed class ItemCell
    {
        /// <summary>
        /// 아이콘을 칸 가운데보다 1px 위에 둔다: 32×32 아이콘의 맨 아래 줄(손잡이 끝 외곽선)이 40px 칸의 등급 띠(아래 3~4px)에
        /// 가려지지 않게 (2단계 검토). 44px 칸에서도 위 테두리에 닿지 않는다.
        /// </summary>
        const float IconLift = 1;

        public readonly RectTransform Root;
        readonly Image frame;
        readonly Image icon;
        readonly Image band;
        readonly Text label;
        readonly Image newBadge;
        readonly Text unknown;

        public ItemCell(Transform parent, string name, float slotSize, bool withLabel)
        {
            Root = Ui.Rect(parent, name);
            frame = UiSkin.Frame(Root, "Slot", "slot");
            Ui.TopLeft(frame.rectTransform, 0, 0, slotSize, slotSize);
            icon = UiSkin.Icon(frame.rectTransform, "Icon", "ico_stat_atk");
            var irt = icon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = new Vector2(0, IconLift);
            band = Ui.Box(frame.rectTransform, "Band", Color.white);
            Ui.BottomLeft(band.rectTransform, 3, 3, slotSize - 6, 2);
            unknown = Ui.Label(frame.rectTransform, "Unknown", 14, Ui.SubText, TextAnchor.MiddleCenter, bold: true);
            Ui.Stretch(unknown.rectTransform);
            unknown.text = "?";
            newBadge = UiSkin.Icon(frame.rectTransform, "New", "badge");
            var nrt = newBadge.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(1, 1);
            nrt.pivot = new Vector2(0.5f, 0.5f);
            nrt.anchoredPosition = new Vector2(-3, -3);
            if (withLabel)
            {
                label = Ui.Label(Root, "Name", 10, Ui.Text, TextAnchor.MiddleCenter, bold: true);
                Ui.TopLeft(label.rectTransform, -8, slotSize + 1, slotSize + 16, 13);
            }
        }

        /// <param name="known">도감에 등록됐는지 (모르면 "?")</param>
        public void Set(int index, bool known, bool isNew)
        {
            int grade = EquipmentCatalog.GradeOf(index);
            icon.enabled = known;
            unknown.enabled = !known;
            if (known)
            {
                icon.sprite = ItemIcons.Get(index) ?? UiSkin.Get(EquipView.IconOf(index));
                icon.rectTransform.sizeDelta = new Vector2(icon.sprite.rect.width, icon.sprite.rect.height);
            }
            band.color = known ? EquipView.GradeColor(grade) : new Color32(60, 66, 84, 255);
            newBadge.enabled = isNew;
            if (label != null)
            {
                Ui.SetText(label, EquipView.ShortName(index));
                label.color = known ? EquipView.GradeColor(grade) : Ui.SubText;
            }
        }

        public void SetActive(bool on)
        {
            if (Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on);
        }

        bool bounced;

        /// <summary>강화한 순간 아이콘을 2px 튀긴다 (05 §3, 장비 탭).</summary>
        public void SetBounce(bool up)
        {
            if (bounced == up) return;
            bounced = up;
            icon.rectTransform.anchoredPosition = new Vector2(0, IconLift + (up ? 2 : 0));
        }
    }
}
