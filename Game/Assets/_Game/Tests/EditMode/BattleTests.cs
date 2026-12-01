using System.Collections.Generic;
using IdleGame.Core;
using IdleGame.Domain;
using NUnit.Framework;

namespace IdleGame.Tests
{
    /// <summary>자동 전투·스테이지·보스·사망 규칙 (01_game_design §4.3·§11, D48).</summary>
    public class BattleTests
    {
        [Test]
        public void FirstMonster_MatchesSimulatorTiming()
        {
            // 1스테이지: 몬스터 체력 30·공격력 5, 용사 공격력 10·초당 1회 → 3번째 공격(3초)에 처치, 그동안 2번 맞음
            var cfg = TestUtil.LoadBalance();
            var s = TestUtil.NewSession(cfg);
            var b = s.Battle;
            Assert.AreEqual(BattlePhase.Travel, b.Phase);
            Assert.AreEqual(1.5, b.PhaseRemaining, 1e-9);

            s.Tick(1.5);
            Assert.AreEqual(BattlePhase.Fight, b.Phase);
            Assert.AreEqual(30, b.Enemy.Hp, 1e-9);

            s.Tick(1.0);
            Assert.AreEqual(20, b.Enemy.Hp, 1e-9);
            Assert.AreEqual(95, b.HeroHp, 1e-9);
            s.Tick(1.0);
            Assert.AreEqual(10, b.Enemy.Hp, 1e-9);
            Assert.AreEqual(90, b.HeroHp, 1e-9);

            var events = TestUtil.Drain(s);
            s.Tick(1.0); // 3초: 같은 순간이면 용사가 먼저 → 처치, 맞지 않음
            events = TestUtil.Drain(s);
            Assert.AreEqual(1, TestUtil.Count(events, GameEventType.EnemyKilled));
            Assert.AreEqual(0, TestUtil.Count(events, GameEventType.EnemyAttacked));
            Assert.AreEqual(90, b.HeroHp, 1e-9);
            Assert.AreEqual(1, b.Kills);
            Assert.AreEqual(BattlePhase.Travel, b.Phase);
            Assert.AreEqual(3, s.Player.Wallet.Won.Value, 1e-9);
            Assert.AreEqual(2, s.Player.Exp, 1e-9);
        }

        [Test]
        public void LargeTicks_GiveSameResultAsSmallTicks()
        {
            var cfg = TestUtil.LoadBalance();
            var a = TestUtil.NewSession(cfg);
            var b = TestUtil.NewSession(cfg);
            for (int i = 0; i < 600; i++) a.Tick(0.05);
            for (int i = 0; i < 100; i++) b.Tick(0.3);
            Assert.AreEqual(a.Battle.Kills, b.Battle.Kills);
            Assert.AreEqual(a.Player.Wallet.Won.Value, b.Player.Wallet.Won.Value, 1e-6);
            Assert.AreEqual(a.Battle.HeroHp, b.Battle.HeroHp, 1e-6);
        }

