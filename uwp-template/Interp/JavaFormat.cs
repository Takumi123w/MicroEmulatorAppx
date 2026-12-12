// Java's text forms of numbers and strings: Double.toString, Float.toString and String.hashCode.
// Double.toString uses the shortest digits that round-trip, plain notation for 1e-3 <= |x| < 1e7 and
// computerized scientific notation (d.dddE<n>) otherwise, which is what the JDK prints.
using System;
using System.Globalization;

namespace MicroEmu.Interp
{
    // A library error that interpreted code can catch: the exception class is a Java name.
    public sealed class HostJavaException : Exception
    {
        public readonly string ClassName;

        public HostJavaException(string className, string message) : base(message)
        {
            ClassName = className;
        }
    }

    public static class JavaFormat
    {
        // Integer.parseInt / Long.parseLong: optional single sign, digits in the radix, no spaces, no overflow.
        public static int ParseInt(string s, int radix)
        {
            return (int)ParseIntegral(s, radix, int.MinValue, int.MaxValue);
        }

        public static long ParseLong(string s, int radix)
        {
            return ParseIntegral(s, radix, long.MinValue, long.MaxValue);
        }

        private static long ParseIntegral(string s, int radix, long min, long max)
        {
            if (s == null) throw NumberFormat("null");
            if (radix < 2 || radix > 36) throw NumberFormat("radix " + radix + " out of range");
            string shown = "For input string: \"" + s + "\"";
            int i = 0;
            bool neg = false;
            if (s.Length > 0 && (s[0] == '-' || s[0] == '+'))
            {
                neg = s[0] == '-';
                i = 1;
            }
            if (i >= s.Length) throw NumberFormat(shown);
            decimal acc = 0;
            for (; i < s.Length; i++)
            {
                int d = DigitValue(s[i]);
                if (d < 0 || d >= radix) throw NumberFormat(shown);
                acc = acc * radix + d;
                if (acc > 1e20m) throw NumberFormat(shown);
            }
            if (neg) acc = -acc;
            if (acc < min || acc > max) throw NumberFormat(shown);
            return (long)acc;
        }

        private static int DigitValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'z') return c - 'a' + 10;
            if (c >= 'A' && c <= 'Z') return c - 'A' + 10;
            return -1;
        }

        private static HostJavaException NumberFormat(string message)
        {
            return new HostJavaException("java/lang/NumberFormatException", message);
        }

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

        // String.compareTo: the first differing char's difference, else the length difference.
        public static int CompareTo(string a, string b)
        {
            int n = Math.Min(a.Length, b.Length);
            for (int i = 0; i < n; i++)
            {
                if (a[i] != b[i]) return a[i] - b[i];
            }
            return a.Length - b.Length;
        }

        // compareToIgnoreCase folds each char to upper case, then lower case, as the JDK does.
        public static string FoldCase(string s)
        {
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s) sb.Append(char.ToLowerInvariant(char.ToUpperInvariant(c)));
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
