using System;
using System.Collections.Generic;

namespace IdleGame.Domain
{
    /// <summary>레벨·경험치 (01_game_design §5). 필요 경험치 (L → L+1) = 기본 × 증가율^(L−1).</summary>
    public static class Leveling
    {
        public static double ExpNeed(BalanceConfig cfg, int level) =>
            cfg.Level.ExpNeedBase * Math.Pow(cfg.Level.ExpNeedGrowth, Math.Max(0, level - 1));

        /// <summary>경험치를 더하고 오른 레벨 수를 돌려준다. 레벨마다 SP, N레벨마다 루비.</summary>
        public static int AddExp(BalanceConfig cfg, PlayerState p, double amount, DateTime utc, List<GameEvent> events)
        {
            if (!(amount > 0) || double.IsInfinity(amount)) return 0;
            p.Exp += amount;
            int gained = 0;
            while (gained < 10000)
            {
                double need = ExpNeed(cfg, p.Level);
                if (p.Exp < need) break;
                p.Exp -= need;
                p.Level++;
                gained++;
                p.SpUnspent += cfg.Level.SpPerLevel;
                events?.Add(GameEvent.LevelUp(p.Level));
                var r = cfg.Ruby;
                if (r.LevelEvery > 0 && r.LevelReward > 0 && p.Level % r.LevelEvery == 0)
                {
                    p.Wallet.AddRubyFree(r.LevelReward, "Level:" + p.Level, utc);
                    events?.Add(GameEvent.RubyGained(r.LevelReward));
                }
            }
            return gained;
        }
    }
}
