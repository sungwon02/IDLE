using System;
using System.Globalization;

namespace IdleGame.Core
{
    /// <summary>
    /// 원·전투 수치의 짧은 한국어 표기 (D18·D65): 가장 큰 단위 하나, 유효숫자 3자리, 내림.
    /// 예) 12,345 → 1.23만, 1,234,567,890 → 12.3억, 123,456,789,000 → 1,234억, 1.5×10^20 → 1.5해.
    /// 단위는 만(10^4) ~ 극(10^48).
    /// - double 오차 때문에 115가 114.99999999999999로 계산되는 일이 있어, 내림하기 전에 아주 작은 비율(10^-12)만큼 올려 준다.
    /// - 나눈 값이 10,000 이상이 되면(반올림·위 보정 때문) 다음 단위 1로 올리고 (예: 10^32보다 한 칸 작은 값 → 1구),
    ///   마지막 단위(극)에서는 9,999로 막는다 (02_tech_design §3.1).
    /// </summary>
    public static class KoreanNumberFormatter
    {
        static readonly string[] Units = { "", "만", "억", "조", "경", "해", "자", "양", "구", "간", "정", "재", "극" };

        // 거듭제곱을 곱셈으로 만들면 10^24부터 오차가 생기므로 리터럴로 둔다.
        static readonly double[] Pow = { 1, 1e4, 1e8, 1e12, 1e16, 1e20, 1e24, 1e28, 1e32, 1e36, 1e40, 1e44, 1e48 };

        const double Nudge = 1 + 1e-12;

        public static string Format(double v)
        {
            if (double.IsNaN(v) || v <= 0) return "0";

            int last = Units.Length - 1;
            int u = 0;
            while (u < last && v >= Pow[u + 1]) u++;
            double q = v / Pow[u] * Nudge;
            if (q >= 10000)
            {
                if (u < last)
                {
                    u++;
                    q /= 10000;
                }
                else
                {
                    q = 9999;
                }
            }
            if (u == 0) return Math.Floor(q).ToString("#,0", CultureInfo.InvariantCulture);
            return Digits(q) + Units[u];
        }

        /// <summary>백분율 표기 (예: 0.125 → "12.5%", 78.58 → "7,858%").</summary>
        public static string Percent(double ratio)
        {
            if (double.IsNaN(ratio) || ratio <= 0) return "0%";
            double p = ratio * 100;
            if (p < 100) return Trim(Math.Floor(p * 10 * Nudge) / 10, "0.0") + "%";
            return Format(p) + "%";
        }

        /// <summary>단위 안의 값(1 이상 10,000 미만)을 유효숫자 3자리로 내림. 정수 부분이 3~4자리면 소수 없이.</summary>
        static string Digits(double q)
        {
            if (q >= 100) return Math.Floor(q).ToString("#,0", CultureInfo.InvariantCulture);
            if (q >= 10) return Trim(Math.Floor(q * 10) / 10, "0.0");
            return Trim(Math.Floor(q * 100) / 100, "0.00");
        }

        static string Trim(double x, string fmt)
        {
            string s = x.ToString(fmt, CultureInfo.InvariantCulture);
            if (s.Contains(".")) s = s.TrimEnd('0').TrimEnd('.');
            return s;
        }
    }
}
