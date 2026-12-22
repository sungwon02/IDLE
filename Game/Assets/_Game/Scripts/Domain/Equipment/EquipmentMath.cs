using System;
using IdleGame.Core;

namespace IdleGame.Domain
{
    /// <summary>
    /// 장비 공식 (01_game_design §6.3·§6.4, D64). 📝 수치는 balance.json의 기본값.
    /// 기본 장착 효과 = equipBase × rankGrowth^순위 (일반4 10% … 초월1 약 662%), 기본 보유 효과 = 기본 장착 × ownRatio.
    /// 강화 레벨 L: 장착 = 기본 장착 × (1 + levelBonus·L), 보유 = 기본 보유 × (1 + levelBonus·L) × ownMilestoneMult^⌊L / ownMilestoneEvery⌋.
    /// 강화 비용 (L → L+1) = 등급별 첫 비용 × enhanceCostGrowth^L.
    /// </summary>
    public static class EquipmentMath
    {
        public static double BaseEquip(EquipmentDef d, int index) =>
            d.EquipBase * Math.Pow(d.RankGrowth, EquipmentCatalog.RankOfIndex(index));

        /// <summary>장착 효과 (비율, 0.10 = +10%): 무기는 공격력, 방어구는 체력.</summary>
        public static double EquipEffect(EquipmentDef d, int index, int level) =>
            BaseEquip(d, index) * (1 + d.LevelBonus * Math.Max(0, level));

        /// <summary>보유 효과 (비율): 도감에 등록된 종류마다 한 번 (수량이 0이어도 유지).</summary>
        public static double OwnEffect(EquipmentDef d, int index, int level)
        {
            int l = Math.Max(0, level);
            double v = BaseEquip(d, index) * d.OwnRatio * (1 + d.LevelBonus * l);
            if (d.OwnMilestoneEvery > 0) v *= Math.Pow(d.OwnMilestoneMult, l / d.OwnMilestoneEvery);
            return v;
        }

        public static double EnhanceCost(EquipmentDef d, int index, int level) =>
            d.EnhanceCost0[EquipmentCatalog.GradeOf(index)] * Math.Pow(d.EnhanceCostGrowth, level);

        /// <summary>L에서 count번 강화하는 비용 (등비수열 합).</summary>
        public static double EnhanceCostFor(EquipmentDef d, int index, int level, int count)
        {
            if (count <= 0) return 0;
            double c0 = d.EnhanceCost0[EquipmentCatalog.GradeOf(index)];
            double g = d.EnhanceCostGrowth;
            if (Math.Abs(g - 1) < 1e-12) return c0 * count;
            return c0 * Math.Pow(g, level) * (Math.Pow(g, count) - 1) / (g - 1);
        }

        public static int Remaining(EquipmentDef d, int level) => Math.Max(0, d.MaxLevel - level);

        /// <summary>가진 원으로 한 번에 강화할 수 있는 최대 횟수.</summary>
        public static int MaxAffordable(EquipmentDef d, int index, int level, Won won)
        {
            int remain = Remaining(d, level);
            if (remain == 0) return 0;
            double c0 = EnhanceCost(d, index, level);
            if (!won.CanAfford(c0)) return 0;
            double g = d.EnhanceCostGrowth;
            double estimate = Math.Abs(g - 1) < 1e-12
                ? Math.Floor(won.Value / c0)
                : Math.Floor(Math.Log(1 + won.Value * (g - 1) / c0) / Math.Log(g));
            int k = (int)Math.Max(1, Math.Min(estimate, remain));
            while (k > 1 && !won.CanAfford(EnhanceCostFor(d, index, level, k))) k--;
            while (k < remain && won.CanAfford(EnhanceCostFor(d, index, level, k + 1))) k++;
            return k;
        }

        /// <summary>확률표에서 하나 고른다 (r = 0 이상 1 미만). 합이 1보다 조금 모자라도 마지막 칸으로 떨어진다.</summary>
        public static int Pick(double[] rates, double r)
        {
            double acc = 0;
            for (int i = 0; i < rates.Length; i++)
            {
                acc += rates[i];
                if (r < acc) return i;
            }
            for (int i = rates.Length - 1; i >= 0; i--)
            {
                if (rates[i] > 0) return i;
            }
            return 0;
        }

        /// <summary>단계 확률표 [4단계, 3단계, 2단계, 1단계]에서 고른 칸 → 단계 (4 … 1).</summary>
        public static int StepFromPick(int pick) => EquipmentCatalog.StepsPerGrade - pick;

        /// <summary>
        /// 뽑기에서 장비 하나가 나올 최종 확률 (확률표 화면용, 01 §6.6). 천장은 빼고 계산한 확률이다.
        /// 슬롯은 무기·방어구 반반.
        /// </summary>
        public static double GachaChance(EquipmentDef d, int index)
        {
            int grade = EquipmentCatalog.GradeOf(index);
            int stepPick = EquipmentCatalog.StepsPerGrade - EquipmentCatalog.StepOf(index);
            return d.Gacha.GradeRates[grade] * d.Gacha.StepRates[stepPick] / EquipmentCatalog.SlotCount;
        }

        /// <summary>
        /// 천장 뽑기(D79)에서 등급이 나올 확률: 천장 등급 이상끼리 원래 확률의 비율로 나눈다 (GameSession.PickAtLeast와 같은 규칙).
        /// 천장 등급보다 낮으면 0. 확률표 화면에 보여 준다.
        /// </summary>
        public static double PityGradeChance(GachaDef g, int grade)
        {
            if (grade < g.PityMinGrade || grade >= g.GradeRates.Length) return 0;
            double total = 0;
            for (int i = g.PityMinGrade; i < g.GradeRates.Length; i++) total += g.GradeRates[i];
            return total > 0 ? g.GradeRates[grade] / total : 0;
        }
    }
}
