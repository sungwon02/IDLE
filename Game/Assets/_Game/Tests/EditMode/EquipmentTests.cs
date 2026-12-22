using System;
using System.Collections.Generic;
using IdleGame.Core;
using IdleGame.Domain;
using IdleGame.Infrastructure;
using NUnit.Framework;

namespace IdleGame.Tests
{
    /// <summary>정해 둔 순서대로 값을 돌려주고, 다 쓰면 마지막 값을 되풀이한다.</summary>
    sealed class SequenceRandom : IRandom
    {
        readonly Queue<double> values;
        double last;

        public SequenceRandom(params double[] seq)
        {
            values = new Queue<double>(seq);
            last = seq.Length > 0 ? seq[seq.Length - 1] : 0.99;
        }

        public double NextDouble()
        {
            if (values.Count > 0) last = values.Dequeue();
            return last;
        }
    }

    /// <summary>2단계 장비 (01_game_design §6·§8·§10, D77·D79): 종류·효과·강화·뽑기·천장·합성·도감·드롭·저장.</summary>
    public class EquipmentTests
    {
        static GameSession Session(BalanceConfig cfg, IRandom random, PlayerState p = null)
        {
            var time = new FixedTime();
            return new GameSession(cfg, p ?? PlayerState.NewGame(cfg, time.UtcNow), random, time);
        }

        static int W(int grade, int step) => EquipmentCatalog.Index(EquipSlot.Weapon, grade, step);

        // ------------------------------------------------------------ 종류

        [Test]
        public void Catalog_Has48Kinds_RankRunsFromCommon4ToTranscend1()
        {
            Assert.AreEqual(48, EquipmentCatalog.Count);
            Assert.AreEqual(0, EquipmentCatalog.RankOfIndex(W(0, 4)), "일반4 = 순위 0");
            Assert.AreEqual(3, EquipmentCatalog.RankOfIndex(W(0, 1)), "일반1 = 순위 3");
            Assert.AreEqual(4, EquipmentCatalog.RankOfIndex(W(1, 4)), "희귀4 = 순위 4");
            Assert.AreEqual(23, EquipmentCatalog.RankOfIndex(W(5, 1)), "초월1 = 순위 23");
            Assert.IsTrue(EquipmentCatalog.IsTop(W(5, 1)));
            Assert.AreEqual(EquipSlot.Armor, EquipmentCatalog.SlotOf(EquipmentCatalog.Index(EquipSlot.Armor, 0, 4)));
            for (int i = 0; i < EquipmentCatalog.Count; i++)
            {
                Assert.IsTrue(EquipmentCatalog.TryParse(EquipmentCatalog.Id(i), out int back), EquipmentCatalog.Id(i));
                Assert.AreEqual(i, back);
            }
            Assert.AreEqual("weapon.rare.3", EquipmentCatalog.Id(W(1, 3)));
            Assert.IsFalse(EquipmentCatalog.TryParse("weapon.rare.5", out _));
            Assert.IsFalse(EquipmentCatalog.TryParse("ring.rare.1", out _));
            Assert.IsFalse(EquipmentCatalog.TryParse(null, out _));
        }

        // ------------------------------------------------------------ 효과·강화 비용

        [Test]
        public void Effects_FollowTheDesignFormulas()
        {
            var d = TestUtil.LoadBalance().Equipment;
            Assert.AreEqual(0.10, EquipmentMath.EquipEffect(d, W(0, 4), 0), 1e-12, "일반4 장착 10%");
            Assert.AreEqual(0.10 * Math.Pow(1.2, 23), EquipmentMath.EquipEffect(d, W(5, 1), 0), 1e-9, "초월1 약 662%");
            Assert.AreEqual(0.025, EquipmentMath.OwnEffect(d, W(0, 4), 0), 1e-12, "보유 = 장착 × 0.25");
            Assert.AreEqual(0.10 * 1.2, EquipmentMath.EquipEffect(d, W(0, 4), 10), 1e-12, "강화 10레벨 = 기본 × 1.2");

            // 문서 예시 (01 §6.4): 기본 보유 효과 2%를 230레벨까지 → 2% × 5.6 × 1.5² = 25.2%
            var custom = new EquipmentDef { EquipBase = 0.08 };
            Assert.AreEqual(0.252, EquipmentMath.OwnEffect(custom, W(0, 4), 230), 1e-9);
            Assert.AreEqual(0.02 * 3 * 1.5, EquipmentMath.OwnEffect(custom, W(0, 4), 100), 1e-12, "100레벨에서 ×1.5");
        }

