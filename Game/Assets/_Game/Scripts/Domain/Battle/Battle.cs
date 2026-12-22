using System;

namespace IdleGame.Domain
{
    public enum BattlePhase
    {
        /// <summary>다음 적에게 가는 중 (배경이 흐름).</summary>
        Travel,
        Fight,
        /// <summary>용사가 쓰러짐 → 잠시 뒤 스테이지를 처음부터.</summary>
        Dead,
        /// <summary>보스 시간 초과 → 잠시 뒤 스테이지를 처음부터.</summary>
        Retreat,
    }

    public sealed class Enemy
    {
        public bool IsBoss;
        public double MaxHp;
        public double Hp;
        public double Atk;
        public double Won;
        public double Exp;
    }

    /// <summary>
    /// 자동 전투 (01_game_design §4.3·§11). 화면과 분리된 순수 계산이고, 화면은 이벤트를 받아 연출만 한다 (§11.3).
    /// 시뮬레이터(Tools/balance/sim_mvp.py)와 같은 규칙:
    /// - 이동(1.5초 ÷ 이동 속도) → 전투. 용사는 공격 간격(1 ÷ 공격 속도)마다, 적은 1초마다 공격하고, 둘 다 첫 공격은 간격만큼 지난 뒤.
    ///   같은 순간이면 용사가 먼저 친다.
    /// - 일반 몬스터 10마리 처치 → 보스. 보스 도전은 체력 가득으로 시작(D48), 제한 시간 30초.
    /// - 체력 0 → 잠시 뒤 그 스테이지 처음부터 (체력 가득, 처치 수 0). 체력 자연 회복은 없다 (D41).
    /// 시뮬레이터와 다른 점: 치명타는 평균값 대신 확률로 정한다. 시뮬레이터는 "이길 수 있을 때" 보스에 다시 도전하지만
    /// 게임은 그것을 미리 알 수 없으므로 아래 규칙을 쓴다.
    /// 📝 자동 보스 도전: 켜져 있으면 10마리를 채울 때마다 도전한다. 보스에 실패해 자동 사냥 중일 때는 실패했을 때보다 스탯이
    ///    하나라도 올랐거나(원 스탯·SP 강화, 2단계부터 장비) 자동 보스 도전을 다시 켠 경우에만 자동으로 다시 도전한다
    ///    (같은 전투력으로 실패를 되풀이하지 않게 — 약한 장비로 바꿨다가 되돌린 것은 오른 것이 아니다).
    ///    "보스 도전" 버튼은 자동 사냥 중이거나 10마리를 채웠을 때 쓸 수 있다.
    /// </summary>
    public sealed class Battle
    {
        const double Eps = 1e-9;

        readonly GameSession s;
        /// <summary>보스에 실패했을 때의 스탯 (자동 재도전 기준). null이면 다시 도전해도 된다 (새 스테이지·자동 도전을 다시 켬).</summary>
        StatSheet failStats;

        public BattlePhase Phase { get; private set; }
        /// <summary>이동·쓰러짐·후퇴 단계의 남은 시간(초).</summary>
        public double PhaseRemaining { get; private set; }
        public double PhaseDuration { get; private set; }
        /// <summary>이동 중일 때, 다가오는 적이 보스인지.</summary>
        public bool NextIsBoss { get; private set; }
        /// <summary>지금 싸우는 적 (이동 중에는 null).</summary>
        public Enemy Enemy { get; private set; }
        /// <summary>이 스테이지에서 잡은 일반 몬스터 수 (사망·보스 처치·재시작 때 0).</summary>
        public int Kills { get; private set; }
        public double HeroHp { get; private set; }
        public double HeroMaxHp { get; private set; }

