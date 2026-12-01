using System;
using System.Collections.Generic;
using IdleGame.Core;
using IdleGame.Domain;
using IdleGame.Infrastructure;
using NUnit.Framework;

namespace IdleGame.Tests
{
    /// <summary>원 스탯·SP·레벨 공식과 데이터 파일 (01_game_design §4·§5, D64).</summary>
    public class StatTests
    {
        BalanceConfig cfg;

        [SetUp]
        public void SetUp() => cfg = TestUtil.LoadBalance();

        [Test]
        public void DataFile_MatchesDocumentDefaults()
        {
            var atk = cfg.WonStat(StatId.Atk);
            Assert.AreEqual(10, atk.Base);
            Assert.AreEqual(2, atk.Step);
            Assert.AreEqual(10, atk.Cost0);
            Assert.AreEqual(1.05, atk.CostGrowth);
            Assert.AreEqual(10, atk.MilestoneEvery);
            Assert.AreEqual(1.3, atk.MilestoneMult);
            Assert.AreEqual(1000, cfg.WonStat(StatId.CritRate).MaxLevel);
            Assert.AreEqual(100, cfg.WonStat(StatId.AtkSpeed).MaxLevel);
            Assert.AreEqual(1.16, cfg.Monster.HpGrowth);
            Assert.AreEqual(1.13, cfg.Monster.AtkGrowth);
            Assert.AreEqual(300, cfg.Ruby.Start);
            Assert.AreEqual(30, cfg.Boss.TimeLimit);
        }

        [Test]
        public void DataFile_MissingStatIsReported()
        {
            string json = System.IO.File.ReadAllText(TestUtil.BalancePath).Replace("\"expGain\"", "\"unknownStat\"");
            var e = Assert.Throws<System.IO.InvalidDataException>(() => BalanceLoader.Parse(json));
            StringAssert.Contains("expGain", e.Message);
        }

        [TestCase(0, 10)]
        [TestCase(9, 28)]      // +18
        [TestCase(10, 36)]     // +26 (구간 배율 ×1.3)
        public void Attack_ValueWithMilestone(int level, double expected)
        {
            Assert.AreEqual(expected, WonStatMath.Value(cfg.WonStat(StatId.Atk), level), 1e-9);
        }

        [Test]
        public void Attack_DocumentExamples()
        {
            var atk = cfg.WonStat(StatId.Atk);
            Assert.AreEqual(371, Math.Floor(WonStatMath.Increase(atk, 50)));    // 50레벨 +371
            Assert.AreEqual(2757, Math.Floor(WonStatMath.Increase(atk, 100)));  // 100레벨 +2,757
        }

        [Test]
        public void Cost_GeometricSum()
        {
            var atk = cfg.WonStat(StatId.Atk);
            Assert.AreEqual(10, WonStatMath.Cost(atk, 0), 1e-9);
            Assert.AreEqual(10.5, WonStatMath.Cost(atk, 1), 1e-9);
            double sum = 0;
            for (int l = 0; l < 10; l++) sum += WonStatMath.Cost(atk, l);
            Assert.AreEqual(sum, WonStatMath.CostFor(atk, 0, 10), 1e-9);
        }

        [Test]
        public void MaxAffordable_ExactAndJustShort()
        {
            var atk = cfg.WonStat(StatId.Atk);
            double c10 = WonStatMath.CostFor(atk, 5, 10);
            Assert.AreEqual(10, WonStatMath.MaxAffordable(atk, 5, new Won(c10)));
            Assert.AreEqual(9, WonStatMath.MaxAffordable(atk, 5, new Won(c10 - 0.01)));
            Assert.AreEqual(0, WonStatMath.MaxAffordable(atk, 5, new Won(1)));
            // 아주 많은 원
            int big = WonStatMath.MaxAffordable(atk, 0, new Won(Won.Cap));
            Assert.Greater(big, 2000);
            Assert.IsTrue(new Won(Won.Cap).CanAfford(WonStatMath.CostFor(atk, 0, big)));
            Assert.IsFalse(new Won(Won.Cap).CanAfford(WonStatMath.CostFor(atk, 0, big + 1)));
        }

        [Test]
        public void MaxLevel_StopsBuying()
        {
            var cr = cfg.WonStat(StatId.CritRate);
            Assert.AreEqual(5, WonStatMath.Remaining(cr, 995));
            Assert.AreEqual(5, WonStatMath.MaxAffordable(cr, 995, new Won(Won.Cap)));
            Assert.AreEqual(1.0, WonStatMath.Value(cr, 1000), 1e-12);
            // 치명타 확률 0→1000 총비용은 상한 안 (01 §4.1: 약 2×10^25)
            Assert.Less(WonStatMath.CostFor(cr, 0, 1000), 1e26);
        }

