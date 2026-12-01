using System;
using System.Collections.Generic;
using System.IO;
using IdleGame.Core;
using IdleGame.Domain;
using IdleGame.Infrastructure;

namespace IdleGame.Tests
{
    sealed class FixedRandom : IRandom
    {
        public double Value;

        public FixedRandom(double value) => Value = value;

        public double NextDouble() => Value;
    }

    sealed class FixedTime : ITimeProvider
    {
        public DateTime UtcNow { get; set; } = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    static class TestUtil
    {
        public static string BalancePath =>
            Path.Combine(UnityEngine.Application.dataPath, "_Game", "Resources", "Balance", "balance.json");

        /// <summary>실제 게임이 쓰는 데이터 파일을 읽는다 (파일이 바뀌면 테스트도 함께 확인됨).</summary>
        public static BalanceConfig LoadBalance() => BalanceLoader.Parse(File.ReadAllText(BalancePath));

        /// <summary>실제 데이터 파일에서 읽고 일부 값을 바꾼다.</summary>
        public static BalanceConfig LoadBalance(Action<BalanceConfig> change)
        {
            var cfg = LoadBalance();
            change(cfg);
            return cfg;
        }

        public static GameSession NewSession(BalanceConfig cfg, PlayerState player = null, double random = 0.99)
        {
            var time = new FixedTime();
            return new GameSession(cfg, player ?? PlayerState.NewGame(cfg, time.UtcNow), new FixedRandom(random), time);
        }

        public static List<GameEvent> Drain(GameSession s)
        {
            var list = new List<GameEvent>();
            s.DrainEvents(list);
            return list;
        }

        public static int Count(List<GameEvent> events, GameEventType type)
        {
            int n = 0;
            foreach (var e in events)
            {
                if (e.Type == type) n++;
            }
            return n;
        }

        /// <summary>조건이 될 때까지 0.05초씩 진행 (최대 seconds초).</summary>
        public static bool RunUntil(GameSession s, Func<bool> condition, double seconds, List<GameEvent> collect = null)
        {
            for (double t = 0; t < seconds; t += 0.05)
            {
                s.Tick(0.05);
                if (collect != null) s.DrainEvents(collect);
                if (condition()) return true;
            }
            return false;
        }

        public static double NextDown(double v) => BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(v) - 1);
    }
}
