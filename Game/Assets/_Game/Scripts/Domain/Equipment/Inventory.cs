using System;

namespace IdleGame.Domain
{
    /// <summary>
    /// 가진 장비 (D77): 종류마다 수량·강화 레벨·도감 등록 여부, 슬롯마다 장착한 종류, 뽑기 천장까지 센 횟수.
    /// 강화 레벨은 종류마다 하나이고, 같은 종류 여러 개는 합성 재료다. 도감에 한 번 등록되면 수량이 0이 되어도 등록은 남는다.
    /// </summary>
    public sealed class Inventory
    {
        public readonly int[] Count = new int[EquipmentCatalog.Count];
        public readonly int[] Level = new int[EquipmentCatalog.Count];
        public readonly bool[] Registered = new bool[EquipmentCatalog.Count];
        readonly int[] equipped = { -1, -1 };

        /// <summary>마지막으로 천장 등급 이상이 나온 뒤 뽑은 횟수 (D79).</summary>
        public int GachaPity;

        /// <summary>슬롯에 장착한 장비 번호 (없으면 -1).</summary>
        public int Equipped(EquipSlot slot) => equipped[(int)slot];

        /// <summary>장착한다. 가진 장비(수량 1 이상)만, 슬롯이 맞아야 한다.</summary>
        public bool Equip(int index)
        {
            if (!EquipmentCatalog.IsValid(index) || Count[index] < 1) return false;
            equipped[(int)EquipmentCatalog.SlotOf(index)] = index;
            return true;
        }

        /// <summary>저장에서 되살릴 때: 가진 장비면 장착, 아니면 비운다.</summary>
        public void RestoreEquipped(EquipSlot slot, int index)
        {
            equipped[(int)slot] = EquipmentCatalog.IsValid(index) && EquipmentCatalog.SlotOf(index) == slot && Count[index] >= 1 ? index : -1;
        }

        /// <summary>합성 재료로 쓸 수 있는 수: 장착 중인 장비는 1개를 남긴다 (합성해도 장착이 풀리지 않게).</summary>
        public int Spare(int index)
        {
            int keep = equipped[(int)EquipmentCatalog.SlotOf(index)] == index ? 1 : 0;
            return Math.Max(0, Count[index] - keep);
        }

        /// <returns>처음 얻은 종류(도감에 새로 등록)면 true.</returns>
        public bool Add(int index, int amount = 1)
        {
            if (!EquipmentCatalog.IsValid(index) || amount <= 0) return false;
            Count[index] += amount;
            if (Registered[index]) return false;
            Registered[index] = true;
            return true;
        }
    }
}
