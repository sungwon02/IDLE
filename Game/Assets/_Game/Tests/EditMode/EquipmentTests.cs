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
