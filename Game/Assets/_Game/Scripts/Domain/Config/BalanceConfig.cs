using System;
using System.Collections.Generic;

namespace IdleGame.Domain
{
    /// <summary>
    /// 밸런스 수치. 값은 데이터 파일(Resources/Balance/balance.json)에서 읽는다.
    /// 📝 기본값은 문서 수치(01_game_design, 04_balance_sim)이며 실기기 플레이 뒤 확정한다 (D73).
    /// </summary>
    public sealed class BalanceConfig
    {
        public List<WonStatDef> WonStats = new List<WonStatDef>();
        public List<SpStatDef> SpStats = new List<SpStatDef>();
        public LevelDef Level = new LevelDef();
        public MonsterDef Monster = new MonsterDef();
        public BossDef Boss = new BossDef();
        public StageDef Stage = new StageDef();
        public RubyDef Ruby = new RubyDef();
        public EquipmentDef Equipment = new EquipmentDef();

        WonStatDef[] wonIndex;
        SpStatDef[] spIndex;

        public WonStatDef WonStat(StatId id)
        {
            if (wonIndex == null) BuildIndex();
            return wonIndex[(int)id];
        }

        public SpStatDef SpStat(SpStatId id)
        {
            if (spIndex == null) BuildIndex();
            return spIndex[(int)id];
        }

        void BuildIndex()
        {
            var errors = Validate();
            if (errors.Count > 0) throw new InvalidOperationException("밸런스 데이터 오류: " + string.Join(" / ", errors));
        }

        /// <summary>빠진 값·말이 안 되는 값을 찾는다. 문제가 없으면 빈 목록.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var won = new WonStatDef[StatKeys.WonCount];
            foreach (var d in WonStats ?? new List<WonStatDef>())
            {
                if (d == null || !StatKeys.TryParse(d.Id, out StatId id))
                {
                    errors.Add("모르는 원 스탯 id: " + d?.Id);
                    continue;
                }
                if (won[(int)id] != null) errors.Add("원 스탯 id 중복: " + d.Id);
                won[(int)id] = d;
                if (d.Step < 0) errors.Add(d.Id + ": step < 0");
                if (!(d.Cost0 > 0)) errors.Add(d.Id + ": cost0 ≤ 0");
                if (!(d.CostGrowth >= 1)) errors.Add(d.Id + ": costGrowth < 1");
                if (d.MaxLevel < 0) errors.Add(d.Id + ": maxLevel < 0");
                if (d.MilestoneEvery < 0) errors.Add(d.Id + ": milestoneEvery < 0");
                if (d.MilestoneEvery > 0 && !(d.MilestoneMult > 0)) errors.Add(d.Id + ": milestoneMult ≤ 0");
            }
            for (int i = 0; i < won.Length; i++)
            {
                if (won[i] == null) errors.Add("원 스탯 없음: " + StatKeys.Key((StatId)i));
            }

            var sp = new SpStatDef[StatKeys.SpCount];
            foreach (var d in SpStats ?? new List<SpStatDef>())
            {
                if (d == null || !StatKeys.TryParse(d.Id, out SpStatId id))
                {
                    errors.Add("모르는 SP 스탯 id: " + d?.Id);
                    continue;
                }
                if (sp[(int)id] != null) errors.Add("SP 스탯 id 중복: " + d.Id);
                sp[(int)id] = d;
            }
            for (int i = 0; i < sp.Length; i++)
            {
                if (sp[i] == null) errors.Add("SP 스탯 없음: " + StatKeys.Key((SpStatId)i));
            }

            if (Level == null || !(Level.ExpNeedBase > 0) || !(Level.ExpNeedGrowth >= 1)) errors.Add("level: expNeed 값 오류");
            if (Monster == null || !(Monster.Hp0 > 0) || !(Monster.Atk0 >= 0) || !(Monster.AttackInterval > 0))
                errors.Add("monster: 값 오류");
            if (Boss == null || !(Boss.HpMult > 0) || !(Boss.TimeLimit > 0) || !(Boss.AttackInterval > 0))
                errors.Add("boss: 값 오류");
            if (Stage == null || Stage.KillsPerStage < 1 || Stage.StagesPerChapter < 1 || !(Stage.TravelSeconds >= 0)
                || !(Stage.DeathPenaltySeconds >= 0) || !(Stage.RetreatSeconds >= 0))
                errors.Add("stage: 값 오류");
            if (Ruby == null) errors.Add("ruby 없음");
            ValidateEquipment(errors);

            if (errors.Count == 0)
            {
                wonIndex = won;
                spIndex = sp;
            }
            return errors;
        }