        [Test]
        public void EnhanceCost_GrowsByGrade_AndMaxAffordableMatchesTheSum()
        {
            var d = TestUtil.LoadBalance().Equipment;
            Assert.AreEqual(100, EquipmentMath.EnhanceCost(d, W(0, 4), 0), 1e-9);
            Assert.AreEqual(106, EquipmentMath.EnhanceCost(d, W(0, 1), 1), 1e-9, "단계와 상관없이 등급별 비용");
            Assert.AreEqual(400, EquipmentMath.EnhanceCost(d, W(1, 4), 0), 1e-9);
            Assert.AreEqual(206, EquipmentMath.EnhanceCostFor(d, W(0, 4), 0, 2), 1e-9);
            int k = EquipmentMath.MaxAffordable(d, W(0, 4), 0, new Won(206));
            Assert.AreEqual(2, k);
            Assert.AreEqual(0, EquipmentMath.MaxAffordable(d, W(0, 4), 0, new Won(99)));
        }

        // ------------------------------------------------------------ 뽑기·천장·도감

        [Test]
        public void Gacha_SpendsRuby_AddsItems_RegistersAndRewardsFirstCopyOnly()
        {
            var cfg = TestUtil.LoadBalance();
            // 등급 0.0 → 일반, 단계 0.0 → 4단계, 슬롯 0.0 → 무기 (두 번 같은 장비)
            var s = Session(cfg, new SequenceRandom(0.0, 0.0, 0.0, 0.0, 0.0, 0.0));
            long before = s.Player.Wallet.Ruby;
            Assert.AreEqual(30, s.GachaCost(1));
            Assert.AreEqual(300, s.GachaCost(10));
            Assert.AreEqual(330, s.GachaCost(11));

            var got = new List<int>();
            Assert.IsTrue(s.Gacha(2, got));
            CollectionAssert.AreEqual(new[] { W(0, 4), W(0, 4) }, got);
            var inv = s.Equipment;
            Assert.AreEqual(2, inv.Count[W(0, 4)]);
            Assert.IsTrue(inv.Registered[W(0, 4)]);
            // 비용 60, 도감 첫 등록 일반 5 (두 번째는 보상 없음)
            Assert.AreEqual(before - 60 + 5, s.Player.Wallet.Ruby);
            Assert.AreEqual(W(0, 4), inv.Equipped(EquipSlot.Weapon), "빈 슬롯에는 바로 장착");

            var ev = TestUtil.Drain(s);
            Assert.AreEqual(2, TestUtil.Count(ev, GameEventType.EquipmentGained));
            Assert.AreEqual(1, TestUtil.Count(ev, GameEventType.RubyGained));
            Assert.AreEqual(1, TestUtil.Count(ev, GameEventType.GachaPulled));
        }

        [Test]
        public void Gacha_WithoutEnoughRuby_DoesNothing()
        {
            var cfg = TestUtil.LoadBalance(c => c.Ruby.Start = 20);
            var s = Session(cfg, new SequenceRandom(0.0));
            Assert.IsFalse(s.CanGacha(1));
            Assert.IsFalse(s.Gacha(1));
            Assert.AreEqual(20, s.Player.Wallet.Ruby);
            var ev = TestUtil.Drain(s);   // 전투 시작(이동) 이벤트는 있을 수 있다
            Assert.AreEqual(0, TestUtil.Count(ev, GameEventType.GachaPulled));
            Assert.AreEqual(0, TestUtil.Count(ev, GameEventType.EquipmentGained));
        }

