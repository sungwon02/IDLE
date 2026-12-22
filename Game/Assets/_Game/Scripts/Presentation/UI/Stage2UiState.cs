using System.Collections.Generic;
using IdleGame.Domain;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 화면을 다시 만들어도(GameRoot.BuildViews — 화면 크기·안전 영역이 바뀔 때) 남겨 둘 2단계 탭 상태 (검토 UI F9):
    /// 마지막 뽑기 결과와 처음 얻은 표시, 장비 탭의 슬롯·강화 횟수.
    /// </summary>
    public sealed class Stage2UiState
    {
        public readonly List<int> GachaLast = new List<int>();
        public readonly List<bool> GachaLastNew = new List<bool>();
        public EquipSlot EquipSlot = EquipSlot.Weapon;
        public BuyAmount EquipAmount = BuyAmount.One;
    }
}
