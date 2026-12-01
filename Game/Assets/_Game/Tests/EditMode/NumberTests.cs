using IdleGame.Core;
using NUnit.Framework;

namespace IdleGame.Tests
{
    /// <summary>짧은 표기와 원 상한 (01_game_design §3.2, 02_tech_design §3.1 경계값).</summary>
    public class NumberTests
    {
        [TestCase(0, "0")]
        [TestCase(-5, "0")]
        [TestCase(1, "1")]
        [TestCase(9999, "9,999")]
        [TestCase(9999.99, "9,999")]
        [TestCase(10000, "1만")]
        [TestCase(12345, "1.23만")]
        [TestCase(99999999, "9,999만")]
        [TestCase(1e8, "1억")]
        [TestCase(123456789, "1.23억")]
        [TestCase(1234567890, "12.3억")]
        [TestCase(123456789000, "1,234억")]
        [TestCase(1234567890000, "1.23조")]
        [TestCase(1e20, "1해")]
        [TestCase(1.5e20, "1.5해")]
        [TestCase(9.87e31, "9,870양")]
        [TestCase(1e32, "1구")]
        [TestCase(1.23e36, "1.23간")]
        [TestCase(1e40, "1정")]
        [TestCase(1e44, "1재")]
        [TestCase(1e48, "1극")]
        [TestCase(9.87e51, "9,870극")]
        [TestCase(1e52, "9,999극")]
        [TestCase(1e60, "9,999극")]
        [TestCase(114.99999999999999, "115")]   // 100 × 1.15 같은 계산 오차
        [TestCase(1.2299999999999998e36, "1.23간")]
        public void Format_MatchesDocumentTable(double value, string expected)
        {
            Assert.AreEqual(expected, KoreanNumberFormatter.Format(value));
        }

        [Test]
        public void Format_NaN_IsZero()
        {
            Assert.AreEqual("0", KoreanNumberFormatter.Format(double.NaN));
        }

        [Test]
        public void Format_JustBelow1Gu_ShowsOneGu()
        {
            // 10^32보다 한 칸 작은 double을 1양으로 나누면 반올림으로 정확히 10,000이 된다 (02 §3.1)
            Assert.AreEqual("1구", KoreanNumberFormatter.Format(TestUtil.NextDown(1e32)));
        }

        [Test]
        public void Format_NeverShowsTenThousandOfAUnit()
        {
            double[] pows = { 1e4, 1e8, 1e12, 1e16, 1e20, 1e24, 1e28, 1e32, 1e36, 1e40, 1e44, 1e48, 1e52 };
            foreach (double p in pows)
            {
                foreach (double v in new[] { TestUtil.NextDown(p), p, TestUtil.NextDown(TestUtil.NextDown(p)) })
                {
                    string s = KoreanNumberFormatter.Format(v);
                    Assert.IsFalse(s.StartsWith("10,000"), $"{v:R} → {s}");
                    Assert.IsFalse(s.StartsWith("10000"), $"{v:R} → {s}");
                }
            }
        }

        [TestCase(0.125, "12.5%")]
        [TestCase(0.001, "0.1%")]
        [TestCase(0, "0%")]
        [TestCase(1, "100%")]
        [TestCase(1.5, "150%")]
        [TestCase(78.58, "7,858%")]
        [TestCase(1.15, "115%")]
        public void Percent(double ratio, string expected)
        {
            Assert.AreEqual(expected, KoreanNumberFormatter.Percent(ratio));
        }

        [Test]
        public void Won_ClampsToCapAndIgnoresNegative()
        {
            Assert.AreEqual(0, new Won(-1).Value);
            Assert.AreEqual(0, new Won(double.NaN).Value);
            var max = new Won(2e52);
            Assert.AreEqual(Won.Cap, max.Value);
            Assert.IsTrue(max.IsMax);
            Assert.AreEqual(Won.Cap, new Won(9e51).Add(5e51).Value);
            Assert.AreEqual("9,999극", max.ToShort());
            Assert.IsFalse(new Won(9e51).IsMax);
        }

        [Test]
        public void Won_AffordToleratesRounding()
        {
            var w = new Won(100);
            Assert.IsTrue(w.CanAfford(100));
            Assert.IsTrue(w.CanAfford(100 * (1 + 1e-13)));
            Assert.IsFalse(w.CanAfford(100.01));
            Assert.IsTrue(w.TrySpend(100 * (1 + 1e-13), out var after));
            Assert.AreEqual(0, after.Value);
            Assert.IsFalse(w.TrySpend(101, out var same));
            Assert.AreEqual(100, same.Value);
        }

        [Test]
        public void Won_SaveStringRoundTrips()
        {
            foreach (double v in new[] { 0, 1, 12345.678, 1.2345678901234567e40, Won.Cap })
            {
                var w = new Won(v);
                Assert.AreEqual(w.Value, Won.FromSaveString(w.ToSaveString()).Value);
            }
            Assert.AreEqual(0, Won.FromSaveString("garbage").Value);
            Assert.AreEqual(0, Won.FromSaveString(null).Value);
        }
    }
}
