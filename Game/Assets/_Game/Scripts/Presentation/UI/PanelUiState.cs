using System.Collections.Generic;
using IdleGame.Domain;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 화면을 다시 만들어도(GameRoot.BuildViews — 화면 크기·안전 영역이 바뀔 때) 남겨 둘 아래 패널 상태 (2단계 검토 UI F9):
    /// 성장 탭의 [원 강화]·[SP 강화]와 강화 횟수, 마지막 뽑기 결과와 처음 얻은 표시, 장비 탭의 슬롯·강화 횟수.
    /// 아이폰은 세로 고정이라 시작할 때 말고는 다시 만들 일이 거의 없지만, 에디터·Android에서는 생긴다.
    /// </summary>
    public sealed class PanelUiState
    {
        /// <summary>성장 탭: 0 = 원 강화, 1 = SP 강화.</summary>
        public int UpgradeTab;
        public BuyAmount UpgradeAmount = BuyAmount.One;
        public readonly List<int> GachaLast = new List<int>();
        public readonly List<bool> GachaLastNew = new List<bool>();
        public EquipSlot EquipSlot = EquipSlot.Weapon;
        public BuyAmount EquipAmount = BuyAmount.One;
    }
}
