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
        /// <summary>
        /// 스탯이 하나라도 오를 때마다 1씩 오른다. 보스에 실패한 뒤 자동 재도전은 이 값이 바뀌었을 때만 한다 (01 §11.1):
        /// 중복 장비·약한 장비로 바꾸기처럼 스탯이 오르지 않은 일로는 같은(또는 낮은) 전투력으로 다시 도전하지 않게.
        /// </summary>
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

        /// <summary>전투 중(드롭)에 스탯이 바뀌었다: 전투 한 걸음을 마친 뒤 Tick 끝에서 다시 계산한다.</summary>
        bool statsDirty;

        public void Tick(double dt)
        {
            Battle.Tick(dt);
            if (statsDirty)
            {
                statsDirty = false;
                RefreshStats();
            }
        }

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

        // ------------------------------------------------------------ 장비 (2단계, 01 §6·§10, D77·D79)

        public Inventory Equipment => Player.Equipment;

        /// <summary>뽑기 비용: 10회 묶음은 10회 가격, 나머지는 1회 가격.</summary>
        public long GachaCost(int pulls)
        {
            var g = Config.Equipment.Gacha;
            return pulls <= 0 ? 0 : pulls / 10 * g.Cost10 + pulls % 10 * g.Cost1;
        }

        public bool CanGacha(int pulls) => pulls > 0 && Player.Wallet.Ruby >= GachaCost(pulls);

        /// <summary>
        /// 장비를 pulls번 뽑는다 (루비). 루비가 모자라면 아무것도 하지 않고 false.
        /// 등급 → 단계 → 슬롯(무기·방어구 반반) 순으로 고른다. 천장(D79): 마지막으로 천장 등급 이상이 나온 뒤 PityCount번째 뽑기는
        /// 그 등급 이상을 원래 확률 비율대로 고른다. 10회 뽑기 안에서도 한 번씩 센다. 결과는 results(있으면)와 EquipmentGained 이벤트로.
        /// </summary>
        public bool Gacha(int pulls, List<int> results = null)
        {
            if (pulls <= 0) return false;
            long cost = GachaCost(pulls);
            if (!Player.Wallet.TrySpendRuby(cost, "Gacha:" + pulls, Time.UtcNow)) return false;
            var g = Config.Equipment.Gacha;
            var inv = Player.Equipment;
            bool pityHit = false;
            for (int k = 0; k < pulls; k++)
            {
                inv.GachaPity++;
                int grade;
                if (g.PityCount > 0 && inv.GachaPity >= g.PityCount)
                {
                    grade = PickAtLeast(g.GradeRates, g.PityMinGrade);
                    pityHit = true;
                }
                else
                {
                    grade = EquipmentMath.Pick(g.GradeRates, Random.NextDouble());
                }
                if (grade >= g.PityMinGrade) inv.GachaPity = 0;
                int index = RollItem(grade);
                Gain(index, 1, EquipmentSource.Gacha);
                results?.Add(index);
            }
            Emit(GameEvent.GachaPulled(pulls, cost, pityHit));
            RefreshStats();
            SaveRequested = true;
            return true;
        }

        /// <summary>천장까지 남은 횟수 (이번 포함, 천장이 없으면 0).</summary>
        public int PityRemaining
        {
            get
            {
                int count = Config.Equipment.Gacha.PityCount;
                return count <= 0 ? 0 : Math.Max(1, count - Player.Equipment.GachaPity);
            }
        }

        public PurchaseQuote EnhanceQuote(int index, BuyAmount amount)
        {
            var d = Config.Equipment;
            var inv = Player.Equipment;
            if (!EquipmentCatalog.IsValid(index) || !inv.Registered[index]) return new PurchaseQuote(0, 0, false, false);
            int level = inv.Level[index];
            int remain = EquipmentMath.Remaining(d, level);
            if (remain == 0) return new PurchaseQuote(0, 0, false, true);
            var won = Player.Wallet.Won;
            int count;
            switch (amount)
            {
                case BuyAmount.Ten:
                    count = Math.Min(10, remain);
                    break;
                case BuyAmount.Max:
                    count = Math.Max(1, EquipmentMath.MaxAffordable(d, index, level, won));
                    break;
                default:
                    count = 1;
                    break;
            }
            double cost = EquipmentMath.EnhanceCostFor(d, index, level, count);
            return new PurchaseQuote(count, cost, won.CanAfford(cost), false);
        }

        /// <summary>
        /// 장비를 강화한다 (원). 📝 도감에 등록된 종류면 수량이 0이어도 강화할 수 있다 — 보유 효과는 수량이 0이어도 남기 때문.
        /// </summary>
        public bool Enhance(int index, BuyAmount amount)
        {
            var q = EnhanceQuote(index, amount);
            if (q.Count <= 0 || q.MaxedOut || !q.Affordable) return false;
            if (!Player.Wallet.TrySpendWon(q.Cost, "Enhance:" + EquipmentCatalog.Id(index), Time.UtcNow)) return false;
            Player.Equipment.Level[index] += q.Count;
            RefreshStats();
            Emit(GameEvent.EquipmentEnhanced(index, q.Count));
            SaveRequested = true;
            return true;
        }

        /// <summary>장착한다 (가진 장비만).</summary>
        public bool Equip(int index)
        {
            if (!EquipmentCatalog.IsValid(index) || Player.Equipment.Equipped(EquipmentCatalog.SlotOf(index)) == index) return false;
            if (!Player.Equipment.Equip(index)) return false;
            RefreshStats();
            Emit(GameEvent.EquipmentEquipped(index));
            SaveRequested = true;
            return true;
        }

        /// <summary>같은 장비 4개 → 바로 위 단계 1개를 만들 수 있는 만큼 (장착 중인 장비는 1개를 남김). 만든 개수.</summary>
        public int Synthesize(int index)
        {
            int made = SynthesizeOne(index);
            if (made > 0)
            {
                RefreshStats();
                SaveRequested = true;
            }
            return made;
        }

        /// <summary>일괄 합성: 슬롯마다 낮은 순위부터 올라가며 합성한다 (합성으로 생긴 장비도 이어서). 만든 개수 합.</summary>
        public int SynthesizeAll()
        {
            int total = 0;
            for (int slot = 0; slot < EquipmentCatalog.SlotCount; slot++)
            {
                for (int rank = 0; rank < EquipmentCatalog.MaxRank; rank++)
                {
                    total += SynthesizeOne(EquipmentCatalog.Index((EquipSlot)slot, rank));
                }
            }
            if (total > 0)
            {
                RefreshStats();
                SaveRequested = true;
            }
            return total;
        }

        int SynthesizeOne(int index)
        {
            if (!EquipmentCatalog.IsValid(index) || EquipmentCatalog.IsTop(index)) return 0;
            var inv = Player.Equipment;
            int need = Config.Equipment.SynthesizeCount;
            int made = inv.Spare(index) / need;
            if (made <= 0) return 0;
            inv.Count[index] -= made * need;
            Emit(GameEvent.EquipmentSynthesized(index, made));
            Gain(index + 1, made, EquipmentSource.Synthesis);   // 같은 슬롯에서 순위 하나 위
            return made;
        }

        /// <summary>장비를 넣는다: 처음 얻은 종류면 도감에 등록하고 등급별 루비, 그 슬롯에 장착한 장비가 없으면 바로 장착.</summary>
        void Gain(int index, int count, EquipmentSource source)
        {
            var inv = Player.Equipment;
            bool isNew = inv.Add(index, count);
            Emit(GameEvent.EquipmentGained(index, count, isNew, source));
            if (inv.Equipped(EquipmentCatalog.SlotOf(index)) < 0) inv.Equip(index);
            if (!isNew) return;
            long ruby = Config.Equipment.CollectionRuby[EquipmentCatalog.GradeOf(index)];
            if (ruby <= 0) return;
            Player.Wallet.AddRubyFree(ruby, "Collection:" + EquipmentCatalog.Id(index), Time.UtcNow);
            Emit(GameEvent.RubyGained(ruby));
        }

        /// <summary>등급이 정해진 뒤 단계(확률표)와 슬롯(반반)을 골라 장비 번호로.</summary>
        int RollItem(int grade)
        {
            int step = EquipmentMath.StepFromPick(EquipmentMath.Pick(Config.Equipment.Gacha.StepRates, Random.NextDouble()));
            var slot = Random.NextDouble() < 0.5 ? EquipSlot.Weapon : EquipSlot.Armor;
            return EquipmentCatalog.Index(slot, grade, step);
        }

        /// <summary>minGrade 이상 등급만 원래 확률 비율대로 고른다 (천장).</summary>
        int PickAtLeast(double[] rates, int minGrade)
        {
            double total = 0;
            for (int i = minGrade; i < rates.Length; i++) total += rates[i];
            double r = Random.NextDouble() * total;
            double acc = 0;
            for (int i = minGrade; i < rates.Length; i++)
            {
                acc += rates[i];
                if (r < acc) return i;
            }
            return rates.Length - 1;
        }

        /// <summary>처치 드롭 (01 §6.2, D50 임시 확률). 전투 한 걸음 중에 불리므로 스탯은 Tick 끝에서 다시 계산한다.</summary>
        void TryDrop(bool boss)
        {
            var d = Config.Equipment.Drop;
            double chance = boss ? d.BossChance : d.MonsterChance;
            if (!(chance > 0) || Random.NextDouble() >= chance) return;
            int grade = EquipmentMath.Pick(d.GradeRates, Random.NextDouble());
            Gain(RollItem(grade), 1, EquipmentSource.Drop);
            statsDirty = true;
            SaveRequested = true;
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
            TryDrop(e.IsBoss);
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
            if (StatCalculator.AnyIncrease(before, Stats)) StatsVersion++;
            Battle.OnStatsChanged(before, Stats);
        }
    }
}
