// Hand-written subset of the Java class library used by MIDlets. The Android reference runtime
// reaches these classes through reflection; UWP has no host JVM, so each supported method is
// written out here. Unsupported calls throw a descriptive MissingMethodException.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using MicroEmu.Io;
using MicroEmu.Media;

namespace MicroEmu.Interp
{
    public sealed class JVector
    {
        public readonly List<object> Items = new List<object>();
    }

    public sealed class JRandom
    {
        public Random Rnd = new Random();
    }

    public sealed class JHashtable
    {
        public readonly Dictionary<string, object> Entries = new Dictionary<string, object>();
    }

    // java.lang.Byte and java.lang.Short objects: Kind is "Byte" or "Short", Value is the range-checked number.
    // java.io.PrintStream stand-in for System.out/System.err. Games and chatty apps call println
    // for debug output; routing it to the host console keeps those apps running.
    public sealed class JPrintStream
    {
        // UWP has no System.Console; Debug output shows in the debugger and the Visual Studio output window.
        public void Print(string s) { System.Diagnostics.Debug.Write(s); }
        public void Println(string s) { System.Diagnostics.Debug.WriteLine(s); }
    }

    // java.lang.Runtime: enough of the memory API for CLDC apps that check free memory at startup.
    public sealed class JRuntime
    {
        public int FreeMemory() { return int.MaxValue / 4; }
        public int TotalMemory() { return int.MaxValue / 2; }
    }

    public sealed class JBoxed
    {
        public readonly string Kind;
        public readonly int Value;
        public JBoxed(string kind, int v) { Kind = kind; Value = v; }
        public string ClassName { get { return "java/lang/" + Kind; } }
        public override bool Equals(object o) { var b = o as JBoxed; return b != null && b.Kind == Kind && b.Value == Value; }
        public override int GetHashCode() { return Value; }
    }

    public sealed class JInteger
    {
        public int Value;
        public JInteger(int v) { Value = v; }
        public override bool Equals(object o) { var i = o as JInteger; return i != null && i.Value == Value; }
        public override int GetHashCode() { return Value; }
    }

    // A thread created by interpreted code. start() runs the target's run() on a background thread;
    // the VM frames are per-call, so the shared JObject state is all the two threads need.
    public sealed class JThread
    {
        private readonly Vm _vm;
        private JObject _self;
        private JObject _target;
        private System.Threading.Tasks.Task _task;

        public JThread(Vm vm) { _vm = vm; }

        public void SetSelf(JObject self) { _self = self; }
        public void SetTarget(object target) { _target = target as JObject; }

        public bool IsAlive() { return _task != null && !_task.IsCompleted; }
        public void Join()
        {
            if (_task == null) return;
            Vm.ReleaseGilWhileBlocked();
            try { _task.Wait(); }
            finally { Vm.ReacquireGilAfterBlocking(); }
        }