        [Test]
        public void CritIsAlwaysPricierThanAttack()
        {
            var atk = cfg.WonStat(StatId.Atk);
            var cr = cfg.WonStat(StatId.CritRate);
            var cd = cfg.WonStat(StatId.CritDmg);
            for (int l = 0; l <= 3000; l += 7)
            {
                Assert.GreaterOrEqual(WonStatMath.Cost(cr, l), 10 * WonStatMath.Cost(atk, l) * (1 - 1e-12));
                Assert.GreaterOrEqual(WonStatMath.Cost(cd, l), 10 * WonStatMath.Cost(atk, l) * (1 - 1e-12));
            }
        }

        [Test]
        public void StatCalculator_AppliesSpPercent()
        {
            var p = new PlayerState();
            p.WonStatLevels[(int)StatId.Atk] = 10;      // 36
            p.SpLevels[(int)SpStatId.Atk] = 10;         // +10%
            p.SpLevels[(int)SpStatId.Hp] = 50;          // +50%
            p.SpLevels[(int)SpStatId.CritDmg] = 20;     // +20%p
            p.WonStatLevels[(int)StatId.CritRate] = 1000;
            var st = StatCalculator.Compute(cfg, p);
            Assert.AreEqual(36 * 1.1, st.Atk, 1e-9);
            Assert.AreEqual(150, st.Hp, 1e-9);
            Assert.AreEqual(1.7, st.CritDmg, 1e-9);
            Assert.AreEqual(1.0, st.CritRate, 1e-12);
            Assert.AreEqual(1.0, st.AtkSpeed, 1e-12);
            Assert.AreEqual(1.0, st.AttackInterval, 1e-12);
        }

        [Test]
        public void Leveling_GivesSpAndRubyEveryTenLevels()
        {
            var p = PlayerState.NewGame(cfg, DateTime.UtcNow);
            var events = new List<GameEvent>();
            Assert.AreEqual(20, Leveling.ExpNeed(cfg, 1), 1e-9);
            Assert.AreEqual(0, Leveling.AddExp(cfg, p, 19.5, DateTime.UtcNow, events));
            Assert.AreEqual(1, Leveling.AddExp(cfg, p, 0.5, DateTime.UtcNow, events));
            Assert.AreEqual(2, p.Level);
            Assert.AreEqual(1, p.SpUnspent);
            Assert.AreEqual(0, p.Exp, 1e-9);

            double toTen = 0;
            for (int l = 2; l < 10; l++) toTen += Leveling.ExpNeed(cfg, l);
            Leveling.AddExp(cfg, p, toTen + 1, DateTime.UtcNow, events);
            Assert.AreEqual(10, p.Level);
            Assert.AreEqual(9, p.SpUnspent);
            Assert.AreEqual(1, p.Exp, 1e-6);
            Assert.AreEqual(300 + 50, p.Wallet.Ruby);
            Assert.AreEqual(9, TestUtil.Count(events, GameEventType.LevelUp));
            Assert.AreEqual(1, TestUtil.Count(events, GameEventType.RubyGained));
        }

        [Test]
        public void Purchase_QuoteAndBuy()
        {
            var s = TestUtil.NewSession(cfg);
            Assert.IsFalse(s.Buy(StatId.Atk, BuyAmount.One));       // 원 0
            s.DevAddWon(10);
            Assert.IsTrue(s.Buy(StatId.Atk, BuyAmount.One));
            Assert.AreEqual(1, s.LevelOf(StatId.Atk));
            Assert.AreEqual(0, s.Player.Wallet.Won.Value, 1e-9);
            Assert.AreEqual(12, s.Stats.Atk, 1e-9);

            s.DevAddWon(1000);
            var q = s.Quote(StatId.Atk, BuyAmount.Max);
            Assert.IsTrue(q.Affordable);
            Assert.AreEqual(WonStatMath.MaxAffordable(cfg.WonStat(StatId.Atk), 1, new Won(1000)), q.Count);
            Assert.IsTrue(s.Buy(StatId.Atk, BuyAmount.Max));
            Assert.IsFalse(s.Player.Wallet.Won.CanAfford(WonStatMath.Cost(cfg.WonStat(StatId.Atk), s.LevelOf(StatId.Atk))));

            // 최대 레벨
            s.Player.WonStatLevels[(int)StatId.AtkSpeed] = 100;
            var maxed = s.Quote(StatId.AtkSpeed, BuyAmount.One);
            Assert.IsTrue(maxed.MaxedOut);
            s.DevAddWon(1e30);
            Assert.IsFalse(s.Buy(StatId.AtkSpeed, BuyAmount.One));

            // 10회는 남은 횟수까지만
            s.Player.WonStatLevels[(int)StatId.MoveSpeed] = 95;
            Assert.AreEqual(5, s.Quote(StatId.MoveSpeed, BuyAmount.Ten).Count);
        }

        [Test]
        public void SpendSp_UsesOnlyWhatYouHave()
        {
            var s = TestUtil.NewSession(cfg);
            s.Player.SpUnspent = 3;
            Assert.AreEqual(3, s.SpendSp(SpStatId.Atk, 10));
            Assert.AreEqual(0, s.Player.SpUnspent);
            Assert.AreEqual(0, s.SpendSp(SpStatId.Atk, 1));
            Assert.AreEqual(10 * 1.03, s.Stats.Atk, 1e-9);
        }
    }
}
