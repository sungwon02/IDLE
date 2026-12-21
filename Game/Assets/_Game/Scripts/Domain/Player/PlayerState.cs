using System;
using System.Collections.Generic;
using IdleGame.Core;

namespace IdleGame.Domain
{
    /// <summary>저장되는 플레이어 진행 상태 (1단계 범위).</summary>
    public sealed class PlayerState
    {
        public readonly Wallet Wallet = new Wallet();
        public int Level = 1;
        public double Exp;
        public int SpUnspent;
        public readonly int[] WonStatLevels = new int[StatKeys.WonCount];
        public readonly int[] SpLevels = new int[StatKeys.SpCount];

        /// <summary>지금 있는 스테이지 (처음부터 센 번호, 1부터).</summary>
        public int CurrentStage = 1;
        public int HighestCleared;
        /// <summary>보스에 실패해서 그 스테이지에서 사냥만 하는 중.</summary>
        public bool Farming;
        public bool AutoBoss = true;

        /// <summary>가진 장비·장착·뽑기 천장 (2단계, D77).</summary>
        public readonly Inventory Equipment = new Inventory();

        public static PlayerState NewGame(BalanceConfig cfg, DateTime utc)
        {
            var p = new PlayerState();
            p.Wallet.AddRubyFree(cfg.Ruby.Start, "Start", utc);
            return p;
        }
    }

    public sealed class WalletLogEntry
    {
        public DateTime Utc;
        public string Currency;
        public double Delta;
        public string Reason;
    }

    /// <summary>
    /// 재화 증감은 모두 여기를 거친다 (01_game_design §3.3). 루비 증감과 원 사용은 사유를 남기고 최근 100건만 둔다.
    /// 몬스터 처치로 얻는 원은 너무 잦아서 기록하지 않는다 (기록이 처치 보상으로만 채워지지 않게).
    /// </summary>
    public sealed class Wallet
    {
        public const int LogCapacity = 100;

        readonly List<WalletLogEntry> log = new List<WalletLogEntry>();

        public Won Won { get; private set; } = Won.Zero;
        public long RubyFree { get; private set; }
        public long RubyPaid { get; private set; }
        public long Ruby => RubyFree + RubyPaid;
        public IReadOnlyList<WalletLogEntry> Log => log;

        public void AddWon(double amount) => Won = Won.Add(amount);

        public bool TrySpendWon(double cost, string reason, DateTime utc)
        {
            if (!Won.TrySpend(cost, out var after)) return false;
            Won = after;
            Append(utc, "won", -cost, reason);
            return true;
        }

        public void AddRubyFree(long amount, string reason, DateTime utc)
        {
            if (amount <= 0) return;
            RubyFree += amount;
            Append(utc, "rubyFree", amount, reason);
        }

        /// <summary>
        /// 루비를 쓴다. 📝 무상 루비를 먼저 쓰고 모자라면 유상 루비 (유상 잔액은 환불 대상이라 오래 남게).
        /// 쓴 무상·유상을 따로 기록한다 (§3.3). 모자라면 아무것도 쓰지 않고 false.
        /// </summary>
        public bool TrySpendRuby(long cost, string reason, DateTime utc)
        {
            if (cost <= 0) return true;
            if (Ruby < cost) return false;
            long free = Math.Min(RubyFree, cost);
            long paid = cost - free;
            RubyFree -= free;
            RubyPaid -= paid;
            if (free > 0) Append(utc, "rubyFree", -free, reason);
            if (paid > 0) Append(utc, "rubyPaid", -paid, reason);
            return true;
        }

        public void Restore(Won won, long rubyFree, long rubyPaid, IEnumerable<WalletLogEntry> entries)
        {
            Won = won;
            RubyFree = Math.Max(0, rubyFree);
            RubyPaid = Math.Max(0, rubyPaid);
            log.Clear();
            if (entries != null) log.AddRange(entries);
            Trim();
        }

        void Append(DateTime utc, string currency, double delta, string reason)
        {
            log.Add(new WalletLogEntry { Utc = utc, Currency = currency, Delta = delta, Reason = reason });
            Trim();
        }

        void Trim()
        {
            if (log.Count > LogCapacity) log.RemoveRange(0, log.Count - LogCapacity);
        }
    }
}