        public void Start()
        {
            JObject target = _target ?? _self;
            if (target == null) return;
            // UWP has no System.Threading.Thread, so the MIDlet thread runs on the thread pool.
            _task = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    _vm.InvokeVirtualInternal(182, target, target.Cls.Name, "run", "()V", new object[0]);
                }
                catch (Exception e)
                {
                    System.Diagnostics.Debug.WriteLine("MIDlet thread stopped: " + e.Message);
                }
            });
        }

        // Thread.sleep: the interpreter lock is free while this thread waits.
        public static void Sleep(long ms)
        {
            Vm.ReleaseGilWhileBlocked();
            try
            {
                System.Threading.Tasks.Task.Delay((int)Math.Max(0, Math.Min(ms, int.MaxValue))).Wait();
            }
            finally
            {
                Vm.ReacquireGilAfterBlocking();
            }
        }
    }

    internal static class Libraries
    {
        // Returned by TryGetStaticField when the owner/field is not handled here.
        internal static readonly object Unhandled = new object();
        internal static readonly JPrintStream StandardOut = new JPrintStream();
        internal static readonly JBoxed BooleanTrue = new JBoxed("Boolean", 1);
        internal static readonly JBoxed BooleanFalse = new JBoxed("Boolean", 0);
        internal static readonly JRuntime RuntimeInstance = new JRuntime();

        private static int I(object v) { return Vm.AsInt(v); }
        private static long J(object v) { return v is long ? (long)v : Convert.ToInt64(I(v)); }
        private static double D(object v)
        {
            if (v is double) return (double)v;
            if (v is float) return (float)v;
            return Convert.ToDouble(I(v));
        }
        private static bool Z(object v) { return I(v) != 0; }
        private static char C(object v) { return (char)I(v); }
        private static int Bool(bool b) { return b ? 1 : 0; }

        // String.valueOf(Object): interpreted objects answer through their own toString().
        internal static string Str(object v)
        {
            if (v == null) return "null";
            if (v is JInteger) return ((JInteger)v).Value.ToString();
            if (v is JBoxed)
            {
                var b = (JBoxed)v;
                if (b.Kind == "Boolean") return b.Value != 0 ? "true" : "false";
                return b.Kind == "Character" ? ((char)b.Value).ToString() : b.Value.ToString();
            }
            var jo = v as JObject;
            if (jo != null)
            {
                var s = Vm.Current.InvokeVirtualInternal(182, jo, "java/lang/Object", "toString", "()Ljava/lang/String;", new object[0]) as string;
                return s ?? "null";
            }
            if (v is double) return JavaFormat.Double((double)v);
            if (v is float) return JavaFormat.Float((float)v);
            return v.ToString();
        }

        public static object GetStaticField(string owner, string name)
        {
            switch (owner + "." + name)
            {
                case "java/lang/Math.PI": return Math.PI;
                case "java/lang/Math.E": return Math.E;
                case "java/lang/Character.MIN_VALUE": return 0;
                case "java/lang/Character.MAX_VALUE": return 65535;
                case "java/lang/Byte.MIN_VALUE": return -128;
                case "java/lang/Byte.MAX_VALUE": return 127;
                case "java/lang/Short.MIN_VALUE": return -32768;
                case "java/lang/Short.MAX_VALUE": return 32767;
                case "java/lang/Integer.MAX_VALUE": return int.MaxValue;
                case "java/lang/Integer.MIN_VALUE": return int.MinValue;
                case "java/lang/Long.MAX_VALUE": return long.MaxValue;
                case "java/lang/Long.MIN_VALUE": return long.MinValue;
                case "java/lang/Float.MAX_VALUE": return float.MaxValue;
                case "java/lang/Float.MIN_VALUE": return float.MinValue;
                case "java/lang/Double.MAX_VALUE": return double.MaxValue;
                case "java/lang/Double.MIN_VALUE": return double.MinValue;
                case "java/lang/Boolean.TRUE": return BooleanTrue;
                case "java/lang/Boolean.FALSE": return BooleanFalse;
                case "java/lang/System.out": return StandardOut;
                case "java/lang/System.err": return StandardOut;
                default: return Unhandled;
            }
        }

        // `new` of a library class. Interpreted classes extending a library superclass are handled
        // by InitLibrarySuper instead; this is for directly constructed library objects.
        public static object New(Vm vm, string cls, string desc, object[] a)
        {
            switch (cls)
            {
                case "java/util/Vector":
                    return new JVector();
                case "java/util/Random":
                {
                    var r = new JRandom();
                    if (desc == "(J)V") r.Rnd = new Random((int)J(a[0]));
                    return r;
                }
                case "java/util/Hashtable":
                    return new JHashtable();
                case "java/lang/StringBuffer":
                {
                    var sb = new JStringBuilder();
                    if (a.Length > 0 && a[0] is string) sb.Sb.Append((string)a[0]);
                    return sb;
                }
                case "java/lang/Integer":
                    return new JInteger(a.Length > 0 ? I(a[0]) : 0);
                case "java/lang/Character":
                    return new JBoxed("Character", a.Length > 0 ? (int)C(a[0]) : 0);
                case "java/lang/Byte":
                    return new JBoxed("Byte", desc == "(Ljava/lang/String;)V" ? RangeCheck("Byte", JavaFormat.ParseInt((string)a[0], 10), -128, 127) : (sbyte)I(a[0]));
                case "java/lang/Short":
                    return new JBoxed("Short", desc == "(Ljava/lang/String;)V" ? RangeCheck("Short", JavaFormat.ParseInt((string)a[0], 10), -32768, 32767) : (short)I(a[0]));
                case "java/lang/Long":
                    return J(a[0]);
                case "java/lang/Double":
                    return D(a[0]);
                case "java/lang/Float":
                    return (float)D(a[0]);
                case "java/lang/Boolean":
                    return new JBoxed("Boolean", Bool(BoolArg(a[0])));
                case "java/lang/Thread":
                {
                    var t = new JThread(vm);
                    if (a.Length > 0) t.SetTarget(a[0]);
                    return t;
                }
                case "java/lang/Object":
                    return new object();
                case "java/lang/String":
                    return NewString(a, desc);
                default:
                    return JavaCollections.New(cls, desc, a);
            }
        }

        // new String(...) constructors: char arrays with optional offset and count, byte arrays decoded as UTF-8.
        private static string NewString(object[] a, string desc)
        {
            if (a.Length == 0) return "";
            var chars = a[0] as char[];
            var bytes = a[0] as byte[];
            if (chars != null)
            {
                int off = a.Length >= 3 ? I(a[1]) : 0;
                int count = a.Length >= 3 ? I(a[2]) : chars.Length;
                if (off < 0 || count < 0 || off > chars.Length - count) throw new HostJavaException("java/lang/StringIndexOutOfBoundsException", "offset " + off + ", count " + count);
                return new string(chars, off, count);
            }
            if (bytes != null)
            {
                int off = a.Length >= 3 ? I(a[1]) : 0;
                int count = a.Length >= 3 ? I(a[2]) : bytes.Length;
                return new UTF8Encoding(false, false).GetString(bytes, off, count);
            }
            if (a[0] is string) return (string)a[0];
            return Str(a[0]);
        }

        public static void InitSuper(Vm vm, JObject jo, string owner, string desc, object[] a)
        {
            if (owner == "java/lang/Thread")
            {
                var t = new JThread(vm);
                t.SetSelf(jo);
                if (a.Length > 0) t.SetTarget(a[0]);
                jo.Host = t;
            }
        }

        // Boolean(boolean) takes an int here; Boolean(String) is true only for "true", ignoring case.
        private static bool BoolArg(object o)
        {
            var s = o as string;
            if (s != null || o == null && false) return s != null && s.ToLowerInvariant() == "true";
            return Z(o);
        }

        public static bool TryInvokeStatic(string owner, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (owner)
            {
                case "java/lang/Math": return MathCall(name, desc, a, out result);
                case "java/lang/Byte": return SmallCall("Byte", name, desc, a, out result);
                case "java/lang/Short": return SmallCall("Short", name, desc, a, out result);
                case "java/lang/Integer": return IntegerCall(name, desc, a, out result);
                case "java/lang/Long": return LongCall(name, desc, a, out result);
                case "java/lang/Double": return DoubleCall(name, desc, a, out result);
                case "java/lang/Float": return FloatCall(name, desc, a, out result);
                case "java/lang/Boolean":
                    if (name == "valueOf" && (desc == "(Z)Ljava/lang/Boolean;" || desc == "(Ljava/lang/String;)Ljava/lang/Boolean;"))
                    { result = BoolArg(a[0]) ? BooleanTrue : BooleanFalse; return true; }
                    if (name == "parseBoolean" && desc == "(Ljava/lang/String;)Z") { result = Bool(a[0] != null && ((string)a[0]).ToLowerInvariant() == "true"); return true; }
                    if (name == "toString" && desc == "(Z)Ljava/lang/String;") { result = Z(a[0]) ? "true" : "false"; return true; }
                    return false;
                case "java/lang/Character": return CharacterCall(name, desc, a, out result);
                case "java/lang/String": return StringStaticCall(name, desc, a, out result);
                case "java/lang/System": return SystemCall(name, desc, a, out result);
                case "java/lang/Runtime":
                    if (name == "getRuntime" && desc == "()Ljava/lang/Runtime;") { result = RuntimeInstance; return true; }
                    return false;
                case "java/lang/Thread":
                    if (name == "currentThread" && desc == "()Ljava/lang/Thread;") { result = new JThread(null); return true; }
                    if (name == "sleep" && desc == "(J)V") { JThread.Sleep(J(a[0])); return true; }
                    if (name == "yield" && desc == "()V") { return true; }
                    if (name == "interrupted" && desc == "()Z") { result = 0; return true; }
                    return false;
                case "javax/microedition/rms/RecordStore": return RmsCall(name, desc, a, out result);
                case "javax/microedition/media/Manager": return MediaManagerCall(name, desc, a, out result);
                case "javax/microedition/io/Connector": return ConnectorCall(name, desc, a, out result);
                default: return false;
            }
        }

        private static bool MathCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            string d = desc.Substring(1, desc.IndexOf(')') - 1);
            switch (name)
            {
                case "abs":
                    switch (d)
                    {
                        case "I": result = I(a[0]) < 0 ? unchecked(-I(a[0])) : I(a[0]); break; // Java wraps MIN_VALUE
                        case "J": result = J(a[0]) < 0 ? unchecked(-J(a[0])) : J(a[0]); break;
                        case "F": result = Math.Abs((float)a[0]); break;
                        case "D": result = Math.Abs(D(a[0])); break;
                        default: return false;
                    }
                    return true;
                case "min":
                case "max":
                    switch (d)
                    {
                        case "II": result = name == "min" ? Math.Min(I(a[0]), I(a[1])) : Math.Max(I(a[0]), I(a[1])); break;
                        case "JJ": result = name == "min" ? Math.Min(J(a[0]), J(a[1])) : Math.Max(J(a[0]), J(a[1])); break;
                        case "FF": result = name == "min" ? Math.Min((float)a[0], (float)a[1]) : Math.Max((float)a[0], (float)a[1]); break;
                        case "DD": result = name == "min" ? Math.Min(D(a[0]), D(a[1])) : Math.Max(D(a[0]), D(a[1])); break;
                        default: return false;
                    }
                    return true;
                case "sqrt": result = Math.Sqrt(D(a[0])); return true;
                case "sin": result = Math.Sin(D(a[0])); return true;
                case "cos": result = Math.Cos(D(a[0])); return true;
                case "tan": result = Math.Tan(D(a[0])); return true;
                case "asin": result = Math.Asin(D(a[0])); return true;
                case "acos": result = Math.Acos(D(a[0])); return true;
                case "atan": result = Math.Atan(D(a[0])); return true;
                case "atan2": result = Math.Atan2(D(a[0]), D(a[1])); return true;
                case "pow": result = Math.Pow(D(a[0]), D(a[1])); return true;
                case "log": result = Math.Log(D(a[0])); return true;
                case "exp": result = Math.Exp(D(a[0])); return true;
                case "random": result = RandomShim.NextDouble(); return true;
                case "floor": result = Math.Floor(D(a[0])); return true;
                case "ceil": result = Math.Ceiling(D(a[0])); return true;
                case "round":
                    result = d == "F" ? (object)(int)Math.Floor(D(a[0]) + 0.5) : (object)(long)Math.Floor(D(a[0]) + 0.5);
                    return true;
                case "toRadians": result = D(a[0]) * Math.PI / 180.0; return true;
                case "toDegrees": result = D(a[0]) * 180.0 / Math.PI; return true;
                default: return false;
            }
        }

        private static readonly Random RandomShim = new Random();

        // Byte/Short parsing and range checks, with the JDK message for out-of-range values.
        private static int RangeCheck(string kind, int v, int min, int max)
        {
            if (v < min || v > max) throw new HostJavaException("java/lang/NumberFormatException", "Value out of range. Value:\"" + v + "\" Radix:10");
            return v;
        }

        private static bool SmallCall(string kind, string name, string desc, object[] a, out object result)
        {
            result = null;
            int min = kind == "Byte" ? -128 : -32768, max = kind == "Byte" ? 127 : 32767;
            string cls = "java/lang/" + kind;
            switch (name + desc)
            {
                case "parseByte(Ljava/lang/String;)B":
                case "parseShort(Ljava/lang/String;)S":
                    result = RangeCheck(kind, JavaFormat.ParseInt((string)a[0], 10), min, max); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/Byte;":
                case "valueOf(Ljava/lang/String;)Ljava/lang/Short;":
                    result = new JBoxed(kind, RangeCheck(kind, JavaFormat.ParseInt((string)a[0], 10), min, max)); return true;
                case "valueOf(B)Ljava/lang/Byte;":
                case "valueOf(S)Ljava/lang/Short;":
                    result = new JBoxed(kind, I(a[0])); return true;
                case "toString(B)Ljava/lang/String;":
                case "toString(S)Ljava/lang/String;":
                    result = I(a[0]).ToString(); return true;
                default: return false;
            }
        }

        // Integer.toString(v, radix): signed digits in any radix 2..36 (anything else means 10, as in Java).
        internal static string Radix(long v, int radix)
        {
            if (radix < 2 || radix > 36) radix = 10;
            if (v == 0) return "0";
            bool neg = v < 0;
            var sb = new System.Text.StringBuilder();
            ulong u = neg ? (ulong)(-(v + 1)) + 1UL : (ulong)v;
            while (u > 0)
            {
                int d = (int)(u % (ulong)radix);
                sb.Insert(0, (char)(d < 10 ? '0' + d : 'a' + d - 10));
                u /= (ulong)radix;
            }
            if (neg) sb.Insert(0, '-');
            return sb.ToString();
        }

        private static bool IntegerCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "parseInt(Ljava/lang/String;)I": result = JavaFormat.ParseInt((string)a[0], 10); return true;
                case "parseInt(Ljava/lang/String;I)I": result = JavaFormat.ParseInt((string)a[0], I(a[1])); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/Integer;": result = new JInteger(JavaFormat.ParseInt((string)a[0], 10)); return true;
                case "valueOf(I)Ljava/lang/Integer;": result = new JInteger(I(a[0])); return true;
                case "toString(I)Ljava/lang/String;": result = I(a[0]).ToString(); return true;
                case "toString(II)Ljava/lang/String;": result = Radix(I(a[0]), I(a[1])); return true;
                case "toBinaryString(I)Ljava/lang/String;": result = Convert.ToString(I(a[0]), 2); return true;
                case "toHexString(I)Ljava/lang/String;": result = Convert.ToString(I(a[0]), 16); return true;
                case "toOctalString(I)Ljava/lang/String;": result = Convert.ToString(I(a[0]), 8); return true;
                default: return false;
            }
        }

        private static bool LongCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "parseLong(Ljava/lang/String;)J": result = JavaFormat.ParseLong((string)a[0], 10); return true;
                case "parseLong(Ljava/lang/String;I)J": result = JavaFormat.ParseLong((string)a[0], I(a[1])); return true;
                case "valueOf(J)Ljava/lang/Long;": result = J(a[0]); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/Long;": result = long.Parse((string)a[0]); return true;
                case "toString(J)Ljava/lang/String;": result = J(a[0]).ToString(); return true;
                default: return false;
            }
        }

        private static bool DoubleCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "parseDouble(Ljava/lang/String;)D": result = double.Parse((string)a[0]); return true;
                case "valueOf(D)Ljava/lang/Double;": result = D(a[0]); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/Double;": result = double.Parse((string)a[0]); return true;
                case "toString(D)Ljava/lang/String;": result = JavaFormat.Double(D(a[0])); return true;
                case "isNaN(D)Z": result = Bool(double.IsNaN(D(a[0]))); return true;
                default: return false;
            }
        }

        private static bool FloatCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "parseFloat(Ljava/lang/String;)F": result = float.Parse((string)a[0]); return true;
                case "valueOf(F)Ljava/lang/Float;": result = (float)D(a[0]); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/Float;": result = float.Parse((string)a[0]); return true;
                case "toString(F)Ljava/lang/String;": result = JavaFormat.Float((float)D(a[0])); return true;
                case "isNaN(F)Z": result = Bool(float.IsNaN((float)D(a[0]))); return true;
                default: return false;
            }
        }

        private static bool CharacterCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            char ch = C(a[0]);
            switch (name)
            {
                case "valueOf": result = new JBoxed("Character", ch); return true;
                case "toString": result = ch.ToString(); return true;
                case "isLetterOrDigit": result = Bool(char.IsLetterOrDigit(ch)); return true;
                case "isDigit": result = Bool(ch >= '0' && ch <= '9'); return true;
                case "isLetter": result = Bool(char.IsLetter(ch)); return true;
                case "isWhitespace": result = Bool(char.IsWhiteSpace(ch)); return true;
                case "isUpperCase": result = Bool(char.IsUpper(ch)); return true;
                case "isLowerCase": result = Bool(char.IsLower(ch)); return true;
                case "toUpperCase": result = (int)char.ToUpperInvariant(ch); return true;
                case "toLowerCase": result = (int)char.ToLowerInvariant(ch); return true;
                case "digit":
                    {
                        int v = ch >= '0' && ch <= '9' ? ch - '0' : (ch >= 'a' && ch <= 'z') ? ch - 'a' + 10 : (ch >= 'A' && ch <= 'Z') ? ch - 'A' + 10 : -1;
                        result = v >= 0 && v < I(a[1]) ? v : -1;
                        return true;
                    }
                case "forDigit":
                    {
                        int d = I(a[0]), radix = I(a[1]);
                        result = d < 0 || d >= radix || radix < 2 || radix > 36 ? 0 : (d < 10 ? '0' + d : 'a' + d - 10);
                        return true;
                    }
                default: return false;
            }
        }

        private static bool SystemCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "currentTimeMillis()J": result = DateTime.UtcNow.Ticks / 10000L; return true;
                case "nanoTime()J": result = DateTime.UtcNow.Ticks * 100L; return true;
                case "gc()V": return true;
                case "exit(I)V": return true;
                case "getProperty(Ljava/lang/String;)Ljava/lang/String;":
                {
                    string key = a.Length > 0 ? (string)a[0] : null;
                    switch (key)
                    {
                        case "microedition.platform": result = "Lumia_J2ME"; return true;
                        case "microedition.configuration": result = "CLDC-1.1"; return true;
                        case "microedition.profiles": result = "MIDP-2.1"; return true;
                        case "microedition.encoding": result = "UTF-8"; return true;
                        case "microedition.locale": result = "en-US"; return true;
                        case "java.version": result = "1.8.0"; return true;
                        default: return true; // null, like an unknown property
                    }
                }
                default: return false;
            }
        }

        private static bool RmsCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "openRecordStore(Ljava/lang/String;Z)Ljavax/microedition/rms/RecordStore;":
                    result = Rms.Open((string)a[0], Z(a[1])); return true;
                case "openRecordStore(Ljava/lang/String;ZZ)Ljavax/microedition/rms/RecordStore;":
                    result = Rms.Open((string)a[0], Z(a[1])); return true;
                case "listRecordStores()[Ljava/lang/String;": result = Rms.List(); return true;
                case "deleteRecordStore(Ljava/lang/String;)V": Rms.Delete((string)a[0]); return true;
                default: return false;
            }
        }

        private static bool MediaManagerCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "playTone(III)V":
                    Manager.PlayTone(I(a[0]), I(a[1]), I(a[2]));
                    return true;
                case "createPlayer(Ljava/lang/String;)Ljavax/microedition/media/Player;":
                    result = Manager.CreatePlayer((string)a[0]);
                    return true;
                case "getSupportedContentTypes(Ljava/lang/String;)[Ljava/lang/String;":
                    result = new object[0];
                    return true;
                default:
                    return false;
            }
        }

        private static bool ConnectorCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "open(Ljava/lang/String;)Ljavax/microedition/io/Connection;":
                    result = Connector.Open((string)a[0]);
                    return true;
                case "open(Ljava/lang/String;I)Ljavax/microedition/io/Connection;":
                    result = Connector.Open((string)a[0], I(a[1]));
                    return true;
                case "open(Ljava/lang/String;IZ)Ljavax/microedition/io/Connection;":
                    result = Connector.Open((string)a[0], I(a[1]), Z(a[2]));
                    return true;
                case "openInputStream(Ljava/lang/String;)Ljava/io/InputStream;":
                    result = Connector.OpenInputStream((string)a[0]);
                    return true;
                case "openOutputStream(Ljava/lang/String;)Ljava/io/OutputStream;":
                    result = Connector.OpenOutputStream((string)a[0]);
                    return true;
                default:
                    return false;
            }
        }

        private static bool StringStaticCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "valueOf(Ljava/lang/Object;)Ljava/lang/String;": result = Str(a[0]); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/String;": result = (string)a[0] ?? "null"; return true;
                case "valueOf([C)Ljava/lang/String;": result = new string((char[])a[0]); return true;
                case "valueOf([CII)Ljava/lang/String;": result = new string((char[])a[0], I(a[1]), I(a[2])); return true;
                case "valueOf(D)Ljava/lang/String;": result = JavaFormat.Double(D(a[0])); return true;
                case "valueOf(F)Ljava/lang/String;": result = JavaFormat.Float((float)D(a[0])); return true;
                case "valueOf(I)Ljava/lang/String;": result = I(a[0]).ToString(); return true;
                case "valueOf(J)Ljava/lang/String;": result = J(a[0]).ToString(); return true;
                case "valueOf(C)Ljava/lang/String;": result = C(a[0]).ToString(); return true;
                case "valueOf(Z)Ljava/lang/String;": result = Z(a[0]) ? "true" : "false"; return true;
                case "copyValueOf([C)Ljava/lang/String;": result = new string((char[])a[0]); return true;
                default: return false;
            }
        }

        public static bool TryInvokeVirtual(object recv, string owner, string name, string desc, object[] a, out object result)
        {
            result = null;
            var en = recv as JRecordEnumeration;
            if (en != null)
            {
                switch (name + desc)
                {
                    case "hasNextElement()Z": result = Bool(en.HasNext()); return true;
                    case "nextRecordId()I": result = en.NextRecordId(); return true;
                    case "nextRecord()[B": result = en.NextRecord(); return true;
                    case "numRecords()I": result = en.NumRecords(); return true;
                    case "reset()V": en.Reset(); return true;
                    case "destroy()V": en.Destroy(); return true;
                    default: return false;
                }
            }
            var ps = recv as JPrintStream;
            if (ps != null)
            {
                string text = a.Length > 0 ? Str(a[0]) : "";
                switch (name)
                {
                    case "print": ps.Print(text); return true;
                    case "println": ps.Println(text); return true;
                    case "flush": return true;
                    default: return false;
                }
            }
            if (JavaCollections.TryInvoke(recv, name, desc, a, out result)) return true;
            var v = recv as JVector;
            if (v != null) return VectorCall(v, name, desc, a, out result);
            var r = recv as JRandom;
            if (r != null) return RandomCall(r, name, desc, a, out result);
            var h = recv as JHashtable;
            if (h != null) return HashtableCall(h, name, desc, a, out result);
            var t = recv as JThread;
            if (t != null)
            {
                switch (name + desc)
                {
                    case "start()V": t.Start(); return true;
                    case "run()V": return true;
                    case "isAlive()Z": result = t.IsAlive() ? 1 : 0; return true;
                    case "setPriority(I)V":
                    case "setDaemon(Z)V":
                    case "setName(Ljava/lang/String;)V": return true;
                    case "join()V": t.Join(); return true;
                    case "join(J)V": t.Join(); return true;
                    case "getName()Ljava/lang/String;": result = "Thread"; return true;
                    case "getPriority()I": result = 5; return true;
                    default: return false;
                }
            }
            var bx = recv as JBoxed;
            if (bx != null)
            {
                switch (name + desc)
                {
                    case "byteValue()B": result = (int)(sbyte)bx.Value; return true;
                    case "shortValue()S": case "intValue()I": result = (int)bx.Value; return true;
                    case "longValue()J": result = (long)bx.Value; return true;
                    case "doubleValue()D": result = (double)bx.Value; return true;
                    case "floatValue()F": result = (float)bx.Value; return true;
                    case "charValue()C": result = bx.Value; return true;
                    case "booleanValue()Z": result = bx.Value != 0 ? 1 : 0; return true;
                    case "toString()Ljava/lang/String;":
                        if (bx.Kind == "Boolean") result = bx.Value != 0 ? "true" : "false";
                        else if (bx.Kind == "Character") result = ((char)bx.Value).ToString();
                        else result = bx.Value.ToString();
                        return true;
                    case "hashCode()I":
                        if (bx.Kind == "Boolean") result = bx.Value != 0 ? 1231 : 1237;
                        else if (bx.Kind == "Character") result = bx.Value;
                        else result = bx.Value;
                        return true;
                    case "equals(Ljava/lang/Object;)Z":
                        var ob = a[0] as JBoxed;
                        result = Bool(ob != null && ob.Kind == bx.Kind && ob.Value == bx.Value); return true;
                    case "compareTo(Ljava/lang/Object;)I":
                        var cb = a[0] as JBoxed;
                        int cv = cb != null ? cb.Value : 0;
                        result = bx.Value < cv ? -1 : (bx.Value > cv ? 1 : 0);
                        return true;
                    default: return false;
                }
            }
            var i = recv as JInteger;
            if (i != null)
            {
                switch (name + desc)
                {
                    case "intValue()I": result = i.Value; return true;
                    case "longValue()J": result = (long)i.Value; return true;
                    case "doubleValue()D": result = (double)i.Value; return true;
                    case "floatValue()F": result = (float)i.Value; return true;
                    case "toString()Ljava/lang/String;": result = i.Value.ToString(); return true;
                    case "hashCode()I": result = i.Value; return true;
                    case "equals(Ljava/lang/Object;)Z":
                        var oi = a[0] as JInteger;
                        result = Bool(oi != null && oi.Value == i.Value); return true;
                    case "compareTo(Ljava/lang/Object;)I":
                    case "compareTo(Ljava/lang/Integer;)I":
                        var ci = a[0] as JInteger;
                        int civ = ci != null ? ci.Value : (a[0] is int ? (int)a[0] : 0);
                        result = i.Value < civ ? -1 : (i.Value > civ ? 1 : 0);
                        return true;
                    default: return false;
                }
            }
            // Long/Double/Float values are represented by their primitive C# counterparts.
            if (recv is long)
            {
                long l = (long)recv;
                var other = a.Length > 0 ? a[0] : null;
                switch (name + desc)
                {
                    case "longValue()J": result = l; return true;
                    case "intValue()I": result = (int)l; return true;
                    case "doubleValue()D": result = (double)l; return true;
                    case "floatValue()F": result = (float)l; return true;
                    case "toString()Ljava/lang/String;": result = l.ToString(); return true;
                    case "hashCode()I": result = (int)(l ^ (l >> 32)); return true;
                    case "equals(Ljava/lang/Object;)Z": result = Bool(other is long && (long)other == l); return true;
                    case "compareTo(Ljava/lang/Object;)I":
                    case "compareTo(Ljava/lang/Long;)I":
                    {
                        long o = other is long ? (long)other : 0L;
                        result = l < o ? -1 : (l > o ? 1 : 0); return true;
                    }
                    default: return false;
                }
            }
            if (recv is double)
            {
                double d = (double)recv;
                var other = a.Length > 0 ? a[0] : null;
                switch (name + desc)
                {
                    case "doubleValue()D": result = d; return true;
                    case "intValue()I": result = (int)d; return true;
                    case "longValue()J": result = (long)d; return true;
                    case "floatValue()F": result = (float)d; return true;
                    case "toString()Ljava/lang/String;": result = JavaFormat.Double(d); return true;
                    case "equals(Ljava/lang/Object;)Z": result = Bool(other is double && (double)other == d); return true;
                    default: return false;
                }
            }
            if (recv is float)
            {
                float f = (float)recv;
                var other = a.Length > 0 ? a[0] : null;
                switch (name + desc)
                {
                    case "floatValue()F": result = f; return true;
                    case "intValue()I": result = (int)f; return true;
                    case "doubleValue()D": result = (double)f; return true;
                    case "toString()Ljava/lang/String;": result = JavaFormat.Float(f); return true;
                    case "equals(Ljava/lang/Object;)Z": result = Bool(other is float && (float)other == f); return true;
                    default: return false;
                }
            }
            var runtime = recv as JRuntime;
            if (runtime != null)
            {
                switch (name + desc)
                {
                    case "freeMemory()J": result = (long)runtime.FreeMemory(); return true;
                    case "totalMemory()J": result = (long)runtime.TotalMemory(); return true;
                    case "maxMemory()J": result = (long)int.MaxValue; return true;
                    case "gc()V": return true;
                    default: return false;
                }
            }
            var rs = recv as JRecordStore;
            if (rs != null) return RecordStoreCall(rs, name, desc, a, out result);
            var player = recv as Player;
            if (player != null) return PlayerCall(player, name, desc, a, out result);
            var conn = recv as IConnection;
            if (conn != null) return ConnectionCall(conn, name, desc, a, out result);
            var stream = recv as System.IO.Stream;
            if (stream != null) return StreamCall(stream, name, desc, a, out result);
            var jt = recv as JThrowable;
            if (jt != null)
            {
                switch (name)
                {
                    case "getMessage": result = jt.Message; return true;
                    case "getLocalizedMessage": result = jt.Message; return true;
                    case "toString": result = jt.ClassName.Replace('/', '.') + (jt.Message != null ? ": " + jt.Message : ""); return true;
                    case "printStackTrace":
                    case "fillInStackTrace": result = recv; return true;
                    default: return false;
                }
            }
            var sb = recv as JStringBuilder;
            if (sb != null)
            {
                switch (name)
                {
                    case "append":
                        // Vector-like overloads are handled by the existing HostBridge.AppendTo.
                        return false; // HostBridge keeps ownership of StringBuilder
                    default: return false;
                }
            }
            return false;
        }

        private static bool VectorCall(JVector v, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "size()I": result = v.Items.Count; return true;
                case "isEmpty()Z": result = Bool(v.Items.Count == 0); return true;
                case "capacity()I": result = v.Items.Count; return true;
                case "addElement(Ljava/lang/Object;)V": v.Items.Add(a[0]); return true;
                case "add(Ljava/lang/Object;)Z": v.Items.Add(a[0]); result = 1; return true;
                case "elementAt(I)Ljava/lang/Object;":
                case "get(I)Ljava/lang/Object;": result = v.Items[I(a[0])]; return true;
                case "firstElement()Ljava/lang/Object;": result = v.Items[0]; return true;
                case "lastElement()Ljava/lang/Object;": result = v.Items[v.Items.Count - 1]; return true;
                case "set(ILjava/lang/Object;)Ljava/lang/Object;":
                    result = v.Items[I(a[0])]; v.Items[I(a[0])] = a[1]; return true;
                case "add(ILjava/lang/Object;)V": v.Items.Insert(I(a[0]), a[1]); return true;
                case "remove(I)Ljava/lang/Object;":
                    result = v.Items[I(a[0])]; v.Items.RemoveAt(I(a[0])); return true;
                case "removeElementAt(I)V": v.Items.RemoveAt(I(a[0])); return true;
                case "removeAllElements()V":
                case "clear()V": v.Items.Clear(); return true;
                case "contains(Ljava/lang/Object;)Z": result = Bool(v.Items.Contains(a[0])); return true;
                case "indexOf(Ljava/lang/Object;)I": result = v.Items.IndexOf(a[0]); return true;
                case "lastIndexOf(Ljava/lang/Object;)I": result = v.Items.LastIndexOf(a[0]); return true;
                case "removeElement(Ljava/lang/Object;)Z": result = Bool(v.Items.Remove(a[0])); return true;
                case "setSize(I)V":
                {
                    int n = I(a[0]);
                    while (v.Items.Count < n) v.Items.Add(null);
                    while (v.Items.Count > n) v.Items.RemoveAt(v.Items.Count - 1);
                    return true;
                }
                case "ensureCapacity(I)V": return true;
                case "clone()Ljava/lang/Object;":
                    var copy = new JVector(); copy.Items.AddRange(v.Items); result = copy; return true;
                case "toString()Ljava/lang/String;":
                {
                    var sb = new StringBuilder("[");
                    for (int i = 0; i < v.Items.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(Str(v.Items[i])); }
                    result = sb.Append(']').ToString(); return true;
                }
                default: return false;
            }
        }

        private static bool RandomCall(JRandom r, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "nextInt()I": result = r.Rnd.Next(); return true;
                case "nextInt(I)I": result = r.Rnd.Next(I(a[0])); return true;
                case "nextLong()J": result = ((long)r.Rnd.Next() << 32) | (uint)r.Rnd.Next(); return true;
                case "nextDouble()D": result = r.Rnd.NextDouble(); return true;
                case "nextFloat()F": result = (float)r.Rnd.NextDouble(); return true;
                case "nextBoolean()Z": result = Bool(r.Rnd.Next(2) == 0); return true;
                case "setSeed(J)V": r.Rnd = new Random((int)J(a[0])); return true;
                case "nextBytes([B)V":
                {
                    var bytes = (byte[])a[0];
                    r.Rnd.NextBytes(bytes); return true;
                }
                default: return false;
            }
        }

        private static bool HashtableCall(JHashtable h, string name, string desc, object[] a, out object result)
        {
            result = null;
            string k = Str(a[0]);
            switch (name + desc)
            {
                case "put(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;":
                    result = h.Entries.ContainsKey(k) ? h.Entries[k] : null;
                    h.Entries[k] = a[1]; return true;
                case "get(Ljava/lang/Object;)Ljava/lang/Object;":
                    object v; result = h.Entries.TryGetValue(k, out v) ? v : null; return true;
                case "remove(Ljava/lang/Object;)Ljava/lang/Object;":
                    result = h.Entries.ContainsKey(k) ? h.Entries[k] : null;
                    h.Entries.Remove(k); return true;
                case "containsKey(Ljava/lang/Object;)Z": result = Bool(h.Entries.ContainsKey(k)); return true;
                case "size()I": result = h.Entries.Count; return true;
                case "isEmpty()Z": result = Bool(h.Entries.Count == 0); return true;
                case "clear()V": h.Entries.Clear(); return true;
                default: return false;
            }
        }

        private static bool PlayerCall(Player p, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "realize()V": p.Realize(); return true;
                case "prefetch()V": p.Prefetch(); return true;
                case "start()V": p.Start(); return true;
                case "stop()V": p.Stop(); return true;
                case "close()V": p.Close(); return true;
                case "getState()I": result = p.State; return true;
                case "setLoopCount(I)V": p.SetLoopCount(I(a[0])); return true;
                case "setMediaTime(J)J": result = p.SetMediaTime(J(a[0])); return true;
                case "getMediaTime()J": result = p.GetMediaTime(); return true;
                case "getDuration()J": result = p.GetDuration(); return true;
                case "getContentType()Ljava/lang/String;": result = p.ContentType; return true;
                default: return false;
            }
        }

        private static bool ConnectionCall(IConnection conn, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "close()V": conn.Close(); return true;
                case "openInputStream()Ljava/io/InputStream;":
                {
                    var inp = conn as IInputConnection;
                    if (inp == null) return false;
                    result = inp.OpenInputStream();
                    return true;
                }
                case "openOutputStream()Ljava/io/OutputStream;":
                {
                    var outp = conn as IOutputConnection;
                    if (outp == null) return false;
                    result = outp.OpenOutputStream();
                    return true;
                }
                default: return false;
            }
        }

        private static bool StreamCall(System.IO.Stream s, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "read()I": result = s.ReadByte(); return true;
                case "read([B)I": result = s.Read((byte[])a[0], 0, ((byte[])a[0]).Length); return true;
                case "read([BII)I": result = s.Read((byte[])a[0], I(a[1]), I(a[2])); return true;
                case "write(I)V": s.WriteByte(unchecked((byte)I(a[0]))); return true;
                case "write([B)V": s.Write((byte[])a[0], 0, ((byte[])a[0]).Length); return true;
                case "write([BII)V": s.Write((byte[])a[0], I(a[1]), I(a[2])); return true;
                case "close()V": s.Dispose(); return true;
                default: return false;
            }
        }

        private static bool RecordStoreCall(JRecordStore rs, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "addRecord([BII)I": result = rs.AddRecord((byte[])a[0], I(a[1]), I(a[2])); return true;
                case "getRecord(I)[B": result = rs.GetRecord(I(a[0])); return true;
                case "setRecord(I[BII)V": rs.SetRecord(I(a[0]), (byte[])a[1], I(a[2]), I(a[3])); return true;
                case "deleteRecord(I)V": rs.DeleteRecord(I(a[0])); return true;
                case "getNumRecords()I": result = rs.GetNumRecords(); return true;
                case "getRecordSize(I)I": result = rs.GetRecordSize(I(a[0])); return true;
                case "getNextRecordID()I": result = rs.GetNextRecordID(); return true;
                case "getSize()I": result = rs.GetSize(); return true;
                case "getSizeAvailable()I": result = rs.GetSizeAvailable(); return true;
                case "getName()Ljava/lang/String;": result = rs.Name; return true;
                case "closeRecordStore()V": rs.CloseRecordStore(); return true;
                case "enumerateRecords(Ljavax/microedition/rms/RecordFilter;Ljavax/microedition/rms/RecordComparator;Z)Ljavax/microedition/rms/RecordEnumeration;":
                    result = new JRecordEnumeration(Vm.Current, rs, a[0], a[1], Z(a[2])); return true;
                default: return false;
            }
        }

        // Extra String instance methods not covered by HostBridge.
        public static bool TryString(string s, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "equalsIgnoreCase(Ljava/lang/String;)Z": result = Bool(s.Equals((string)a[0], StringComparison.OrdinalIgnoreCase)); return true;
                case "compareTo(Ljava/lang/String;)I": result = JavaFormat.CompareTo(s, (string)a[0]); return true;
                case "compareToIgnoreCase(Ljava/lang/String;)I": result = JavaFormat.CompareTo(JavaFormat.FoldCase(s), JavaFormat.FoldCase((string)a[0])); return true;
                case "indexOf(I)I": result = s.IndexOf(C(a[0])); return true;
                case "indexOf(II)I": result = s.IndexOf(C(a[0]), I(a[1])); return true;
                case "indexOf(Ljava/lang/String;)I": result = s.IndexOf((string)a[0], StringComparison.Ordinal); return true;
                case "indexOf(Ljava/lang/String;I)I": result = s.IndexOf((string)a[0], I(a[1]), StringComparison.Ordinal); return true;
                case "lastIndexOf(I)I": result = s.LastIndexOf(C(a[0])); return true;
                case "lastIndexOf(II)I": result = s.LastIndexOf(C(a[0]), I(a[1])); return true;
                case "getChars(II[CI)V":
                    s.CopyTo(I(a[0]), (char[])a[2], I(a[3]), I(a[1]) - I(a[0]));
                    return true;
                case "lastIndexOf(Ljava/lang/String;)I": result = s.LastIndexOf((string)a[0], StringComparison.Ordinal); return true;
                case "substring(I)Ljava/lang/String;": result = s.Substring(I(a[0])); return true;
                case "substring(II)Ljava/lang/String;": result = s.Substring(I(a[0]), I(a[1]) - I(a[0])); return true;
                case "startsWith(Ljava/lang/String;I)Z":
                    {
                        string p = (string)a[0];
                        int off = I(a[1]);
                        result = Bool(off >= 0 && off + p.Length <= s.Length && string.CompareOrdinal(s, off, p, 0, p.Length) == 0);
                        return true;
                    }
                case "startsWith(Ljava/lang/String;)Z": result = Bool(s.StartsWith((string)a[0], StringComparison.Ordinal)); return true;
                case "endsWith(Ljava/lang/String;)Z": result = Bool(s.EndsWith((string)a[0], StringComparison.Ordinal)); return true;
                case "trim()Ljava/lang/String;": result = s.Trim(); return true;
                case "toUpperCase()Ljava/lang/String;": result = s.ToUpperInvariant(); return true;
                case "toLowerCase()Ljava/lang/String;": result = s.ToLowerInvariant(); return true;
                case "replace(CC)Ljava/lang/String;": result = s.Replace(C(a[0]), C(a[1])); return true;
                case "concat(Ljava/lang/String;)Ljava/lang/String;": result = s + (string)a[0]; return true;
                case "contains(Ljava/lang/CharSequence;)Z": result = Bool(s.IndexOf((string)a[0], StringComparison.Ordinal) >= 0); return true;
                case "isEmpty()Z": result = Bool(s.Length == 0); return true;
                case "intern()Ljava/lang/String;": result = s; return true;
                case "getBytes()[B": result = Encoding.UTF8.GetBytes(s); return true;
                case "getBytes(Ljava/lang/String;)[B": result = Encoding.UTF8.GetBytes(s); return true;
                default: return false;
            }
        }
    }
}