        void ValidateEquipment(List<string> errors)
        {
            var e = Equipment;
            if (e == null)
            {
                errors.Add("equipment 없음");
                return;
            }
            int grades = EquipmentCatalog.GradeCount;
            if (!(e.EquipBase > 0) || !(e.RankGrowth >= 1) || !(e.OwnRatio >= 0) || !(e.LevelBonus >= 0)) errors.Add("equipment: 효과 값 오류");
            if (e.OwnMilestoneEvery < 0 || (e.OwnMilestoneEvery > 0 && !(e.OwnMilestoneMult > 0))) errors.Add("equipment: 보유 구간 배율 오류");
            if (e.MaxLevel < 1) errors.Add("equipment: maxLevel < 1");
            if (e.EnhanceCost0 == null || e.EnhanceCost0.Length != grades) errors.Add("equipment: enhanceCost0는 등급 수(6)만큼");
            else
            {
                foreach (double c in e.EnhanceCost0)
                {
                    if (!(c > 0)) errors.Add("equipment: enhanceCost0 ≤ 0");
                }
            }
            if (!(e.EnhanceCostGrowth >= 1)) errors.Add("equipment: enhanceCostGrowth < 1");
            if (e.SynthesizeCount < 2) errors.Add("equipment: synthesizeCount < 2");
            if (e.CollectionRuby == null || e.CollectionRuby.Length != grades) errors.Add("equipment: collectionRuby는 등급 수(6)만큼");

            var g = e.Gacha;
            if (g == null) errors.Add("equipment.gacha 없음");
            else
            {
                if (g.Cost1 < 1 || g.Cost10 < 1) errors.Add("gacha: 비용 < 1");
                CheckRates(errors, "gacha.gradeRates", g.GradeRates, grades);
                CheckRates(errors, "gacha.stepRates", g.StepRates, EquipmentCatalog.StepsPerGrade);
                if (g.PityCount < 0) errors.Add("gacha: pityCount < 0");
                if (g.PityMinGrade < 0 || g.PityMinGrade >= grades) errors.Add("gacha: pityMinGrade 범위 밖");
                else if (g.GradeRates != null && g.GradeRates.Length == grades)
                {
                    double top = 0;
                    for (int i = g.PityMinGrade; i < grades; i++) top += g.GradeRates[i];
                    if (g.PityCount > 0 && !(top > 0)) errors.Add("gacha: 천장 등급 이상의 확률이 0");
                }
            }

            var dr = e.Drop;
            if (dr == null) errors.Add("equipment.drop 없음");
            else
            {
                if (!(dr.MonsterChance >= 0 && dr.MonsterChance <= 1) || !(dr.BossChance >= 0 && dr.BossChance <= 1)) errors.Add("drop: 확률 범위 밖");
                CheckRates(errors, "drop.gradeRates", dr.GradeRates, grades);
            }
        }