        [Test]
        public void Gacha_PityGuaranteesLegendaryOrBetter_AndResets()
        {
            var cfg = TestUtil.LoadBalance();
            // 천장 뽑기: 천장 안 등급 고르기 0.0 → 레전더리, 단계 0.0 → 4단계, 슬롯 0.99 → 방어구
            var s = Session(cfg, new SequenceRandom(0.0, 0.0, 0.99));
            s.Equipment.GachaPity = cfg.Equipment.Gacha.PityCount - 1;
            Assert.AreEqual(1, s.PityRemaining, "다음 한 번이 천장");
            var got = new List<int>();
            Assert.IsTrue(s.Gacha(1, got));
            Assert.AreEqual(EquipmentCatalog.Index(EquipSlot.Armor, EquipmentCatalog.Legendary, 4), got[0]);
            Assert.AreEqual(0, s.Equipment.GachaPity, "천장 뒤 처음부터");
            Assert.AreEqual(cfg.Equipment.Gacha.PityCount, s.PityRemaining);
            var pulled = TestUtil.Drain(s).Find(e => e.Type == GameEventType.GachaPulled);
            Assert.IsTrue(pulled.Flag, "천장이 터졌다고 알림");
        }

        [Test]
        public void Gacha_NaturalLegendaryResetsPity_CommonCountsUp()
        {
            var cfg = TestUtil.LoadBalance();
            // 첫 뽑기 등급 0.0 → 일반 (센다), 둘째 등급 0.995 → 레전더리 구간 (0.99~0.999) → 처음부터
            var s = Session(cfg, new SequenceRandom(0.0, 0.0, 0.0, 0.995, 0.0, 0.0));
            s.Gacha(1);
            Assert.AreEqual(1, s.Equipment.GachaPity);
            var got = new List<int>();
            s.Gacha(1, got);
            Assert.AreEqual(EquipmentCatalog.Legendary, EquipmentCatalog.GradeOf(got[0]));
            Assert.AreEqual(0, s.Equipment.GachaPity);
        }

        [Test]
        public void Gacha_ProbabilityTableSumsToOne()
        {
            var d = TestUtil.LoadBalance().Equipment;
            double sum = 0;
            for (int i = 0; i < EquipmentCatalog.Count; i++) sum += EquipmentMath.GachaChance(d, i);
            Assert.AreEqual(1, sum, 1e-9);
            Assert.AreEqual(0.50 * 0.50 / 2, EquipmentMath.GachaChance(d, W(0, 4)), 1e-12, "일반4 무기 12.5%");
        }

        [Test]
        public void PityGradeChance_SplitsByRateRatioAndSumsToOne()
        {
            var g = TestUtil.LoadBalance().Equipment.Gacha;
            double sum = 0;
            for (int grade = 0; grade < EquipmentCatalog.GradeCount; grade++) sum += EquipmentMath.PityGradeChance(g, grade);
            Assert.AreEqual(1, sum, 1e-9);
            Assert.AreEqual(0, EquipmentMath.PityGradeChance(g, EquipmentCatalog.Legendary - 1), "천장 등급 아래는 0");
            Assert.AreEqual(0.009 / 0.010, EquipmentMath.PityGradeChance(g, EquipmentCatalog.Legendary), 1e-12, "레전더리 90%");
        }

