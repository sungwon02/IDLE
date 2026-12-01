using System;

namespace IdleGame.Domain
{
    public readonly struct EnemyStats
    {
        public readonly double Hp;
        public readonly double Atk;
        public readonly double Won;
        public readonly double Exp;

        public EnemyStats(double hp, double atk, double won, double exp)
        {
            Hp = hp;
            Atk = atk;
            Won = won;
            Exp = exp;
        }
    }

    /// <summary>스테이지별 몬스터 수치 (01_game_design §11.2). s = 처음부터 센 스테이지 번호 (1부터).</summary>
    public static class StageMath
    {
        public static EnemyStats Mob(BalanceConfig cfg, int stage)
        {
            var m = cfg.Monster;
            int k = Math.Max(0, stage - 1);
            return new EnemyStats(
                m.Hp0 * Math.Pow(m.HpGrowth, k),
                m.Atk0 * Math.Pow(m.AtkGrowth, k),
                m.Won0 * Math.Pow(m.WonGrowth, k),
                m.Exp0 * Math.Pow(m.ExpGrowth, k));
        }

        public static EnemyStats Boss(BalanceConfig cfg, int stage)
        {
            var b = cfg.Boss;
            var e = Mob(cfg, stage);
            return new EnemyStats(e.Hp * b.HpMult, e.Atk * b.AtkMult, e.Won * b.WonMult, e.Exp * b.ExpMult);
        }

        public static int Chapter(BalanceConfig cfg, int stage) => (Math.Max(1, stage) - 1) / cfg.Stage.StagesPerChapter + 1;

        public static int StageInChapter(BalanceConfig cfg, int stage) => (Math.Max(1, stage) - 1) % cfg.Stage.StagesPerChapter + 1;

        /// <summary>화면 표기 (예: 3-7).</summary>
        public static string Label(BalanceConfig cfg, int stage) => Chapter(cfg, stage) + "-" + StageInChapter(cfg, stage);

        /// <summary>첫 클리어 루비: 10번째 스테이지마다 더 많이 (01_game_design §3.5).</summary>
        public static long FirstClearRuby(BalanceConfig cfg, int stage) =>
            stage % 10 == 0 ? cfg.Ruby.TenthStageFirstClear : cfg.Ruby.StageFirstClear;
    }
}
