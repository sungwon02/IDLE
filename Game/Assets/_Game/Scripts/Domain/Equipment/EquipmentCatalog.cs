namespace IdleGame.Domain
{
    public enum EquipSlot
    {
        Weapon,
        Armor,
    }

    /// <summary>
    /// 장비 48종 (D77, 01_game_design §6.1): 슬롯 2 × 등급 6 × 단계 4.
    /// 번호(index) = 슬롯 × 24 + 순위. 순위(rank) = 등급 × 4 + (4 − 단계) → 일반4 = 0 … 초월1 = 23.
    /// 단계는 문서 표기대로 4(낮음) → 1(높음). 저장에 쓰는 이름(id)은 "weapon.rare.3"처럼 쓴다 (번호가 바뀌어도 저장이 안 깨지게).
    /// </summary>
    public static class EquipmentCatalog
    {
        public const int SlotCount = 2;
        public const int GradeCount = 6;
        public const int StepsPerGrade = 4;
        public const int PerSlot = GradeCount * StepsPerGrade;
        public const int Count = SlotCount * PerSlot;
        public const int MaxRank = PerSlot - 1;

        /// <summary>레전더리 (천장이 보장하는 가장 낮은 등급의 기본값).</summary>
        public const int Legendary = 4;

        static readonly string[] GradeKeys = { "common", "rare", "epic", "unique", "legendary", "transcend" };
        static readonly string[] SlotKeys = { "weapon", "armor" };

        /// <summary>화면 표기 (D56).</summary>
        public static readonly string[] GradeNames = { "일반", "희귀", "에픽", "유니크", "레전더리", "초월" };

        /// <summary>등급 영문 키 (저장 이름·그림 파일 이름에 씀): common … transcend.</summary>
        public static string GradeKey(int grade) => GradeKeys[grade];

        public static int Index(EquipSlot slot, int rank) => (int)slot * PerSlot + rank;

        /// <param name="grade">0 = 일반 … 5 = 초월</param>
        /// <param name="step">4(낮음) … 1(높음)</param>
        public static int Index(EquipSlot slot, int grade, int step) => Index(slot, RankOf(grade, step));

        public static int RankOf(int grade, int step) => grade * StepsPerGrade + (StepsPerGrade - step);

        public static EquipSlot SlotOf(int index) => (EquipSlot)(index / PerSlot);

        public static int RankOfIndex(int index) => index % PerSlot;

        public static int GradeOf(int index) => RankOfIndex(index) / StepsPerGrade;

        /// <summary>단계: 4(낮음) … 1(높음).</summary>
        public static int StepOf(int index) => StepsPerGrade - RankOfIndex(index) % StepsPerGrade;

        /// <summary>슬롯에서 가장 높은 장비 (초월1): 합성할 수 없다.</summary>
        public static bool IsTop(int index) => RankOfIndex(index) == MaxRank;

        public static bool IsValid(int index) => index >= 0 && index < Count;

        public static string Id(int index) => SlotKeys[(int)SlotOf(index)] + "." + GradeKeys[GradeOf(index)] + "." + StepOf(index);

        public static bool TryParse(string id, out int index)
        {
            index = -1;
            if (string.IsNullOrEmpty(id)) return false;
            var parts = id.Split('.');
            if (parts.Length != 3) return false;
            int slot = System.Array.IndexOf(SlotKeys, parts[0]);
            int grade = System.Array.IndexOf(GradeKeys, parts[1]);
            if (slot < 0 || grade < 0 || !int.TryParse(parts[2], out int step) || step < 1 || step > StepsPerGrade) return false;
            index = Index((EquipSlot)slot, grade, step);
            return true;
        }

        /// <summary>임시 화면 표기 ("희귀 3단계 무기"). 장비마다 이름은 그림과 함께 정한다 (D78).</summary>
        public static string Label(int index) =>
            GradeNames[GradeOf(index)] + " " + StepOf(index) + "단계 " + (SlotOf(index) == EquipSlot.Weapon ? "무기" : "방어구");
    }
}