        /// <summary>
        /// 최대 체력이 줄어 지금 체력이 0 아래로 내려갈 만큼이었을 때, 0 아래로 내려간 양 (2단계: 약한 방어구로 바꿀 때).
        /// 다시 강한 방어구로 바꾸면 이 빚부터 갚으므로 장비를 바꾸기만으로는 체력이 회복되지 않는다 (D41). 체력을 가득 채울 때 0.
        /// 빚이 있는 동안 체력은 0으로 보이고, 다음에 맞으면 쓰러진다 (예전처럼).
        /// </summary>
        double hpDebt;
        public double HeroTimeToHit { get; private set; }
        public double EnemyTimeToHit { get; private set; }
        public double EnemyAttackInterval { get; private set; }
        public double BossTimeLeft { get; private set; }
        public bool BossRequested { get; private set; }

        public int KillsNeeded => s.Config.Stage.KillsPerStage;
        public bool InBossFight => Phase == BattlePhase.Fight && Enemy != null && Enemy.IsBoss;
        public bool BossEngaged => InBossFight || (Phase == BattlePhase.Travel && NextIsBoss);
        public bool CanRequestBoss => !BossEngaged && !BossRequested && (s.Player.Farming || Kills >= KillsNeeded);

        internal Battle(GameSession session)
        {
            s = session;
            HeroMaxHp = s.Stats.Hp;
            FillHp();
            StartTravel();
        }

        public void Tick(double dt)
        {
            if (!(dt > 0) || double.IsInfinity(dt)) return;
            int guard = 0;
            while (dt > Eps && guard++ < 10000)
            {
                if (Phase == BattlePhase.Fight)
                {
                    dt = StepFight(dt);
                }
                else
                {
                    double step = Math.Min(dt, PhaseRemaining);
                    PhaseRemaining -= step;
                    dt -= step;
                    if (PhaseRemaining <= Eps) EndTimedPhase();
                }
            }
        }

        internal bool RequestBoss()
        {
            if (!CanRequestBoss) return false;
            BossRequested = true;
            if (Phase == BattlePhase.Travel) StartTravel(); // 다가오는 적을 보스로 바꾼다
            return true;
        }

        internal void AllowAutoRetry() => failStats = null;

        internal void OnStatsChanged(StatSheet before, StatSheet after)
        {
            HeroMaxHp = after.Hp;
            if (Phase == BattlePhase.Dead) return;
            // 강화한 체력만큼 지금 체력도 늘린다 (가득 채우지는 않음 — 회복 없음, D41).
            // 줄어든 만큼은 빼되 0 아래로 내려간 양은 빚으로 남긴다 (약한 방어구 ↔ 강한 방어구를 바꿔 가며 회복하지 못하게)
            double hp = Math.Min(HeroMaxHp, HeroHp - hpDebt + (after.Hp - before.Hp));
            hpDebt = hp < 0 ? -hp : 0;
            HeroHp = Math.Max(0, hp);
        }

        /// <summary>체력을 가득 채운다 (새 스테이지·보스 도전·다시 시작).</summary>
        void FillHp()
        {
            HeroHp = HeroMaxHp;
            hpDebt = 0;
        }

        double StepFight(double dt)
        {
            bool boss = Enemy.IsBoss;
            double next = Math.Min(HeroTimeToHit, EnemyTimeToHit);
            if (boss) next = Math.Min(next, BossTimeLeft);
            double step = Math.Max(0, Math.Min(dt, next));
            HeroTimeToHit -= step;
            EnemyTimeToHit -= step;
            if (boss) BossTimeLeft -= step;
            dt -= step;

            if (HeroTimeToHit <= Eps)
            {
                HeroTimeToHit += s.Stats.AttackInterval;
                HeroStrike();
                if (Phase != BattlePhase.Fight) return dt;
            }
            if (EnemyTimeToHit <= Eps)
            {
                EnemyTimeToHit += EnemyAttackInterval;
                EnemyStrike();
                if (Phase != BattlePhase.Fight) return dt;
            }
            if (boss && BossTimeLeft <= Eps) BossTimeout();
            return dt;
        }

