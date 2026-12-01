using System;
using IdleGame.Core;

namespace IdleGame.Domain
{
    /// <summary>원 스탯 공식 (01_game_design §4.1, D64).</summary>
    public static class WonStatMath
    {
        /// <summary>강화 증가분 = 1레벨당 × L × 구간배율^⌊L / N⌋.</summary>
        public static double Increase(WonStatDef d, int level)
        {
            double inc = d.Step * level;
            if (d.MilestoneEvery > 0) inc *= Math.Pow(d.MilestoneMult, level / d.MilestoneEvery);
            return inc;
        }

        public static double Value(WonStatDef d, int level) => d.Base + Increase(d, level);

        /// <summary>L → L+1 비용 = 첫 강화 비용 × 증가율^L.</summary>
        public static double Cost(WonStatDef d, int level) => d.Cost0 * Math.Pow(d.CostGrowth, level);

        /// <summary>L에서 count번 강화하는 비용 (등비수열 합).</summary>
        public static double CostFor(WonStatDef d, int level, int count)
        {
            if (count <= 0) return 0;
            double g = d.CostGrowth;
            if (Math.Abs(g - 1) < 1e-12) return d.Cost0 * count;
            return d.Cost0 * Math.Pow(g, level) * (Math.Pow(g, count) - 1) / (g - 1);
        }

        /// <summary>최대 레벨까지 남은 횟수 (제한 없으면 int.MaxValue).</summary>
        public static int Remaining(WonStatDef d, int level) => d.HasMax ? Math.Max(0, d.MaxLevel - level) : int.MaxValue;

        /// <summary>가진 원으로 한 번에 살 수 있는 최대 횟수.</summary>
        public static int MaxAffordable(WonStatDef d, int level, Won won)
        {
            int remain = Remaining(d, level);
            if (remain == 0) return 0;
            double c0 = Cost(d, level);
            if (!won.CanAfford(c0)) return 0;

            double g = d.CostGrowth;
            double estimate = Math.Abs(g - 1) < 1e-12
                ? Math.Floor(won.Value / d.Cost0)
                : Math.Floor(Math.Log(1 + won.Value * (g - 1) / c0) / Math.Log(g));
            int k = (int)Math.Max(1, Math.Min(Math.Min(estimate, remain), 100000));
            // 로그 계산 오차 보정 (±1 안팎)
            while (k > 1 && !won.CanAfford(CostFor(d, level, k))) k--;
            while (k < remain && k < 100000 && won.CanAfford(CostFor(d, level, k + 1))) k++;
            return k;
        }
    }
}
