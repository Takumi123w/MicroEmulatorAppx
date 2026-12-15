// Host implementations of java.util.* classes not in rt.jar:
// Calendar, TimeZone, StringTokenizer, Properties, Arrays, Collections (Date is in Libraries.cs).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MicroEmu.Interp
{
    public sealed class JTimeZone
    {
        public string Id;
        public int RawOffsetMs;

        public JTimeZone(string id, int rawOffsetMs)
        {
            Id = id ?? "UTC";
            RawOffsetMs = rawOffsetMs;
        }

        public static JTimeZone Default
        {
            get
            {
                var tz = TimeZoneInfo.Local;
                return new JTimeZone(tz.Id, (int)tz.BaseUtcOffset.TotalMilliseconds);
            }
        }

        public static JTimeZone FromId(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "UTC" || id == "GMT")
                return new JTimeZone("GMT", 0);
            if (id.StartsWith("GMT+", StringComparison.Ordinal) || id.StartsWith("GMT-", StringComparison.Ordinal))
            {
                int sign = id[3] == '-' ? -1 : 1;
                int hrs = 0, mins = 0;
                string rest = id.Substring(4);
                int colon = rest.IndexOf(':');
                if (colon >= 0)
                {
                    int.TryParse(rest.Substring(0, colon), out hrs);
                    int.TryParse(rest.Substring(colon + 1), out mins);
                }
                else
                {
                    int.TryParse(rest, out hrs);
                }
                return new JTimeZone(id, sign * (hrs * 60 + mins) * 60000);
            }
            try
            {
                var tzi = TimeZoneInfo.FindSystemTimeZoneById(id);
                return new JTimeZone(tzi.Id, (int)tzi.BaseUtcOffset.TotalMilliseconds);
            }
            catch
            {
                return new JTimeZone(id, 0);
            }
        }
    }

    public sealed class JCalendar
    {
        public long TimeMillis;
        public JTimeZone Zone;

        public JCalendar(JTimeZone zone = null)
        {
            Zone = zone ?? JTimeZone.Default;
            TimeMillis = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        private DateTime LocalDateTime
        {
            get
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(TimeMillis)
                    .ToOffset(TimeSpan.FromMilliseconds(Zone.RawOffsetMs)).DateTime;
            }
        }

        private void FromLocalDateTime(DateTime dt)
        {
            var dto = new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Unspecified),
                TimeSpan.FromMilliseconds(Zone.RawOffsetMs));
            TimeMillis = dto.ToUnixTimeMilliseconds();
        }

        public int GetField(int field)
        {
            DateTime dt = LocalDateTime;
            switch (field)
            {
                case 0: return 1; // ERA = AD
                case 1: return dt.Year; // YEAR
                case 2: return dt.Month - 1; // MONTH (0-based)
                case 5: return dt.Day; // DATE / DAY_OF_MONTH
                case 6: return dt.DayOfYear; // DAY_OF_YEAR
                case 7: return (int)dt.DayOfWeek + 1; // DAY_OF_WEEK (SUNDAY=1..SATURDAY=7)
                case 9: return dt.Hour >= 12 ? 1 : 0; // AM_PM
                case 10: return dt.Hour % 12; // HOUR (0..11)
                case 11: return dt.Hour; // HOUR_OF_DAY (0..23)
                case 12: return dt.Minute; // MINUTE
                case 13: return dt.Second; // SECOND
                case 14: return dt.Millisecond; // MILLISECOND
                case 15: return Zone.RawOffsetMs; // ZONE_OFFSET
                case 16: return 0; // DST_OFFSET
                default: return 0;
            }
        }

        public void SetField(int field, int value)
        {
            DateTime dt = LocalDateTime;
            int y = dt.Year, mo = dt.Month, d = dt.Day, h = dt.Hour, mi = dt.Minute, s = dt.Second, ms = dt.Millisecond;
            switch (field)
            {
                case 1: y = value; break;
                case 2: mo = value + 1; break;
                case 5: d = value; break;
                case 10: h = (h >= 12 ? 12 : 0) + (value % 12); break;
                case 11: h = value; break;
                case 12: mi = value; break;
                case 13: s = value; break;
                case 14: ms = value; break;
                case 9: h = (value == 1 ? 12 : 0) + (h % 12); break;
            }
            FromLocalDateTime(BuildNormalizedDateTime(y, mo, d, h, mi, s, ms));
        }

        public void SetFields(int y, int m0, int d, int h, int mi, int s)
        {
            FromLocalDateTime(BuildNormalizedDateTime(y, m0 + 1, d, h, mi, s, 0));
        }

        private static DateTime BuildNormalizedDateTime(int y, int mo, int d, int h, int mi, int s, int ms)
        {
            // Normalize out-of-range months/days/times as java.util.Calendar does
            int extraYears = (mo - 1) / 12;
            int normMonth = ((mo - 1) % 12) + 1;
            if (normMonth <= 0) { normMonth += 12; extraYears--; }
            var baseDt = new DateTime(Math.Max(1, Math.Min(9999, y + extraYears)), normMonth, 1);
            return baseDt.AddDays(d - 1).AddHours(h).AddMinutes(mi).AddSeconds(s).AddMilliseconds(ms);
        }
    }

    public sealed class JStringTokenizer
    {
        private readonly string _str;
        private string _delims;
        private readonly bool _retDelims;
        private int _pos;

        public JStringTokenizer(string str, string delims, bool retDelims)
        {
            _str = str ?? "";
            _delims = delims ?? " \t\n\r\f";
            _retDelims = retDelims;
        }

        private bool IsDelim(char c) { return _delims.IndexOf(c) >= 0; }

        private int SkipDelims(int start)
        {
            int p = start;
            while (!_retDelims && p < _str.Length && IsDelim(_str[p])) p++;
            return p;
        }

        public bool HasMoreTokens()
        {
            _pos = SkipDelims(_pos);
            return _pos < _str.Length;
        }

        public string NextToken()
        {
            _pos = SkipDelims(_pos);
            if (_pos >= _str.Length)
                throw new HostJavaException("java/util/NoSuchElementException", "no more tokens");
            int start = _pos;
            if (_retDelims && IsDelim(_str[_pos]))
            {
                _pos++;
                return _str.Substring(start, 1);
            }
            while (_pos < _str.Length && !IsDelim(_str[_pos])) _pos++;
            return _str.Substring(start, _pos - start);
        }

        public string NextToken(string delims)
        {
            _delims = delims ?? "";
            return NextToken();
        }

        public int CountTokens()
        {
            int count = 0;
            int p = _pos;
            while (p < _str.Length)
            {
                while (!_retDelims && p < _str.Length && IsDelim(_str[p])) p++;
                if (p >= _str.Length) break;
                if (_retDelims && IsDelim(_str[p])) { p++; count++; continue; }
                while (p < _str.Length && !IsDelim(_str[p])) p++;
                count++;
            }
            return count;
        }
    }

    public sealed class JProperties
    {
        public readonly Dictionary<string, string> Entries = new Dictionary<string, string>();
        public readonly JProperties Defaults;

        public JProperties(JProperties defaults = null) { Defaults = defaults; }

        public string GetProperty(string key, string defVal = null)
        {
            string v;
            if (key != null && Entries.TryGetValue(key, out v)) return v;
            return Defaults != null ? Defaults.GetProperty(key, defVal) : defVal;
        }

        public string SetProperty(string key, string val)
        {
            string prev;
            Entries.TryGetValue(key, out prev);
            Entries[key] = val;
            return prev;
        }

        public void Load(Stream s)
        {
            if (s == null) return;
            using (var sr = new StreamReader(s, Encoding.UTF8, true, 1024, true))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    string t = line.Trim();
                    if (t.Length == 0 || t[0] == '#' || t[0] == '!') continue;
                    int eq = t.IndexOfAny(new[] { '=', ':' });
                    if (eq < 0) Entries[t] = "";
                    else Entries[t.Substring(0, eq).Trim()] = t.Substring(eq + 1).Trim();
                }
            }
        }
    }

    public static class JavaUtil
    {
        private static readonly Dictionary<string, int> CalendarConstants = new Dictionary<string, int>
        {
            { "ERA", 0 }, { "YEAR", 1 }, { "MONTH", 2 }, { "WEEK_OF_YEAR", 3 }, { "WEEK_OF_MONTH", 4 },
            { "DATE", 5 }, { "DAY_OF_MONTH", 5 }, { "DAY_OF_YEAR", 6 }, { "DAY_OF_WEEK", 7 },
            { "DAY_OF_WEEK_IN_MONTH", 8 }, { "AM_PM", 9 }, { "HOUR", 10 }, { "HOUR_OF_DAY", 11 },
            { "MINUTE", 12 }, { "SECOND", 13 }, { "MILLISECOND", 14 }, { "ZONE_OFFSET", 15 }, { "DST_OFFSET", 16 },
            { "SUNDAY", 1 }, { "MONDAY", 2 }, { "TUESDAY", 3 }, { "WEDNESDAY", 4 }, { "THURSDAY", 5 }, { "FRIDAY", 6 }, { "SATURDAY", 7 },
            { "JANUARY", 0 }, { "FEBRUARY", 1 }, { "MARCH", 2 }, { "APRIL", 3 }, { "MAY", 4 }, { "JUNE", 5 },
            { "JULY", 6 }, { "AUGUST", 7 }, { "SEPTEMBER", 8 }, { "OCTOBER", 9 }, { "NOVEMBER", 10 }, { "DECEMBER", 11 }, { "UNDECIMBER", 12 },
            { "AM", 0 }, { "PM", 1 },
        };

        public static object GetStaticField(string owner, string name)
        {
            if (owner == "java/util/Calendar" || owner == "java/util/GregorianCalendar")
            {
                int v;
                if (CalendarConstants.TryGetValue(name, out v)) return v;
            }
            return Libraries.Unhandled;
        }

        public static object New(string cls, string desc, object[] a)
        {
            switch (cls)
            {
                case "java/util/Calendar":
                case "java/util/GregorianCalendar":
                    return new JCalendar();
                case "java/util/StringTokenizer":
                    return new JStringTokenizer(
                        (string)a[0],
                        a.Length > 1 ? (string)a[1] : " \t\n\r\f",
                        a.Length > 2 && Vm.AsInt(a[2]) != 0);
                case "java/util/Properties":
                    return new JProperties(a.Length > 0 ? a[0] as JProperties : null);
            }
            return null;
        }

        public static bool TryInvokeStatic(string owner, string name, string desc, object[] a, out object result)
        {
            result = null;
            if (owner == "java/util/Calendar")
            {
                if (name == "getInstance")
                {
                    result = new JCalendar(a.Length > 0 && a[0] is JTimeZone ? (JTimeZone)a[0] : null);
                    return true;
                }
                return false;
            }
            if (owner == "java/util/TimeZone")
            {
                switch (name)
                {
                    case "getDefault": result = JTimeZone.Default; return true;
                    case "getTimeZone": result = JTimeZone.FromId((string)a[0]); return true;
                    case "getAvailableIDs": result = new object[] { "GMT", "UTC" }; return true;
                }
                return false;
            }
            if (owner == "java/util/Arrays")
                return ArraysCall(name, desc, a, out result);
            if (owner == "java/util/Collections")
                return CollectionsCall(name, desc, a, out result);
            return false;
        }

        public static bool TryInvokeVirtual(object recv, string name, string desc, object[] a, out object result)
        {
            result = null;
            var cal = recv as JCalendar;
            if (cal != null)
            {
                switch (name + desc)
                {
                    case "get(I)I": result = cal.GetField(Vm.AsInt(a[0])); return true;
                    case "set(II)V": cal.SetField(Vm.AsInt(a[0]), Vm.AsInt(a[1])); return true;
                    case "set(III)V": cal.SetFields(Vm.AsInt(a[0]), Vm.AsInt(a[1]), Vm.AsInt(a[2]), 0, 0, 0); return true;
                    case "set(IIIII)V": cal.SetFields(Vm.AsInt(a[0]), Vm.AsInt(a[1]), Vm.AsInt(a[2]), Vm.AsInt(a[3]), Vm.AsInt(a[4]), 0); return true;
                    case "set(IIIIII)V": cal.SetFields(Vm.AsInt(a[0]), Vm.AsInt(a[1]), Vm.AsInt(a[2]), Vm.AsInt(a[3]), Vm.AsInt(a[4]), Vm.AsInt(a[5])); return true;
                    case "getTime()Ljava/util/Date;": result = new JDate { TimeMillis = cal.TimeMillis }; return true;
                    case "setTime(Ljava/util/Date;)V": if (a[0] is JDate) cal.TimeMillis = ((JDate)a[0]).TimeMillis; return true;
                    case "getTimeInMillis()J": result = cal.TimeMillis; return true;
                    case "setTimeInMillis(J)V": cal.TimeMillis = Vm.AsLong(a[0]); return true;
                    case "getTimeZone()Ljava/util/TimeZone;": result = cal.Zone; return true;
                    case "setTimeZone(Ljava/util/TimeZone;)V": if (a[0] is JTimeZone) cal.Zone = (JTimeZone)a[0]; return true;
                    case "clear()V": cal.TimeMillis = 0; return true;
                    case "clear(I)V": return true;
                    case "isSet(I)Z": result = 1; return true;
                    case "before(Ljava/lang/Object;)Z": result = a[0] is JCalendar && cal.TimeMillis < ((JCalendar)a[0]).TimeMillis ? 1 : 0; return true;
                    case "after(Ljava/lang/Object;)Z": result = a[0] is JCalendar && cal.TimeMillis > ((JCalendar)a[0]).TimeMillis ? 1 : 0; return true;
                    case "equals(Ljava/lang/Object;)Z": result = a[0] is JCalendar && cal.TimeMillis == ((JCalendar)a[0]).TimeMillis ? 1 : 0; return true;
                    case "hashCode()I": result = (int)(cal.TimeMillis ^ (cal.TimeMillis >> 32)); return true;
                    case "toString()Ljava/lang/String;": result = "java.util.Calendar[time=" + cal.TimeMillis + "]"; return true;
                }
                return false;
            }
            var tz = recv as JTimeZone;
            if (tz != null)
            {
                switch (name + desc)
                {
                    case "getID()Ljava/lang/String;": result = tz.Id; return true;
                    case "getRawOffset()I": result = tz.RawOffsetMs; return true;
                    case "getOffset(IIIIII)I": result = tz.RawOffsetMs; return true;
                    case "useDaylightTime()Z": result = 0; return true;
                    case "equals(Ljava/lang/Object;)Z": result = a[0] is JTimeZone && ((JTimeZone)a[0]).Id == tz.Id ? 1 : 0; return true;
                    case "hashCode()I": result = tz.Id.GetHashCode(); return true;
                    case "toString()Ljava/lang/String;": result = tz.Id; return true;
                }
                return false;
            }
            var st = recv as JStringTokenizer;
            if (st != null)
            {
                switch (name + desc)
                {
                    case "hasMoreTokens()Z":
                    case "hasMoreElements()Z": result = st.HasMoreTokens() ? 1 : 0; return true;
                    case "nextToken()Ljava/lang/String;":
                    case "nextElement()Ljava/lang/Object;": result = st.NextToken(); return true;
                    case "nextToken(Ljava/lang/String;)Ljava/lang/String;": result = st.NextToken((string)a[0]); return true;
                    case "countTokens()I": result = st.CountTokens(); return true;
                }
                return false;
            }
            var pr = recv as JProperties;
            if (pr != null)
            {
                switch (name + desc)
                {
                    case "getProperty(Ljava/lang/String;)Ljava/lang/String;": result = pr.GetProperty((string)a[0]); return true;
                    case "getProperty(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;": result = pr.GetProperty((string)a[0], (string)a[1]); return true;
                    case "setProperty(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/Object;": result = pr.SetProperty((string)a[0], (string)a[1]); return true;
                    case "propertyNames()Ljava/util/Enumeration;": result = new JEnumeration(new List<object>(pr.Entries.Keys)); return true;
                    case "load(Ljava/io/InputStream;)V": pr.Load(a[0] as Stream); return true;
                    case "put(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;": result = pr.SetProperty(Libraries.Str(a[0]), Libraries.Str(a[1])); return true;
                    case "get(Ljava/lang/Object;)Ljava/lang/Object;": result = pr.GetProperty(Libraries.Str(a[0])); return true;
                    case "containsKey(Ljava/lang/Object;)Z": result = pr.Entries.ContainsKey(Libraries.Str(a[0])) ? 1 : 0; return true;
                    case "size()I": result = pr.Entries.Count; return true;
                    case "isEmpty()Z": result = pr.Entries.Count == 0 ? 1 : 0; return true;
                    case "clear()V": pr.Entries.Clear(); return true;
                    case "keys()Ljava/util/Enumeration;": result = new JEnumeration(new List<object>(pr.Entries.Keys)); return true;
                    case "elements()Ljava/util/Enumeration;": result = new JEnumeration(new List<object>(pr.Entries.Values)); return true;
                }
                return false;
            }
            return false;
        }

        private static bool ArraysCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name)
            {
                case "fill":
                {
                    int off = a.Length == 4 ? Vm.AsInt(a[1]) : 0;
                    int end = a.Length == 4 ? Vm.AsInt(a[2]) : ((Array)a[0]).Length;
                    object val = a.Length == 4 ? a[3] : a[1];
                    if (a[0] is int[]) { var arr = (int[])a[0]; int v = Vm.AsInt(val); for (int i = off; i < end; i++) arr[i] = v; return true; }
                    if (a[0] is byte[]) { var arr = (byte[])a[0]; byte v = (byte)Vm.AsInt(val); for (int i = off; i < end; i++) arr[i] = v; return true; }
                    if (a[0] is short[]) { var arr = (short[])a[0]; short v = (short)Vm.AsInt(val); for (int i = off; i < end; i++) arr[i] = v; return true; }
                    if (a[0] is char[]) { var arr = (char[])a[0]; char v = (char)Vm.AsInt(val); for (int i = off; i < end; i++) arr[i] = v; return true; }
                    if (a[0] is long[]) { var arr = (long[])a[0]; long v = Vm.AsLong(val); for (int i = off; i < end; i++) arr[i] = v; return true; }
                    if (a[0] is float[]) { var arr = (float[])a[0]; float v = Vm.AsFloat(val); for (int i = off; i < end; i++) arr[i] = v; return true; }
                    if (a[0] is double[]) { var arr = (double[])a[0]; double v = Vm.AsDouble(val); for (int i = off; i < end; i++) arr[i] = v; return true; }
                    if (a[0] is object[]) { var arr = (object[])a[0]; for (int i = off; i < end; i++) arr[i] = val; return true; }
                    return false;
                }
                case "sort":
                {
                    int off = a.Length == 3 ? Vm.AsInt(a[1]) : 0;
                    int len = a.Length == 3 ? Vm.AsInt(a[2]) - off : ((Array)a[0]).Length;
                    Array.Sort((Array)a[0], off, len);
                    return true;
                }
                case "binarySearch":
                    result = Array.BinarySearch((Array)a[0], a[1]);
                    return true;
                case "copyOf":
                {
                    var src = (Array)a[0];
                    int newLen = Vm.AsInt(a[1]);
                    var dst = Array.CreateInstance(src.GetType().GetElementType(), newLen);
                    Array.Copy(src, dst, Math.Min(src.Length, newLen));
                    result = dst;
                    return true;
                }
                case "copyOfRange":
                {
                    var src = (Array)a[0];
                    int from = Vm.AsInt(a[1]), to = Vm.AsInt(a[2]);
                    int newLen = Math.Max(0, to - from);
                    var dst = Array.CreateInstance(src.GetType().GetElementType(), newLen);
                    if (from < src.Length && newLen > 0)
                        Array.Copy(src, from, dst, 0, Math.Min(src.Length - from, newLen));
                    result = dst;
                    return true;
                }
                case "equals":
                {
                    var x = a[0] as Array; var y = a[1] as Array;
                    if (ReferenceEquals(x, y)) { result = 1; return true; }
                    if (x == null || y == null || x.Length != y.Length) { result = 0; return true; }
                    for (int i = 0; i < x.Length; i++)
                        if (!Equals(x.GetValue(i), y.GetValue(i))) { result = 0; return true; }
                    result = 1;
                    return true;
                }
                case "toString":
                {
                    var arr = a[0] as Array;
                    if (arr == null) { result = "null"; return true; }
                    var sb = new StringBuilder("[");
                    for (int i = 0; i < arr.Length; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(Libraries.Str(arr.GetValue(i)));
                    }
                    sb.Append("]");
                    result = sb.ToString();
                    return true;
                }
            }
            return false;
        }

        private static bool CollectionsCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name)
            {
                case "emptyList": result = new JArrayList(); return true;
                case "emptyMap": result = new JHashMap(); return true;
                case "emptySet": result = new JHashSet(); return true;
                case "singletonList":
                {
                    var l = new JArrayList();
                    l.Items.Add(a[0]);
                    result = l;
                    return true;
                }
                case "reverse":
                    if (a[0] is JArrayList) ((JArrayList)a[0]).Items.Reverse();
                    else if (a[0] is JVector) ((JVector)a[0]).Items.Reverse();
                    return true;
                case "sort":
                    if (a[0] is JArrayList) ((JArrayList)a[0]).Items.Sort();
                    else if (a[0] is JVector) ((JVector)a[0]).Items.Sort();
                    return true;
            }
            return false;
        }
    }
}
