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
    /// 최종 = (기본값 + 원 강화 증가분) × (1 + SP %) × (1 + 장착 효과 %) × (1 + 보유 효과 %) [× 일시 버프는 동료와 함께].
    /// 같은 묶음 안은 더하고 묶음끼리는 곱한다. 장비는 무기 → 공격력, 방어구 → 체력 (§6.3).
    /// %p 스탯(치명타 피해 SP)은 더한다. 치명타 확률은 100%에서 막는다.
    /// </summary>
    public static class StatCalculator
    {
        /// <summary>
        /// after가 before보다 오른 스탯이 하나라도 있나 (before가 없으면 true). 보스 자동 재도전 기준 (Battle, 01 §11.1):
        /// 보스에 실패했을 때의 스탯보다 올랐을 때만 다시 도전한다.
        /// </summary>
        public static bool AnyIncrease(StatSheet before, StatSheet after)
        {
            if (before == null) return true;
            static bool Up(double a, double b) => b > a + Math.Abs(a) * 1e-12;
            return Up(before.Atk, after.Atk) || Up(before.Hp, after.Hp) || Up(before.CritRate, after.CritRate)
                   || Up(before.CritDmg, after.CritDmg) || Up(before.AtkSpeed, after.AtkSpeed)
                   || Up(before.MoveSpeed, after.MoveSpeed) || Up(before.WonGain, after.WonGain)
                   || Up(before.ExpGain, after.ExpGain);
        }

        public static StatSheet Compute(BalanceConfig cfg, PlayerState p)
        {
            double V(StatId id) => WonStatMath.Value(cfg.WonStat(id), p.WonStatLevels[(int)id]);
            double Sp(SpStatId id) => p.SpLevels[(int)id] * cfg.SpStat(id).PerPoint;
            var inv = p.Equipment;

            return new StatSheet
            {
                Atk = V(StatId.Atk) * (1 + Sp(SpStatId.Atk)) * (1 + EquipPercent(cfg, inv, EquipSlot.Weapon))
                      * (1 + OwnPercent(cfg, inv, EquipSlot.Weapon)),
                Hp = V(StatId.Hp) * (1 + Sp(SpStatId.Hp)) * (1 + EquipPercent(cfg, inv, EquipSlot.Armor))
                     * (1 + OwnPercent(cfg, inv, EquipSlot.Armor)),
                CritRate = Math.Min(1.0, Math.Max(0.0, V(StatId.CritRate))),
                CritDmg = V(StatId.CritDmg) + Sp(SpStatId.CritDmg),
                AtkSpeed = Math.Max(0.01, V(StatId.AtkSpeed)),
                MoveSpeed = Math.Max(0.01, V(StatId.MoveSpeed)),
                WonGain = Math.Max(0.0, V(StatId.WonGain)),
                ExpGain = Math.Max(0.0, V(StatId.ExpGain)),
            };
        }

        /// <summary>그 슬롯에 장착한 장비 하나의 장착 효과 (비율).</summary>
        public static double EquipPercent(BalanceConfig cfg, Inventory inv, EquipSlot slot)
        {
            int i = inv.Equipped(slot);
            return i < 0 ? 0 : EquipmentMath.EquipEffect(cfg.Equipment, i, inv.Level[i]);
        }

        /// <summary>그 슬롯 장비 중 도감에 등록된 종류 모두의 보유 효과 합 (비율).</summary>
        public static double OwnPercent(BalanceConfig cfg, Inventory inv, EquipSlot slot)
        {
            double sum = 0;
            int start = (int)slot * EquipmentCatalog.PerSlot;
            for (int i = start; i < start + EquipmentCatalog.PerSlot; i++)
            {
                if (inv.Registered[i]) sum += EquipmentMath.OwnEffect(cfg.Equipment, i, inv.Level[i]);
            }
            return sum;
        }
    }
}