        /// <summary>02 §3.5: 100만 회 뽑아 실제 결과가 확률표(EquipmentMath.GachaChance, 확률표 창과 같은 값)와 허용 범위 안에서 맞는지 (천장은 끔).</summary>
        [Test]
        public void Gacha_MillionPulls_MatchTheRatesTable()
        {
            var cfg = TestUtil.LoadBalance(c => c.Equipment.Gacha.PityCount = 0);
            var s = Session(cfg, new SystemRandom(20261222));
            const int calls = 100000;   // 10회 뽑기 × 10만 번 = 100만 회
            s.Player.Wallet.AddRubyFree(cfg.Equipment.Gacha.Cost10 * calls, "Test", new FixedTime().UtcNow);
            var counts = new long[EquipmentCatalog.Count];
            var got = new List<int>(10);
            var drain = new List<GameEvent>();
            for (int i = 0; i < calls; i++)
            {
                got.Clear();
                if (!s.Gacha(10, got)) Assert.Fail("루비 부족: " + i);
                foreach (int index in got) counts[index]++;
                if ((i & 1023) == 0)
                {
                    drain.Clear();
                    s.DrainEvents(drain);
                }
            }
            const double n = calls * 10.0;
            for (int i = 0; i < EquipmentCatalog.Count; i++)
            {
                double p = EquipmentMath.GachaChance(cfg.Equipment, i);
                double tolerance = 5 * Math.Sqrt(p * (1 - p) / n) + 1e-7;   // 5 표준편차
                Assert.AreEqual(p, counts[i] / n, tolerance, EquipmentCatalog.Id(i));
            }
        }

        /// <summary>D79: 10회 뽑기 안에서도 한 번씩 세고, 천장은 그 10회 중간에서도 터진다.</summary>
        [Test]
        public void Pity_FiresInsideATenPull_AndCountsEveryPull()
        {
            var cfg = TestUtil.LoadBalance();
            var g = cfg.Equipment.Gacha;
            var s = Session(cfg, new SequenceRandom(0.0));   // 천장이 아니면 늘 일반
            s.Player.Wallet.AddRubyFree(1000, "Test", new FixedTime().UtcNow);
            s.Equipment.GachaPity = g.PityCount - 5;          // 이번 10회의 5번째가 천장째 뽑기
            var got = new List<int>();
            Assert.IsTrue(s.Gacha(10, got));
            for (int i = 0; i < 10; i++)
            {
                Assert.AreEqual(i == 4, EquipmentCatalog.GradeOf(got[i]) >= g.PityMinGrade, $"{i + 1}번째 결과");
            }
            Assert.AreEqual(5, s.Equipment.GachaPity, "천장 뒤 남은 5번을 다시 센다");
            var events = new List<GameEvent>();
            s.DrainEvents(events);
            Assert.IsTrue(events.Find(e => e.Type == GameEventType.GachaPulled).Flag, "천장이 터졌다는 표시");
        }

        /// <summary>천장 뽑기의 등급 비율(GameSession.PickAtLeast)이 확률표 창에 보여 주는 값(EquipmentMath.PityGradeChance)과 같은지.</summary>
        [Test]
        public void PityPulls_SplitGradesLikeTheRatesWindow()
        {
            var cfg = TestUtil.LoadBalance();
            var g = cfg.Equipment.Gacha;
            var s = Session(cfg, new SystemRandom(20261223));
            const int n = 200000;
            s.Player.Wallet.AddRubyFree(g.Cost1 * n, "Test", new FixedTime().UtcNow);
            var counts = new long[EquipmentCatalog.GradeCount];
            var got = new List<int>(1);
            var drain = new List<GameEvent>();
            for (int i = 0; i < n; i++)
            {
                s.Equipment.GachaPity = g.PityCount - 1;   // 이번 뽑기가 천장째
                got.Clear();
                if (!s.Gacha(1, got)) Assert.Fail("루비 부족: " + i);
                counts[EquipmentCatalog.GradeOf(got[0])]++;
                if ((i & 4095) == 0)
                {
                    drain.Clear();
                    s.DrainEvents(drain);
                }
            }
            for (int grade = 0; grade < EquipmentCatalog.GradeCount; grade++)
            {
                double p = EquipmentMath.PityGradeChance(g, grade);
                double tolerance = 5 * Math.Sqrt(p * (1 - p) / n) + 1e-9;
                Assert.AreEqual(p, counts[grade] / (double)n, tolerance, EquipmentCatalog.GradeNames[grade]);
            }
        }