        [Test]
        public void TenKills_ThenBoss_WithFullHp_ClearGivesRuby()
        {
            var cfg = TestUtil.LoadBalance();
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.WonStatLevels[(int)StatId.Atk] = 5;    // 공격력 20: 일반 몬스터(30)는 두 대, 보스(300)는 15초
            p.WonStatLevels[(int)StatId.Hp] = 20;    // 체력 776: 보스에게 14대 맞아도 버팀
            var s = TestUtil.NewSession(cfg, p);
            var events = new List<GameEvent>();

            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Kills >= 10, 120, events));
            Assert.IsTrue(s.Battle.NextIsBoss);
            Assert.Less(s.Battle.HeroHp, s.Battle.HeroMaxHp);   // 일반 몬스터에게 맞은 상태

            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.InBossFight, 5, events));
            Assert.AreEqual(s.Battle.HeroMaxHp, s.Battle.HeroHp, 1e-9); // D48
            Assert.AreEqual(30, s.Battle.BossTimeLeft, 0.06);
            Assert.AreEqual(300, s.Battle.Enemy.MaxHp, 1e-9);

            events.Clear();
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Player.CurrentStage == 2, 30, events));
            Assert.AreEqual(1, s.Player.HighestCleared);
            Assert.AreEqual(300 + 20, s.Player.Wallet.Ruby);
            Assert.AreEqual(1, TestUtil.Count(events, GameEventType.StageCleared));
            Assert.AreEqual(0, s.Battle.Kills);
            Assert.IsFalse(s.Player.Farming);
        }

        [Test]
        public void TenthStage_GivesMoreRuby()
        {
            var cfg = TestUtil.LoadBalance();
            Assert.AreEqual(20, StageMath.FirstClearRuby(cfg, 9));
            Assert.AreEqual(100, StageMath.FirstClearRuby(cfg, 10));
            Assert.AreEqual("1-10", StageMath.Label(cfg, 10));
            Assert.AreEqual("2-1", StageMath.Label(cfg, 11));
            Assert.AreEqual("10-10", StageMath.Label(cfg, 100));
        }

        [Test]
        public void BossTimeout_FarmsThenRetriesOnlyAfterUpgrade()
        {
            var cfg = TestUtil.LoadBalance(c => c.Boss.TimeLimit = 5);
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.WonStatLevels[(int)StatId.Atk] = 13;   // 일반 몬스터(30)는 한 방, 보스(300)는 5초 안에 못 잡음
            p.WonStatLevels[(int)StatId.Hp] = 60;    // 버틸 만큼
            var s = TestUtil.NewSession(cfg, p);
            var events = new List<GameEvent>();

            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.InBossFight, 120, events));
            events.Clear();
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Player.Farming, 10, events));
            Assert.AreEqual(1, TestUtil.Count(events, GameEventType.BossFailed));
            Assert.AreEqual(BattlePhase.Retreat, s.Battle.Phase);
            var fail = events.Find(e => e.Type == GameEventType.BossFailed);
            Assert.AreEqual((int)BossFailReason.Time, fail.Int);

            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Phase == BattlePhase.Travel, 3));
            Assert.AreEqual(0, s.Battle.Kills);
            Assert.AreEqual(s.Battle.HeroMaxHp, s.Battle.HeroHp, 1e-9);
            Assert.IsTrue(s.Battle.CanRequestBoss);

            // 강화 없이 10마리 더 → 자동으로 다시 도전하지 않음
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Kills >= 12, 120));
            Assert.IsFalse(s.Battle.BossEngaged);

            // 강화하면 다음 이동부터 다시 도전
            s.DevAddWon(1e6);
            Assert.IsTrue(s.Buy(StatId.Atk, BuyAmount.One));
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.BossEngaged, 10));
        }

        [Test]
        public void BossButton_RetriesImmediatelyWhileFarming()
        {
            var cfg = TestUtil.LoadBalance();
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.Farming = true;
            p.AutoBoss = false;
            var s = TestUtil.NewSession(cfg, p);
            Assert.AreEqual(BattlePhase.Travel, s.Battle.Phase);
            Assert.IsFalse(s.Battle.NextIsBoss);
            Assert.IsTrue(s.Battle.CanRequestBoss);
            Assert.IsTrue(s.RequestBoss());
            Assert.IsTrue(s.Battle.NextIsBoss);           // 다가오던 적이 보스로 바뀜
            Assert.IsFalse(s.Battle.CanRequestBoss);
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.InBossFight, 5));
        }

        [Test]
        public void AutoBossOff_StaysUntilButton()
        {
            var cfg = TestUtil.LoadBalance();
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.WonStatLevels[(int)StatId.Atk] = 40;
            p.AutoBoss = false;
            var s = TestUtil.NewSession(cfg, p);
            Assert.IsFalse(s.Battle.CanRequestBoss);
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Kills >= 11, 120));
            Assert.IsFalse(s.Battle.BossEngaged);
            Assert.IsTrue(s.Battle.CanRequestBoss);
            s.SetAutoBoss(true);
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.BossEngaged, 10));
        }

        [Test]
        public void Death_RestartsStageWithFullHp()
        {
            var cfg = TestUtil.LoadBalance(c => c.Monster.Atk0 = 60);   // 두 대 맞으면 쓰러짐
            var s = TestUtil.NewSession(cfg);
            var events = new List<GameEvent>();
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Phase == BattlePhase.Dead, 20, events));
            Assert.AreEqual(1, TestUtil.Count(events, GameEventType.HeroDied));
            Assert.AreEqual(0, s.Battle.HeroHp);
            Assert.AreEqual(2, s.Battle.PhaseRemaining, 0.06);
            events.Clear();
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Phase == BattlePhase.Travel, 3, events));
            Assert.AreEqual(1, TestUtil.Count(events, GameEventType.StageRestarted));
            Assert.AreEqual(0, s.Battle.Kills);
            Assert.AreEqual(s.Battle.HeroMaxHp, s.Battle.HeroHp, 1e-9);
            Assert.AreEqual(1, s.Player.CurrentStage);
        }

        [Test]
        public void BossDeath_CountsAsFailure()
        {
            var cfg = TestUtil.LoadBalance(c => c.Boss.AtkMult = 100);
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.WonStatLevels[(int)StatId.Atk] = 13;
            var s = TestUtil.NewSession(cfg, p);
            var events = new List<GameEvent>();
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Player.Farming, 120, events));
            var fail = events.Find(e => e.Type == GameEventType.BossFailed);
            Assert.AreEqual((int)BossFailReason.Hp, fail.Int);
            Assert.AreEqual(BattlePhase.Dead, s.Battle.Phase);
        }

        [Test]
        public void HpUpgradeMidFight_AddsTheIncrease()
        {
            var cfg = TestUtil.LoadBalance();
            var s = TestUtil.NewSession(cfg);
            s.Tick(1.5 + 1.0);       // 한 대 맞음 → 95/100
            Assert.AreEqual(95, s.Battle.HeroHp, 1e-9);
            s.DevAddWon(10);
            Assert.IsTrue(s.Buy(StatId.Hp, BuyAmount.One));    // 최대 체력 120
            Assert.AreEqual(120, s.Battle.HeroMaxHp, 1e-9);
            Assert.AreEqual(115, s.Battle.HeroHp, 1e-9);
        }

        [Test]
        public void Crit_UsesRandomAndCritDamage()
        {
            var cfg = TestUtil.LoadBalance();
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.WonStatLevels[(int)StatId.CritRate] = 500;   // 50%
            var s = TestUtil.NewSession(cfg, p, random: 0.2);  // 0.2 < 0.5 → 치명타
            var events = new List<GameEvent>();
            Assert.IsTrue(TestUtil.RunUntil(s, () => TestUtil.Count(events, GameEventType.HeroAttacked) > 0, 5, events));
            var hit = events.Find(e => e.Type == GameEventType.HeroAttacked);
            Assert.IsTrue(hit.Flag);
            Assert.AreEqual(15, hit.Amount, 1e-9);    // 10 × 150%
        }

        [Test]
        public void KillReward_StopsAtCap()
        {
            var cfg = TestUtil.LoadBalance();
            var s = TestUtil.NewSession(cfg);
            s.DevAddWon(Won.Cap - 1);
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Kills >= 1, 10));
            Assert.AreEqual(Won.Cap, s.Player.Wallet.Won.Value);
            Assert.IsTrue(s.Player.Wallet.Won.IsMax);
        }
    }
}
