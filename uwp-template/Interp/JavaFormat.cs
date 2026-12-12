// Java's text forms of numbers and strings: Double.toString, Float.toString and String.hashCode.
// Double.toString uses the shortest digits that round-trip, plain notation for 1e-3 <= |x| < 1e7 and
// computerized scientific notation (d.dddE<n>) otherwise, which is what the JDK prints.
using System;
using System.Globalization;

namespace MicroEmu.Interp
{
    public static class JavaFormat
    {
        public static string Double(double d)
        {
            if (double.IsNaN(d)) return "NaN";
            if (double.IsPositiveInfinity(d)) return "Infinity";
            if (double.IsNegativeInfinity(d)) return "-Infinity";
            if (d == 0) return (1 / d < 0) ? "-0.0" : "0.0";
            return Format(Math.Abs(d).ToString("R", CultureInfo.InvariantCulture), d < 0);
        }

        public static string Float(float f)
        {
            if (float.IsNaN(f)) return "NaN";
            if (float.IsPositiveInfinity(f)) return "Infinity";
            if (float.IsNegativeInfinity(f)) return "-Infinity";
            if (f == 0) return (1 / f < 0) ? "-0.0" : "0.0";
            return Format(Math.Abs(f).ToString("R", CultureInfo.InvariantCulture), f < 0);
        }

        // `text` is a positive finite number in C#'s shortest round-trip form.
        private static string Format(string text, bool negative)
        {
            int e = text.IndexOfAny(new[] { 'E', 'e' });
            int exp10 = 0;
            string mant = text;
            if (e >= 0)
            {
                exp10 = int.Parse(text.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                mant = text.Substring(0, e);
            }
            int dot = mant.IndexOf('.');
            string digits = dot >= 0 ? mant.Remove(dot, 1) : mant;
            int pointPos = (dot >= 0 ? dot : mant.Length) + exp10;

            // Drop leading zeros (each one moves the decimal point left) and trailing zeros.
            int lead = 0;
            while (lead < digits.Length - 1 && digits[lead] == '0') lead++;
            digits = digits.Substring(lead);
            pointPos -= lead;
            digits = digits.TrimEnd('0');
            if (digits.Length == 0) digits = "0";

            // Scientific exponent of the first significant digit.
            int sciExp = pointPos - 1;
            double magnitude = double.Parse(text, CultureInfo.InvariantCulture);
            var sb = new System.Text.StringBuilder();
            if (negative) sb.Append('-');

            bool plain = magnitude >= 1e-3 && magnitude < 1e7;
            if (plain)
            {
                if (sciExp >= 0)
                {
                    string intPart = digits.Length > sciExp + 1 ? digits.Substring(0, sciExp + 1) : digits.PadRight(sciExp + 1, '0');
                    string frac = digits.Length > sciExp + 1 ? digits.Substring(sciExp + 1) : "0";
                    sb.Append(intPart).Append('.').Append(frac);
                }
                else
                {
                    sb.Append("0.").Append('0', -sciExp - 1).Append(digits);
                }
            }
            else
            {
                string frac = digits.Length > 1 ? digits.Substring(1) : "0";
                sb.Append(digits[0]).Append('.').Append(frac).Append('E').Append(sciExp.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        // java.lang.String.hashCode: s[0]*31^(n-1) + ... + s[n-1], in 32-bit wrapping arithmetic.
        public static int StringHash(string s)
        {
            int h = 0;
            unchecked
            {
                for (int i = 0; i < s.Length; i++) h = 31 * h + s[i];
            }
            return h;
        }
    }
}
