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

            if (errors.Count == 0)
            {
                wonIndex = won;
                spIndex = sp;
            }
            return errors;
        }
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
