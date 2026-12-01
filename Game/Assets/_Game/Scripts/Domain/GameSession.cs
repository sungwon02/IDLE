using System;
using System.Collections.Generic;
using IdleGame.Core;

namespace IdleGame.Domain
{
    public enum BuyAmount
    {
        One,
        Ten,
        Max,
    }

    public readonly struct PurchaseQuote
    {
        /// <summary>몇 번 강화하는지.</summary>
        public readonly int Count;
        public readonly double Cost;
        public readonly bool Affordable;
        /// <summary>최대 레벨이라 더 못 올림.</summary>
        public readonly bool MaxedOut;

        public PurchaseQuote(int count, double cost, bool affordable, bool maxedOut)
        {
            Count = count;
            Cost = cost;
            Affordable = affordable;
            MaxedOut = maxedOut;
        }
    }

    /// <summary>
    /// 게임 규칙의 입구. 화면은 여기만 호출하고(Tick·강화·SP·보스 도전), 일어난 일은 이벤트로 받는다.
    /// Unity를 모르므로 EditMode 테스트로 그대로 검증할 수 있다.
    /// </summary>
    public sealed class GameSession
    {
        readonly List<GameEvent> events = new List<GameEvent>();

        public BalanceConfig Config { get; }
        public PlayerState Player { get; }
        public IRandom Random { get; }
        public ITimeProvider Time { get; }
        public StatSheet Stats { get; private set; }
        public Battle Battle { get; }
        /// <summary>스탯이 바뀔 때마다 1씩 오른다.</summary>
        public int StatsVersion { get; private set; }
        /// <summary>저장할 만한 일(강화, 스테이지 클리어, 레벨업 등)이 생겼다. 저장한 쪽이 false로 돌린다.</summary>
        public bool SaveRequested { get; set; }

        public GameSession(BalanceConfig config, PlayerState player, IRandom random, ITimeProvider time)
        {
            var errors = config.Validate();
            if (errors.Count > 0) throw new ArgumentException("밸런스 데이터 오류: " + string.Join(" / ", errors));
            Config = config;
            Player = player;
            Random = random;
            Time = time;
            Stats = StatCalculator.Compute(config, player);
            Battle = new Battle(this);
        }

        public void Tick(double dt) => Battle.Tick(dt);

        /// <summary>쌓인 이벤트를 넘기고 비운다.</summary>
        public void DrainEvents(List<GameEvent> into)
        {
            into.AddRange(events);
            events.Clear();
        }

        // ------------------------------------------------------------ 원 스탯

        public int LevelOf(StatId id) => Player.WonStatLevels[(int)id];

        public PurchaseQuote Quote(StatId id, BuyAmount amount)
        {
            var d = Config.WonStat(id);
            int level = Player.WonStatLevels[(int)id];
            int remain = WonStatMath.Remaining(d, level);
            if (remain == 0) return new PurchaseQuote(0, 0, false, true);

            var won = Player.Wallet.Won;
            int count;
            switch (amount)
            {
                case BuyAmount.Ten:
                    count = Math.Min(10, remain);
                    break;
                case BuyAmount.Max:
                    count = Math.Max(1, WonStatMath.MaxAffordable(d, level, won));
                    break;
                default:
                    count = 1;
                    break;
            }
            double cost = WonStatMath.CostFor(d, level, count);
            return new PurchaseQuote(count, cost, won.CanAfford(cost), false);
        }

        public bool Buy(StatId id, BuyAmount amount)
        {
            var q = Quote(id, amount);
            if (q.MaxedOut || !q.Affordable) return false;
            if (!Player.Wallet.TrySpendWon(q.Cost, "WonStat:" + StatKeys.Key(id), Time.UtcNow)) return false;
            Player.WonStatLevels[(int)id] += q.Count;
            RefreshStats();
            Emit(GameEvent.StatUpgraded(id, q.Count));
            SaveRequested = true;
            return true;
        }

        // ------------------------------------------------------------ SP

        /// <summary>SP를 count만큼 쓴다 (남은 SP보다 많으면 남은 만큼). 쓴 SP 수를 돌려준다.</summary>
        public int SpendSp(SpStatId id, int count)
        {
            int n = Math.Min(count, Player.SpUnspent);
            if (n <= 0) return 0;
            Player.SpLevels[(int)id] += n;
            Player.SpUnspent -= n;
            RefreshStats();
            Emit(GameEvent.SpSpent(id, n));
            SaveRequested = true;
            return n;
        }

        // ------------------------------------------------------------ 스테이지

        public void SetAutoBoss(bool on)
        {
            if (Player.AutoBoss == on) return;
            Player.AutoBoss = on;
            if (on) Battle.AllowAutoRetry();
            SaveRequested = true;
        }

        public bool RequestBoss() => Battle.RequestBoss();

        // ------------------------------------------------------------ 개발용 (개발 빌드의 테스트 메뉴에서만 씀)

        public void DevAddWon(double amount)
        {
            Player.Wallet.AddWon(amount);
            SaveRequested = true;
        }

        // ------------------------------------------------------------ Battle이 부르는 것

        internal void Emit(GameEvent e) => events.Add(e);

        internal void GrantKill(Enemy e)
        {
            double won = e.Won * Stats.WonGain;
            double exp = e.Exp * Stats.ExpGain;
            Player.Wallet.AddWon(won);
            Emit(GameEvent.EnemyKilled(e.IsBoss, won, exp));
            if (Leveling.AddExp(Config, Player, exp, Time.UtcNow, events) > 0) SaveRequested = true;
        }

        internal void ClearStage()
        {
            int stage = Player.CurrentStage;
            long ruby = 0;
            if (stage > Player.HighestCleared)
            {
                Player.HighestCleared = stage;
                ruby = StageMath.FirstClearRuby(Config, stage);
                if (ruby > 0) Player.Wallet.AddRubyFree(ruby, "StageFirstClear:" + stage, Time.UtcNow);
            }
            Player.CurrentStage = stage + 1;
            Player.Farming = false;
            Emit(GameEvent.StageCleared(stage, ruby));
            if (ruby > 0) Emit(GameEvent.RubyGained(ruby));
            SaveRequested = true;
        }

        internal void OnBossFailed()
        {
            Player.Farming = true;
            SaveRequested = true;
        }

        void RefreshStats()
        {
            var before = Stats;
            Stats = StatCalculator.Compute(Config, Player);
            StatsVersion++;
            Battle.OnStatsChanged(before, Stats);
        }
    }
}
