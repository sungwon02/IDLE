using System;

namespace IdleGame.Core
{
    /// <summary>현재 UTC 시각. 지금은 기기 시각, 3단계에서 인터넷 시간으로 바꾼다 (02_tech_design §3.4).</summary>
    public interface ITimeProvider
    {
        DateTime UtcNow { get; }
    }

    public sealed class SystemTimeProvider : ITimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