        void HeroStrike()
        {
            var st = s.Stats;
            bool crit = st.CritRate > 0 && s.Random.NextDouble() < st.CritRate;
            double damage = st.Atk * (crit ? st.CritDmg : 1.0);
            Enemy.Hp -= damage;
            s.Emit(GameEvent.HeroAttacked(damage, crit));
            if (Enemy.Hp <= Enemy.MaxHp * 1e-9)
            {
                Enemy.Hp = 0;
                OnEnemyKilled();
            }
        }

        void OnEnemyKilled()
        {
            var e = Enemy;
            s.GrantKill(e);
            if (e.IsBoss)
            {
                s.ClearStage();
                Kills = 0;
                FillHp(); // 새 스테이지는 체력 가득으로 시작
                failStats = null;
            }
            else
            {
                Kills++;
            }
            StartTravel();
        }

        void EnemyStrike()
        {
            double damage = Enemy.Atk;
            HeroHp = Math.Max(0, HeroHp - damage);
            s.Emit(GameEvent.EnemyAttacked(damage));
            if (HeroHp > HeroMaxHp * 1e-9) return;

            HeroHp = 0;
            hpDebt = 0;
            bool boss = Enemy.IsBoss;
            s.Emit(GameEvent.HeroDied(boss));
            if (boss) FailBoss(BossFailReason.Hp);
            SetTimedPhase(BattlePhase.Dead, s.Config.Stage.DeathPenaltySeconds);
        }

        void BossTimeout()
        {
            FailBoss(BossFailReason.Time);
            SetTimedPhase(BattlePhase.Retreat, s.Config.Stage.RetreatSeconds);
        }

        void FailBoss(BossFailReason reason)
        {
            failStats = s.Stats;   // RefreshStats는 새 StatSheet를 만들고 고치지 않으므로 그대로가 그때의 스탯
            s.OnBossFailed();
            s.Emit(GameEvent.BossFailed(reason));
        }

        void EndTimedPhase()
        {
            if (Phase == BattlePhase.Travel) Spawn();
            else RestartStage();
        }

        void Spawn()
        {
            bool boss = NextIsBoss;
            var cfg = s.Config;
            int stage = s.Player.CurrentStage;
            var st = boss ? StageMath.Boss(cfg, stage) : StageMath.Mob(cfg, stage);
            Enemy = new Enemy { IsBoss = boss, MaxHp = st.Hp, Hp = st.Hp, Atk = st.Atk, Won = st.Won, Exp = st.Exp };
            Phase = BattlePhase.Fight;
            PhaseRemaining = PhaseDuration = 0;
            HeroTimeToHit = s.Stats.AttackInterval;
            EnemyAttackInterval = boss ? cfg.Boss.AttackInterval : cfg.Monster.AttackInterval;
            EnemyTimeToHit = EnemyAttackInterval;
            if (boss)
            {
                FillHp(); // D48: 보스 도전은 체력 가득으로 시작
                BossTimeLeft = cfg.Boss.TimeLimit;
            }
            s.Emit(GameEvent.EnemySpawned(boss));
        }

        void RestartStage()
        {
            Kills = 0;
            FillHp();
            Enemy = null;
            s.Emit(GameEvent.StageRestarted(s.Player.CurrentStage));
            StartTravel();
        }

        void StartTravel()
        {
            var p = s.Player;
            bool boss = false;
            if (BossRequested)
            {
                boss = true;
                BossRequested = false;
            }
            else if (p.AutoBoss && Kills >= KillsNeeded && (!p.Farming || StatCalculator.AnyIncrease(failStats, s.Stats)))
            {
                boss = true;
            }
            NextIsBoss = boss;
            Enemy = null;
            SetTimedPhase(BattlePhase.Travel, s.Config.Stage.TravelSeconds / s.Stats.MoveSpeed);
            s.Emit(GameEvent.TravelStarted(boss));
        }

        void SetTimedPhase(BattlePhase phase, double seconds)
        {
            Phase = phase;
            PhaseDuration = PhaseRemaining = Math.Max(0, seconds);
        }
    }
}
