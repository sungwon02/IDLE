using System;

namespace IdleGame.Domain
{
    /// <summary>최종 스탯 (전투가 쓰는 값).</summary>
    public sealed class StatSheet
    {
        public double Atk;
        public double Hp;
        /// <summary>0~1.</summary>
        public double CritRate;
        /// <summary>배수 (1.5 = 150%).</summary>
        public double CritDmg;
        /// <summary>초당 공격 횟수.</summary>
        public double AtkSpeed;
        /// <summary>배수 (1.0 = 100%).</summary>
        public double MoveSpeed;
        public double WonGain;
        public double ExpGain;

        public double AttackInterval => 1.0 / AtkSpeed;
    }

    /// <summary>
    /// 스탯 계산은 여기 한 곳에서만 한다 (01_game_design §8).
    /// 최종 = (기본값 + 원 강화 증가분) × (1 + SP %) [× 장착 × 보유 × 버프는 2단계부터].
    /// %p 스탯(치명타 피해 SP)은 더한다. 치명타 확률은 100%에서 막는다.
    /// </summary>
    public static class StatCalculator
    {
        public static StatSheet Compute(BalanceConfig cfg, PlayerState p)
        {
            double V(StatId id) => WonStatMath.Value(cfg.WonStat(id), p.WonStatLevels[(int)id]);
            double Sp(SpStatId id) => p.SpLevels[(int)id] * cfg.SpStat(id).PerPoint;

            return new StatSheet
            {
                Atk = V(StatId.Atk) * (1 + Sp(SpStatId.Atk)),
                Hp = V(StatId.Hp) * (1 + Sp(SpStatId.Hp)),
                CritRate = Math.Min(1.0, Math.Max(0.0, V(StatId.CritRate))),
                CritDmg = V(StatId.CritDmg) + Sp(SpStatId.CritDmg),
                AtkSpeed = Math.Max(0.01, V(StatId.AtkSpeed)),
                MoveSpeed = Math.Max(0.01, V(StatId.MoveSpeed)),
                WonGain = Math.Max(0.0, V(StatId.WonGain)),
                ExpGain = Math.Max(0.0, V(StatId.ExpGain)),
            };
        }
    }
}
