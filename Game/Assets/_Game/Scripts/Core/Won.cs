using System;
using System.Globalization;

namespace IdleGame.Core
{
    /// <summary>
    /// 원(게임 화폐). double로 계산하고 상한(9,999극… ≈ 10^52, D65)을 넘는 만큼은 버린다.
    /// 10^52 − 1은 double로 1e52와 같은 값이라 상한을 1e52로 둔다 (02_tech_design §3.1).
    /// </summary>
    public readonly struct Won : IEquatable<Won>, IComparable<Won>
    {
        public const double Cap = 1e52;
        const double Tolerance = 1e-12;          // "가진 원 ≥ 비용" 비교의 상대 오차 허용

        public readonly double Value;

        public Won(double value)
        {
            Value = Clamp(value);
        }

        public static readonly Won Zero = new Won(0);

        public bool IsMax => Value >= Cap;

        public Won Add(double amount) => new Won(Value + Math.Max(0, amount));

        public bool CanAfford(double cost) => cost <= 0 || Value >= cost * (1 - Tolerance);

        /// <summary>낼 수 있으면 비용을 뺀 값을 after로 주고 true.</summary>
        public bool TrySpend(double cost, out Won after)
        {
            if (!CanAfford(cost))
            {
                after = this;
                return false;
            }
            after = new Won(Math.Max(0, Value - cost));
            return true;
        }

        public string ToShort() => KoreanNumberFormatter.Format(Value);

        /// <summary>저장용 문자열. JSON 숫자로 저장하면 끝자리가 틀어질 수 있어 문자열로 둔다 (02 §3.4).</summary>
        public string ToSaveString() => Value.ToString("R", CultureInfo.InvariantCulture);

        public static Won FromSaveString(string s) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? new Won(v) : Zero;

        static double Clamp(double v)
        {
            if (double.IsNaN(v) || v <= 0) return 0;
            return v > Cap ? Cap : v;
        }

        public bool Equals(Won other) => Value.Equals(other.Value);
        public override bool Equals(object obj) => obj is Won w && Equals(w);
        public override int GetHashCode() => Value.GetHashCode();
        public int CompareTo(Won other) => Value.CompareTo(other.Value);
        public override string ToString() => ToShort();
    }
}