        static void CheckRates(List<string> errors, string name, double[] rates, int length)
        {
            if (rates == null || rates.Length != length)
            {
                errors.Add(name + ": " + length + "칸이어야 함");
                return;
            }
            double sum = 0;
            foreach (double r in rates)
            {
                if (!(r >= 0)) errors.Add(name + ": 음수");
                sum += r;
            }
            if (Math.Abs(sum - 1) > 1e-6) errors.Add(name + ": 합이 1이 아님 (" + sum + ")");
        }
    }

    /// <summary>장비 (01_game_design §6, D64·D77·D79). 📝 수치는 실기기 플레이 뒤 확정 (D73).</summary>
    public sealed class EquipmentDef
    {
        /// <summary>기본 장착 효과 (순위 0 = 일반4, 강화 0): 0.10 = +10%.</summary>
        public double EquipBase = 0.10;
        /// <summary>등급 한 칸(순위 1)마다 효과 배율 (D64).</summary>
        public double RankGrowth = 1.2;
        /// <summary>기본 보유 효과 = 기본 장착 효과 × 이 값.</summary>
        public double OwnRatio = 0.25;
        /// <summary>강화 1레벨마다 기본 효과의 +2%.</summary>
        public double LevelBonus = 0.02;
        /// <summary>강화 레벨이 이 배수에 닿을 때마다 보유 효과 × OwnMilestoneMult.</summary>
        public int OwnMilestoneEvery = 100;
        public double OwnMilestoneMult = 1.5;
        /// <summary>최대 강화 레벨 (모든 등급, D56).</summary>
        public int MaxLevel = 500;
        /// <summary>등급별 첫 강화 비용 (원): 일반 … 초월 (04_balance_sim).</summary>
        public double[] EnhanceCost0 = { 100, 400, 1600, 6400, 25600, 102400 };
        public double EnhanceCostGrowth = 1.06;
        /// <summary>같은 장비 몇 개로 바로 위 단계 1개를 만드는지.</summary>
        public int SynthesizeCount = 4;
        /// <summary>도감에 처음 등록할 때 등급별 루비 (01 §10).</summary>
        public long[] CollectionRuby = { 5, 10, 20, 50, 100, 200 };
        public GachaDef Gacha = new GachaDef();
        public DropDef Drop = new DropDef();
    }

    /// <summary>장비 뽑기 (루비, 01 §6.6·D79).</summary>
    public sealed class GachaDef
    {
        public long Cost1 = 30;
        public long Cost10 = 300;
        /// <summary>등급 확률: 일반 … 초월.</summary>
        public double[] GradeRates = { 0.50, 0.30, 0.14, 0.05, 0.009, 0.001 };
        /// <summary>등급 안 단계 확률: [4단계, 3단계, 2단계, 1단계].</summary>
        public double[] StepRates = { 0.50, 0.30, 0.15, 0.05 };
        /// <summary>천장: 마지막으로 PityMinGrade 이상이 나온 뒤 이 횟수째 뽑기는 그 등급 이상 보장. 0이면 천장 없음.</summary>
        public int PityCount = 100;
        /// <summary>천장이 보장하는 가장 낮은 등급 (4 = 레전더리).</summary>
        public int PityMinGrade = EquipmentCatalog.Legendary;
    }

    /// <summary>몬스터 드롭 (01 §6.2, D50 임시값).</summary>
    public sealed class DropDef
    {
        public double MonsterChance = 0.0001;
        public double BossChance = 0.01;
        /// <summary>드롭 등급 확률: 일반 … 초월 (📝 일반~희귀 위주).</summary>
        public double[] GradeRates = { 0.75, 0.25, 0, 0, 0, 0 };
    }

    public sealed class WonStatDef
    {
        public string Id;
        public string Name;
        public double Base;
        /// <summary>강화 1레벨당 증가량.</summary>
        public double Step;
        /// <summary>첫 강화 비용 (0 → 1레벨).</summary>
        public double Cost0;
        public double CostGrowth;
        /// <summary>최대 레벨. 0이면 제한 없음.</summary>
        public int MaxLevel;
        /// <summary>구간 배율 (D64): 강화 증가분이 N레벨마다 milestoneMult배. 0이면 없음.</summary>
        public int MilestoneEvery;
        public double MilestoneMult = 1;

        public bool HasMax => MaxLevel > 0;
    }

    public sealed class SpStatDef
    {
        public string Id;
        public string Name;
        /// <summary>1 SP당 증가 (공격력·체력은 +1% = 0.01, 치명타 피해는 +1%p = 0.01).</summary>
        public double PerPoint;
    }

    public sealed class LevelDef
    {
        public double ExpNeedBase = 20;
        public double ExpNeedGrowth = 1.12;
        public int SpPerLevel = 1;
    }

    public sealed class MonsterDef
    {
        public double Hp0;
        public double HpGrowth;
        public double Atk0;
        public double AtkGrowth;
        public double Won0;
        public double WonGrowth;
        public double Exp0;
        public double ExpGrowth;
        /// <summary>몬스터 공격 간격(초).</summary>
        public double AttackInterval = 1;
    }

    public sealed class BossDef
    {
        public double HpMult;
        public double AtkMult;
        public double WonMult;
        public double ExpMult;
        public double TimeLimit;
        public double AttackInterval = 1;
    }

    public sealed class StageDef
    {
        public int KillsPerStage = 10;
        public int StagesPerChapter = 10;
        /// <summary>이동 속도 100%일 때 다음 몬스터까지 걸리는 시간(초).</summary>
        public double TravelSeconds = 1.5;
        /// <summary>쓰러진 뒤 스테이지를 다시 시작하기까지(초).</summary>
        public double DeathPenaltySeconds = 2;
        /// <summary>보스 시간 초과 뒤 스테이지를 다시 시작하기까지(초).</summary>
        public double RetreatSeconds = 1;
    }

    public sealed class RubyDef
    {
        public long Start;
        public long StageFirstClear;
        /// <summary>10번째 스테이지(10, 20, …)를 처음 깼을 때 (스테이지 보상 대신).</summary>
        public long TenthStageFirstClear;
        public int LevelEvery;
        public long LevelReward;
    }
}