        /// <summary>드롭은 전투 한 걸음 중에 생기지만, 그 Tick이 끝날 때 스탯에 반영된다.</summary>
        [Test]
        public void ArmorDrop_RaisesHpByTheEndOfTheTick()
        {
            var cfg = TestUtil.LoadBalance(c =>
            {
                c.Equipment.Drop.MonsterChance = 1;
                c.Equipment.Drop.GradeRates = new[] { 1.0, 0, 0, 0, 0, 0 };
            });
            var s = Session(cfg, new SequenceRandom(0.99));   // 드롭 슬롯 0.99 → 방어구
            double hp = s.Stats.Hp;
            var events = new List<GameEvent>();
            for (int i = 0; i < 2000 && !events.Exists(e => e.Type == GameEventType.EquipmentGained); i++)
            {
                s.Tick(0.05);
                s.DrainEvents(events);
            }
            var drop = events.Find(e => e.Type == GameEventType.EquipmentGained);
            Assert.AreEqual(GameEventType.EquipmentGained, drop.Type, "드롭이 일어나지 않음");
            Assert.AreEqual(EquipSlot.Armor, EquipmentCatalog.SlotOf(drop.Int));
            Assert.Greater(s.Stats.Hp, hp, "드롭으로 생긴 방어구가 같은 Tick 끝에 체력에 반영됨");
        }

        [Test]
        public void SynthesisIntoANewKind_RegistersItAndPaysCollectionRubies()
        {
            var cfg = TestUtil.LoadBalance();
            var s = Session(cfg, new SequenceRandom(0.99));
            s.Equipment.Add(W(0, 4), 5);
            Assert.IsTrue(s.Equip(W(0, 4)));
            long ruby = s.Player.Wallet.Ruby;
            Assert.AreEqual(1, s.Synthesize(W(0, 4)));
            Assert.IsTrue(s.Equipment.Registered[W(0, 3)]);
            Assert.AreEqual(ruby + cfg.Equipment.CollectionRuby[0], s.Player.Wallet.Ruby, "합성으로 처음 얻어도 도감 루비");
        }

        /// <summary>
        /// 검토(2026-12-22): 전투 중 약한 방어구 ↔ 강한 방어구를 바꿔 가며 체력을 채우던 버그. 0 아래로 내려간 만큼은 빚으로 남아
        /// 다시 바꿔도 같은 체력으로 돌아온다 (D41 회복 없음).
        /// </summary>
        [Test]
        public void ArmorSwapMidFight_NeverHeals()
        {
            var cfg = TestUtil.LoadBalance();
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.AutoBoss = false;   // 보스 도전으로 체력이 다시 차지 않게
            var s = Session(cfg, new SequenceRandom(0.99), p);
            int strong = EquipmentCatalog.Index(EquipSlot.Armor, 4, 1);   // 레전더리 1
            int weak = EquipmentCatalog.Index(EquipSlot.Armor, 0, 4);     // 일반 4
            s.Equipment.Add(strong);
            s.Equipment.Add(weak);
            Assert.IsTrue(s.Equip(weak));
            double weakMax = s.Battle.HeroMaxHp;
            Assert.IsTrue(s.Equip(strong));
            double gap = s.Battle.HeroMaxHp - weakMax;
            // 약한 갑옷으로 바꾸면 0 아래로 내려갈 만큼 맞을 때까지 싸운다
            for (int i = 0; i < 100000 && s.Battle.HeroHp > gap - 20; i++) s.Tick(0.05);
            double hp = s.Battle.HeroHp;
            Assert.AreNotEqual(BattlePhase.Dead, s.Battle.Phase);
            Assert.That(hp, Is.GreaterThan(0).And.LessThan(gap - 10));

            Assert.IsTrue(s.Equip(weak));
            Assert.AreEqual(0, s.Battle.HeroHp, 1e-9, "약한 갑옷: 0 아래로 내려간 만큼은 빚으로 남는다");
            Assert.IsTrue(s.Equip(strong));
            Assert.AreEqual(hp, s.Battle.HeroHp, 1e-6, "다시 바꿔도 회복되지 않는다 (D41)");
        }

