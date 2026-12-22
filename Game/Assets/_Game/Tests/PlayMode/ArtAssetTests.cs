using IdleGame.Domain;
using IdleGame.Presentation;
using NUnit.Framework;

namespace IdleGame.Tests
{
    /// <summary>
    /// 2단계 그림이 빠짐없이 들어 있는지 (Resources): 무기를 든 용사 시트 24장이 기본 시트와 같은 칸 배치로 풀리고, 장비 아이콘 48종이 있다.
    /// 그림이 없거나 크기가 다르면 게임은 경고만 남기고 기본 그림을 쓰므로 여기서 잡는다 (2단계 검토 ART-1).
    /// </summary>
    public class ArtAssetTests
    {
        static readonly string[] Anims = { "idle", "run", "attack", "hit", "death" };

        [Test]
        public void EveryWeaponSheet_LoadsWithTheDefaultLayout()
        {
            var basic = ArtLibrary.Hero();
            for (int rank = 0; rank < EquipmentCatalog.PerSlot; rank++)
            {
                int index = EquipmentCatalog.Index(EquipSlot.Weapon, rank);
                string file = $"hero_v2_{EquipmentCatalog.GradeKey(EquipmentCatalog.GradeOf(index))}_{EquipmentCatalog.StepOf(index)}_sheet";
                var sheet = ArtLibrary.Hero(index);
                StringAssert.Contains(file, sheet.Key, "무기 그림 대신 기본 칼 그림이 나옴: " + EquipmentCatalog.Id(index));
                foreach (var name in Anims)
                {
                    Assert.IsNotNull(sheet.Get(name), $"{file} {name}");
                    Assert.AreEqual(basic.Get(name).Frames.Length, sheet.Get(name).Frames.Length, $"{file} {name}");
                }
            }
        }

        [Test]
        public void EveryItemIcon_Exists()
        {
            for (int i = 0; i < EquipmentCatalog.Count; i++)
            {
                var sprite = ItemIcons.Get(i);
                Assert.IsNotNull(sprite, EquipmentCatalog.Id(i));
                Assert.AreEqual(ItemIcons.Cell, (int)sprite.rect.width, EquipmentCatalog.Id(i));
                Assert.AreEqual(ItemIcons.Cell, (int)sprite.rect.height, EquipmentCatalog.Id(i));
            }
        }
    }
}
