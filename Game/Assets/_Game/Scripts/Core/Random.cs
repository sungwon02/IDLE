namespace IdleGame.Core
{
    /// <summary>랜덤 (테스트에서는 시드를 고정한다, 02_tech_design §3.5).</summary>
    public interface IRandom
    {
        /// <summary>0 이상 1 미만.</summary>
        double NextDouble();
    }

    public sealed class SystemRandom : IRandom
    {
        readonly System.Random random;

        public SystemRandom() => random = new System.Random();

        public SystemRandom(int seed) => random = new System.Random(seed);

        public double NextDouble() => random.NextDouble();
    }
}
