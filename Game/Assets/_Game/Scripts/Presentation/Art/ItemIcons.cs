using IdleGame.Domain;
using UnityEngine;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 장비 아이콘 48종 (D78·D82, Tools/pixel/gear_v1.py → Art/items → Resources/Art/Items).
    /// 시트 한 장: 칸 32×32, 1줄 무기 · 2줄 방어구, 칸 = 순위 (0 = 일반4 … 23 = 초월1). 그림 1칸 = 논리 픽셀 1칸.
    /// 그림이 없으면 null을 돌려주고 경고를 한 번 남긴다 (부르는 쪽이 임시 아이콘을 씀).
    /// </summary>
    public static class ItemIcons
    {
        const string SheetPath = "Art/Items/items_sheet";
        public const int Cell = 32;

        static Sprite[] sprites;
        static bool loaded;

        public static Sprite Get(int index)
        {
            if (!loaded) Load();
            return sprites != null && EquipmentCatalog.IsValid(index) ? sprites[index] : null;
        }

        static void Load()
        {
            loaded = true;
            var tex = Resources.Load<Texture2D>(SheetPath);
            if (tex == null || tex.width < EquipmentCatalog.PerSlot * Cell || tex.height < EquipmentCatalog.SlotCount * Cell)
            {
                Debug.LogWarning("[ItemIcons] 장비 아이콘 시트 없음 또는 크기가 다름: Resources/" + SheetPath);
                return;
            }
            tex.filterMode = FilterMode.Point;
            sprites = new Sprite[EquipmentCatalog.Count];
            for (int i = 0; i < EquipmentCatalog.Count; i++)
            {
                int row = (int)EquipmentCatalog.SlotOf(i);
                int rank = EquipmentCatalog.RankOfIndex(i);
                var rect = new Rect(rank * Cell, tex.height - (row + 1) * Cell, Cell, Cell);
                sprites[i] = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), ScreenLayout.Ppu, 0, SpriteMeshType.FullRect);
                sprites[i].name = EquipmentCatalog.Id(i);
            }
        }
    }
}