        /// <summary>
        /// 검토(2026-12-22): 보스에 실패한 뒤에는 실패했을 때의 스탯보다 하나라도 올라야 자동으로 다시 도전한다 (01 §11.1).
        /// 약한 무기로 바꿨다가 원래 무기로 돌아온 것은 같은 전투력이라 다시 도전하지 않고, 그 무기를 강화하면 다시 도전한다.
        /// </summary>
        [Test]
        public void BossAutoRetry_NeedsStatsAboveTheFailedAttempt()
        {
            var cfg = TestUtil.LoadBalance(c => c.Boss.TimeLimit = 5);
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.WonStatLevels[(int)StatId.Atk] = 13;   // 일반 몬스터는 한 방, 보스는 5초 안에 못 잡음 (BattleTests와 같은 설정)
            p.WonStatLevels[(int)StatId.Hp] = 60;
            var s = TestUtil.NewSession(cfg, p);
            int strong = W(0, 1), weak = W(0, 4);
            s.Equipment.Add(strong);
            s.Equipment.Add(weak);
            Assert.IsTrue(s.Equip(strong));

            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.InBossFight, 120));
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Player.Farming, 10), "보스 실패");
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Phase == BattlePhase.Travel, 3));

            Assert.IsTrue(s.Equip(weak));
            Assert.IsTrue(s.Equip(strong));   // 약한 무기로 갔다가 원래 무기로: 실패했을 때와 같은 전투력
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.Kills >= 12, 120));
            Assert.IsFalse(s.Battle.BossEngaged, "같은 전투력으로는 다시 도전하지 않음");

            s.DevAddWon(1e6);
            Assert.IsTrue(s.Enhance(strong, BuyAmount.One));   // 실패했을 때보다 공격력이 오름
            Assert.IsTrue(TestUtil.RunUntil(s, () => s.Battle.BossEngaged, 10), "강화하면 다음 이동부터 다시 도전");
        }

        // ------------------------------------------------------------ 강화·장착·스탯

        [Test]
        public void EnhanceAndEquip_ChangeStatsByTheMultiplicativeRule()
        {
            var cfg = TestUtil.LoadBalance();
            var s = Session(cfg, new SequenceRandom(0.99));
            double baseAtk = s.Stats.Atk;
            var inv = s.Equipment;
            inv.Add(W(0, 4));
            inv.Equip(W(0, 4));
            s.Player.Wallet.AddWon(1000);
            Assert.IsTrue(s.Enhance(W(0, 4), BuyAmount.One));
            Assert.AreEqual(1, inv.Level[W(0, 4)]);
            // (기본) × (1 + 장착 10.2%) × (1 + 보유 2.55%)
            double expected = baseAtk * (1 + 0.10 * 1.02) * (1 + 0.025 * 1.02);
            Assert.AreEqual(expected, s.Stats.Atk, 1e-9);
            Assert.AreEqual(1, TestUtil.Count(TestUtil.Drain(s), GameEventType.EquipmentEnhanced));
        }

        [Test]
        public void Enhance_NeedsRegisteredKind_AndStopsAtMaxLevel()
        {
            var cfg = TestUtil.LoadBalance();
            var s = Session(cfg, new SequenceRandom(0.99));
            s.Player.Wallet.AddWon(1e12);
            Assert.IsFalse(s.Enhance(W(0, 4), BuyAmount.One), "도감에 없는 장비");
            s.Equipment.Add(W(0, 4));
            s.Equipment.Level[W(0, 4)] = cfg.Equipment.MaxLevel;
            Assert.IsTrue(s.EnhanceQuote(W(0, 4), BuyAmount.One).MaxedOut);
            Assert.IsFalse(s.Enhance(W(0, 4), BuyAmount.One));
        }

        [Test]
        public void OwnEffectStaysAfterTheLastCopyIsUsed()
        {
            var cfg = TestUtil.LoadBalance();
            var s = Session(cfg, new SequenceRandom(0.99));
            double baseAtk = s.Stats.Atk;
            s.Equipment.Add(W(0, 4), 4);
            s.Equipment.Add(W(0, 3), 1);
            s.Equip(W(0, 3));   // 장착은 일반3, 일반4는 모두 재료로
            Assert.AreEqual(1, s.Synthesize(W(0, 4)));
            Assert.AreEqual(0, s.Equipment.Count[W(0, 4)]);
            Assert.IsTrue(s.Equipment.Registered[W(0, 4)], "도감 등록은 남는다");
            double own = 0.025 + 0.10 * 1.2 * 0.25;   // 일반4 + 일반3 보유
            double equip = 0.10 * 1.2;
            Assert.AreEqual(baseAtk * (1 + equip) * (1 + own), s.Stats.Atk, 1e-9);
        }

        // ------------------------------------------------------------ 합성

        [Test]
        public void Synthesize_FourMakeOneAbove_EquippedKeepsOne_TopCannot()
        {
            var cfg = TestUtil.LoadBalance();
            var s = Session(cfg, new SequenceRandom(0.99));
            var inv = s.Equipment;
            inv.Add(W(0, 4), 4);
            inv.Equip(W(0, 4));
            Assert.AreEqual(0, s.Synthesize(W(0, 4)), "장착 중이면 1개를 남기므로 3개뿐");
            inv.Add(W(0, 4), 1);
            Assert.AreEqual(1, s.Synthesize(W(0, 4)));
            Assert.AreEqual(1, inv.Count[W(0, 4)], "장착한 1개는 남음");
            Assert.AreEqual(1, inv.Count[W(0, 3)]);
            Assert.IsTrue(inv.Registered[W(0, 3)]);

            inv.Add(W(5, 1), 8);
            Assert.AreEqual(0, s.Synthesize(W(5, 1)), "초월1은 합성할 수 없다");
        }

        [Test]
        public void SynthesizeAll_CascadesUpward()
        {
            var cfg = TestUtil.LoadBalance();
            var s = Session(cfg, new SequenceRandom(0.99));
            var inv = s.Equipment;
            inv.Add(W(1, 4));
            inv.Equip(W(1, 4));   // 이미 무기를 끼고 있음 (빈 슬롯이면 합성 결과가 바로 장착되어 1개를 남김)
            inv.Add(W(0, 4), 16);
            int made = s.SynthesizeAll();
            Assert.AreEqual(4 + 1, made, "일반4 16개 → 일반3 4개 → 일반2 1개");
            Assert.AreEqual(0, inv.Count[W(0, 4)]);
            Assert.AreEqual(0, inv.Count[W(0, 3)]);
            Assert.AreEqual(1, inv.Count[W(0, 2)]);
        }

        // ------------------------------------------------------------ 드롭

        [Test]
        public void Drop_OnKill_UsesDropTable()
        {
            // 드롭 확률 100%: 무작위 0.99 → 등급 희귀(0.75~1.0), 단계 1단계(0.95~1.0), 슬롯 방어구
            var cfg = TestUtil.LoadBalance(c => c.Equipment.Drop.MonsterChance = 1);
            var p = PlayerState.NewGame(cfg, new FixedTime().UtcNow);
            p.WonStatLevels[(int)StatId.Atk] = 200;
            var s = Session(cfg, new FixedRandom(0.99), p);
            var events = new List<GameEvent>();
            Assert.IsTrue(TestUtil.RunUntil(s, () => events.Exists(e => e.Type == GameEventType.EquipmentGained), 20, events));
            var gained = events.Find(e => e.Type == GameEventType.EquipmentGained);
            Assert.AreEqual(EquipmentCatalog.Index(EquipSlot.Armor, 1, 1), gained.Int);
            Assert.AreEqual((double)EquipmentSource.Drop, gained.Amount2);
            Assert.AreEqual(1, s.Equipment.Count[gained.Int]);
        }

        // ------------------------------------------------------------ 저장

        [Test]
        public void Save_RoundTripsEquipment()
        {
            var cfg = TestUtil.LoadBalance();
            var t = new FixedTime().UtcNow;
            var p = PlayerState.NewGame(cfg, t);
            p.Equipment.Add(W(2, 3), 3);
            p.Equipment.Level[W(2, 3)] = 120;
            p.Equipment.Equip(W(2, 3));
            p.Equipment.Add(EquipmentCatalog.Index(EquipSlot.Armor, 0, 4), 1);
            p.Equipment.Count[EquipmentCatalog.Index(EquipSlot.Armor, 0, 4)] = 0;   // 합성으로 다 쓴 장비 (등록만 남음)
            p.Equipment.GachaPity = 42;

            string text = LocalJsonSaveRepository.Serialize(SaveMapper.ToSave(p, t));
            Assert.IsTrue(LocalJsonSaveRepository.TryParse(text, out var data, out var error), error);
            var back = SaveMapper.FromSave(data, cfg);
            Assert.AreEqual(3, back.Equipment.Count[W(2, 3)]);
            Assert.AreEqual(120, back.Equipment.Level[W(2, 3)]);
            Assert.AreEqual(W(2, 3), back.Equipment.Equipped(EquipSlot.Weapon));
            Assert.AreEqual(-1, back.Equipment.Equipped(EquipSlot.Armor));
            Assert.IsTrue(back.Equipment.Registered[EquipmentCatalog.Index(EquipSlot.Armor, 0, 4)]);
            Assert.AreEqual(42, back.Equipment.GachaPity);
        }

        [Test]
        public void Save_Version1LoadsWithEmptyEquipment()
        {
            var cfg = TestUtil.LoadBalance();
            var t = new FixedTime().UtcNow;
            var d = SaveMapper.ToSave(PlayerState.NewGame(cfg, t), t);
            d.SaveVersion = 1;
            d.Equipment = null;   // 1단계 저장에는 장비 칸이 없다
            string text = LocalJsonSaveRepository.Serialize(d);
            Assert.IsTrue(LocalJsonSaveRepository.TryParse(text, out var data, out var error), error);
            Assert.AreEqual(SaveData.CurrentVersion, data.SaveVersion);
            var p = SaveMapper.FromSave(data, cfg);
            for (int i = 0; i < EquipmentCatalog.Count; i++)
            {
                Assert.AreEqual(0, p.Equipment.Count[i]);
                Assert.IsFalse(p.Equipment.Registered[i]);
            }
            Assert.AreEqual(-1, p.Equipment.Equipped(EquipSlot.Weapon));
        }

        [Test]
        public void Save_BadValuesAreClamped()
        {
            var cfg = TestUtil.LoadBalance();
            var d = new SaveData();
            d.Equipment.Items["weapon.common.4"] = new ItemSave { Count = -3, Level = 99999, Registered = false };
            d.Equipment.Items["unknown.item.1"] = new ItemSave { Count = 5 };
            d.Equipment.Weapon = "weapon.common.4";   // 수량 0이라 장착할 수 없음
            d.Equipment.GachaPity = 5000;
            var p = SaveMapper.FromSave(d, cfg);
            Assert.AreEqual(0, p.Equipment.Count[W(0, 4)]);
            Assert.AreEqual(cfg.Equipment.MaxLevel, p.Equipment.Level[W(0, 4)]);
            Assert.AreEqual(-1, p.Equipment.Equipped(EquipSlot.Weapon));
            Assert.AreEqual(cfg.Equipment.Gacha.PityCount - 1, p.Equipment.GachaPity);
        }

        [Test]
        public void Wallet_SpendsFreeRubyFirst()
        {
            var w = new Wallet();
            var t = new FixedTime().UtcNow;
            w.Restore(Won.Zero, 50, 100, null);
            Assert.IsTrue(w.TrySpendRuby(80, "Gacha:1", t));
            Assert.AreEqual(0, w.RubyFree);
            Assert.AreEqual(70, w.RubyPaid);
            Assert.IsFalse(w.TrySpendRuby(71, "Gacha:1", t));
            Assert.AreEqual(70, w.Ruby);
        }
    }
}
