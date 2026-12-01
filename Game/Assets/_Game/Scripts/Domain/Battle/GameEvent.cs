namespace IdleGame.Domain
{
    public enum GameEventType
    {
        /// <summary>다음 적에게 이동 시작. Flag = 다음 적이 보스.</summary>
        TravelStarted,
        /// <summary>적이 나타나 전투 시작. Flag = 보스.</summary>
        EnemySpawned,
        /// <summary>용사의 공격이 맞음. Amount = 피해, Flag = 치명타.</summary>
        HeroAttacked,
        /// <summary>적의 공격이 맞음. Amount = 피해.</summary>
        EnemyAttacked,
        /// <summary>적 처치. Flag = 보스, Amount = 얻은 원, Amount2 = 얻은 경험치.</summary>
        EnemyKilled,
        /// <summary>레벨업. Int = 새 레벨.</summary>
        LevelUp,
        /// <summary>루비 획득. Amount = 개수.</summary>
        RubyGained,
        /// <summary>보스 처치로 스테이지 클리어. Int = 깬 스테이지, Amount = 첫 클리어 루비 (없으면 0).</summary>
        StageCleared,
        /// <summary>보스 실패. Int = BossFailReason.</summary>
        BossFailed,
        /// <summary>용사 쓰러짐. Flag = 보스전에서.</summary>
        HeroDied,
        /// <summary>스테이지를 처음부터 다시 시작 (체력 가득). Int = 스테이지.</summary>
        StageRestarted,
        /// <summary>원 스탯 강화. Int = StatId, Amount = 올린 횟수.</summary>
        StatUpgraded,
        /// <summary>SP 사용. Int = SpStatId, Amount = 쓴 SP.</summary>
        SpSpent,
    }

    public enum BossFailReason
    {
        None,
        /// <summary>제한 시간 안에 못 잡음.</summary>
        Time,
        /// <summary>잡기 전에 쓰러짐.</summary>
        Hp,
    }

    /// <summary>Domain에서 일어난 일. 화면은 이것을 받아 연출만 한다 (02_tech_design §3.8).</summary>
    public readonly struct GameEvent
    {
        public readonly GameEventType Type;
        public readonly double Amount;
        public readonly double Amount2;
        public readonly bool Flag;
        public readonly int Int;

        GameEvent(GameEventType type, double amount = 0, double amount2 = 0, bool flag = false, int value = 0)
        {
            Type = type;
            Amount = amount;
            Amount2 = amount2;
            Flag = flag;
            Int = value;
        }

        public static GameEvent TravelStarted(bool bossNext) => new GameEvent(GameEventType.TravelStarted, flag: bossNext);
        public static GameEvent EnemySpawned(bool boss) => new GameEvent(GameEventType.EnemySpawned, flag: boss);
        public static GameEvent HeroAttacked(double damage, bool crit) => new GameEvent(GameEventType.HeroAttacked, damage, flag: crit);
        public static GameEvent EnemyAttacked(double damage) => new GameEvent(GameEventType.EnemyAttacked, damage);
        public static GameEvent EnemyKilled(bool boss, double won, double exp) => new GameEvent(GameEventType.EnemyKilled, won, exp, boss);
        public static GameEvent LevelUp(int level) => new GameEvent(GameEventType.LevelUp, value: level);
        public static GameEvent RubyGained(long amount) => new GameEvent(GameEventType.RubyGained, amount);
        public static GameEvent StageCleared(int stage, long ruby) => new GameEvent(GameEventType.StageCleared, ruby, value: stage);
        public static GameEvent BossFailed(BossFailReason reason) => new GameEvent(GameEventType.BossFailed, value: (int)reason);
        public static GameEvent HeroDied(bool inBoss) => new GameEvent(GameEventType.HeroDied, flag: inBoss);
        public static GameEvent StageRestarted(int stage) => new GameEvent(GameEventType.StageRestarted, value: stage);
        public static GameEvent StatUpgraded(StatId id, int count) => new GameEvent(GameEventType.StatUpgraded, count, value: (int)id);
        public static GameEvent SpSpent(SpStatId id, int count) => new GameEvent(GameEventType.SpSpent, count, value: (int)id);

        public override string ToString() => $"{Type}(amount={Amount}, amount2={Amount2}, flag={Flag}, int={Int})";
    }
}
