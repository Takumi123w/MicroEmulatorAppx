// Hand-written subset of the Java class library used by MIDlets. The Android reference runtime
// reaches these classes through reflection; UWP has no host JVM, so each supported method is
// written out here. Unsupported calls throw a descriptive MissingMethodException.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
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

    public sealed class JDate
    {
        public long TimeMillis;
    }

    // java.lang.Byte and java.lang.Short objects: Kind is "Byte" or "Short", Value is the range-checked number.
    // java.io.PrintStream stand-in for System.out/System.err. Games and chatty apps call println
    // for debug output; routing it to the host console keeps those apps running.
    public sealed class JPrintStream
    {
        // UWP has no System.Console; Debug output shows in the debugger and the Visual Studio output window.
        public void Print(string s)
        {
            System.Diagnostics.Debug.Write(s);
            Libraries.Log(s ?? "null");
        }
        public void Println(string s)
        {
            System.Diagnostics.Debug.WriteLine(s);
            Libraries.LogLine(s ?? "null");
        }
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
        private object _target;
        private System.Threading.Tasks.Task _task;
        private string _name = "Thread";
        private int _priority = 5;
        private bool _daemon;
        private volatile bool _interrupted;
        [ThreadStatic] private static JThread _current;

        public JThread(Vm vm) { _vm = vm; }

        public static JThread Current()
        {
            if (_current == null) _current = new JThread(Vm.Current) { _name = "main" };
            return _current;
        }

        public string Name { get { return _name; } set { _name = value ?? "Thread"; } }
        public int Priority { get { return _priority; } set { _priority = value; } }
        public bool Daemon { get { return _daemon; } set { _daemon = value; } }
        public void Interrupt() { _interrupted = true; }
        public bool IsInterrupted() { return _interrupted; }
        public static bool ClearInterrupted()
        {
            var t = Current();
            bool r = t._interrupted;
            t._interrupted = false;
            return r;
        }

        public void SetSelf(JObject self) { _self = self; }
        public void SetTarget(object target) { _target = target; }

        public bool IsAlive() { return _task != null && !_task.IsCompleted; }
        public void Join() { Join(0); }
        public void Join(long ms)
        {
            if (_task == null) return;
            Vm.ReleaseGilWhileBlocked();
            try
            {
                if (ms <= 0) _task.Wait();
                else _task.Wait((int)Math.Min(ms, int.MaxValue));
            }
            finally { Vm.ReacquireGilAfterBlocking(); }
        }

        public void Start()
        {
            object target = _target ?? (object)_self;
            if (target == null) return;
            string owner = target is JObject ? ((JObject)target).Cls.Name : "java/lang/Runnable";
            Vm.Log("[Thread] Start " + _name + " -> " + owner + ".run()");
            // UWP has no System.Threading.Thread, so the MIDlet thread runs on the thread pool.
            _task = System.Threading.Tasks.Task.Run(() =>
            {
                _current = this;
                try
                {
                    if (!_vm.Stopped)
                        _vm.InvokeVirtualInternal(182, target, owner, "run", "()V", new object[0]);
                }
                catch (VmStoppedException)
                {
                }
                catch (Exception e)
                {
                    System.Diagnostics.Debug.WriteLine("MIDlet thread stopped: " + e.Message);
                    Libraries.LogLine("MIDlet thread stopped: " + e);
                }
                finally
                {
                    Vm.Log("[Thread] Exit " + _name + " (" + owner + ")");
                }
            });
        }

        // Thread.sleep: the interpreter lock is free while this thread waits.
        public static void Sleep(long ms)
        {
            JThread cur = _current;
            Vm ownerVm = cur != null ? cur._vm : Vm.Current;
            if (ownerVm != null && ownerVm.Stopped) throw new VmStoppedException();
            Vm.ReleaseGilWhileBlocked();
            try
            {
                long remaining = Math.Max(0, Math.Min(ms, int.MaxValue));
                while (remaining > 0)
                {
                    if (ownerVm != null && ownerVm.Stopped) throw new VmStoppedException();
                    int slice = (int)Math.Min(remaining, 100L);
                    System.Threading.Tasks.Task.Delay(slice).Wait();
                    remaining -= slice;
                }
                if (ownerVm != null && ownerVm.Stopped) throw new VmStoppedException();
            }
            finally
            {
                Vm.ReacquireGilAfterBlocking();
            }
        }
    }

    internal static class Libraries
    {
        internal static void Log(string s)
        {
            var sink = Vm.LogSink;
            if (sink != null && s != null) sink(s);
        }

        internal static void LogLine(string s)
        {
            Log((s ?? "") + "\n");
        }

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
            if (v is JStringBuilder) return ((JStringBuilder)v).Sb.ToString();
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
                case "java/lang/Character.SIZE": return 16;
                case "java/lang/Character.BYTES": return 2;
                case "java/lang/Byte.MIN_VALUE": return -128;
                case "java/lang/Byte.MAX_VALUE": return 127;
                case "java/lang/Byte.SIZE": return 8;
                case "java/lang/Byte.BYTES": return 1;
                case "java/lang/Short.MIN_VALUE": return -32768;
                case "java/lang/Short.MAX_VALUE": return 32767;
                case "java/lang/Short.SIZE": return 16;
                case "java/lang/Short.BYTES": return 2;
                case "java/lang/Integer.MAX_VALUE": return int.MaxValue;
                case "java/lang/Integer.MIN_VALUE": return int.MinValue;
                case "java/lang/Integer.SIZE": return 32;
                case "java/lang/Integer.BYTES": return 4;
                case "java/lang/Long.MAX_VALUE": return long.MaxValue;
                case "java/lang/Long.MIN_VALUE": return long.MinValue;
                case "java/lang/Long.SIZE": return 64;
                case "java/lang/Long.BYTES": return 8;
                case "java/lang/Float.MAX_VALUE": return float.MaxValue;
                case "java/lang/Float.MIN_VALUE": return float.MinValue;
                case "java/lang/Float.NaN": return float.NaN;
                case "java/lang/Float.POSITIVE_INFINITY": return float.PositiveInfinity;
                case "java/lang/Float.NEGATIVE_INFINITY": return float.NegativeInfinity;
                case "java/lang/Float.SIZE": return 32;
                case "java/lang/Float.BYTES": return 4;
                case "java/lang/Double.MAX_VALUE": return double.MaxValue;
                case "java/lang/Double.MIN_VALUE": return double.MinValue;
                case "java/lang/Double.NaN": return double.NaN;
                case "java/lang/Double.POSITIVE_INFINITY": return double.PositiveInfinity;
                case "java/lang/Double.NEGATIVE_INFINITY": return double.NegativeInfinity;
                case "java/lang/Double.SIZE": return 64;
                case "java/lang/Double.BYTES": return 8;
                case "java/lang/Boolean.TRUE": return BooleanTrue;
                case "java/lang/Boolean.FALSE": return BooleanFalse;
                case "java/lang/Integer.TYPE": return JClassObj.Of("int");
                case "java/lang/Long.TYPE": return JClassObj.Of("long");
                case "java/lang/Double.TYPE": return JClassObj.Of("double");
                case "java/lang/Float.TYPE": return JClassObj.Of("float");
                case "java/lang/Boolean.TYPE": return JClassObj.Of("boolean");
                case "java/lang/Byte.TYPE": return JClassObj.Of("byte");
                case "java/lang/Short.TYPE": return JClassObj.Of("short");
                case "java/lang/Character.TYPE": return JClassObj.Of("char");
                case "java/lang/Void.TYPE": return JClassObj.Of("void");
                case "java/lang/System.out": return StandardOut;
                case "java/lang/System.err": return StandardOut;
                default: return JavaUtil.GetStaticField(owner, name);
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
                case "java/util/Date":
                    return new JDate { TimeMillis = desc == "(J)V" ? J(a[0]) : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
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
                    if (a.Length > 0)
                    {
                        if (a[0] is string) t.Name = (string)a[0];
                        else t.SetTarget(a[0]);
                    }
                    if (a.Length > 1 && a[1] is string) t.Name = (string)a[1];
                    return t;
                }
                case "java/lang/Object":
                    return new object();
                case "java/lang/String":
                    return NewString(a, desc);
                case "com/nokia/mid/sound/Sound":
                    Vm.Log("[Media] NokiaSound(" + (a.Length >= 2 && a[0] is byte[] ? "bytes[" + ((byte[])a[0]).Length + "], type=" + a[1] : (a.Length >= 2 ? "freq=" + a[0] + ", dur=" + a[1] : "")) + ")");
                    if (a.Length >= 2 && a[0] is byte[]) return new NokiaSound((byte[])a[0], I(a[1]));
                    if (a.Length >= 2) return new NokiaSound(I(a[0]), J(a[1]));
                    return new NokiaSound(new byte[0], NokiaSound.FORMAT_TONE);
                default:
                    return JavaUtil.New(cls, desc, a) ?? JavaCollections.New(cls, desc, a);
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
                    if (name == "getBoolean" && desc == "(Ljava/lang/String;)Z") { result = 0; return true; }
                    if (name == "toString" && desc == "(Z)Ljava/lang/String;") { result = Z(a[0]) ? "true" : "false"; return true; }
                    if (name == "hashCode" && desc == "(Z)I") { result = Z(a[0]) ? 1231 : 1237; return true; }
                    if (name == "compare" && desc == "(ZZ)I") { int x = Z(a[0]) ? 1 : 0, y = Z(a[1]) ? 1 : 0; result = x - y; return true; }
                    if (name == "logicalAnd" && desc == "(ZZ)Z") { result = Bool(Z(a[0]) && Z(a[1])); return true; }
                    if (name == "logicalOr" && desc == "(ZZ)Z") { result = Bool(Z(a[0]) || Z(a[1])); return true; }
                    if (name == "logicalXor" && desc == "(ZZ)Z") { result = Bool(Z(a[0]) ^ Z(a[1])); return true; }
                    return false;
                case "java/lang/Character": return CharacterCall(name, desc, a, out result);
                case "java/lang/Class":
                    if (name == "forName" && desc == "(Ljava/lang/String;)Ljava/lang/Class;")
                    {
                        string cn = (string)a[0];
                        if (cn == null) throw new NullReferenceException("Class.forName");
                        string internalName = cn.Replace('.', '/');
                        var jc = Vm.Current != null ? Vm.Current.Classes.Get(internalName) : null;
                        if (jc != null)
                        {
                            Vm.Current.EnsureInit(jc);
                            result = JClassObj.Of(internalName, jc.IsInterface);
                            return true;
                        }
                        if (internalName.StartsWith("java/lang/", StringComparison.Ordinal) ||
                            internalName.StartsWith("java/util/", StringComparison.Ordinal) ||
                            internalName.StartsWith("java/io/", StringComparison.Ordinal) ||
                            internalName.StartsWith("javax/microedition/", StringComparison.Ordinal))
                        {
                            result = JClassObj.Of(internalName);
                            return true;
                        }
                        throw new HostJavaException("java/lang/ClassNotFoundException", cn);
                    }
                    return false;
                case "java/lang/String": return StringStaticCall(name, desc, a, out result);
                case "java/lang/System": return SystemCall(name, desc, a, out result);
                case "java/lang/Runtime":
                    if (name == "getRuntime" && desc == "()Ljava/lang/Runtime;") { result = RuntimeInstance; return true; }
                    return false;
                case "java/lang/Thread":
                    if (name == "currentThread" && desc == "()Ljava/lang/Thread;") { result = JThread.Current(); return true; }
                    if (name == "sleep" && desc == "(J)V") { JThread.Sleep(J(a[0])); return true; }
                    if (name == "sleep" && desc == "(JI)V") { JThread.Sleep(J(a[0]) + (I(a[1]) > 0 ? 1 : 0)); return true; }
                    if (name == "yield" && desc == "()V") { Vm.YieldThread(); return true; }
                    if (name == "interrupted" && desc == "()Z") { result = Bool(JThread.ClearInterrupted()); return true; }
                    if (name == "activeCount" && desc == "()I") { result = 1; return true; }
                    return false;
                case "javax/microedition/rms/RecordStore": return RmsCall(name, desc, a, out result);
                case "com/nokia/mid/ui/VirtualKeyboard":
                    // Nokia S40/Series 40 vendor API. The host draws its own on-screen keypad
                    // (VirtualKeypad.cs), so there is no native keypad to hide or show.
                    if (name == "hideOpenKeypadCommand" && desc == "(Z)V") { return true; }
                    return false;
                case "javax/microedition/media/Manager": return MediaManagerCall(name, desc, a, out result);
                case "com/nokia/mid/sound/Sound":
                    if (name == "getConcurrentSoundCount" && desc == "(I)I") { result = 8; return true; }
                    if (name == "getSupportedFormats" && desc == "()[I") { result = new int[] { NokiaSound.FORMAT_TONE, NokiaSound.FORMAT_WAV }; return true; }
                    return false;
                case "javax/microedition/io/Connector": return ConnectorCall(name, desc, a, out result);
                case "javax/microedition/io/file/FileSystemRegistry": return FileSystemRegistryCall(name, desc, a, out result);
                default: return JavaUtil.TryInvokeStatic(owner, name, desc, a, out result);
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
                case "log10": result = Math.Log10(D(a[0])); return true;
                case "cbrt": { double v = D(a[0]); result = v < 0 ? -Math.Pow(-v, 1.0 / 3.0) : Math.Pow(v, 1.0 / 3.0); return true; }
                case "sinh": result = Math.Sinh(D(a[0])); return true;
                case "cosh": result = Math.Cosh(D(a[0])); return true;
                case "tanh": result = Math.Tanh(D(a[0])); return true;
                case "rint": result = Math.Round(D(a[0])); return true;
                case "IEEEremainder": result = Math.IEEERemainder(D(a[0]), D(a[1])); return true;
                case "hypot": { double x = D(a[0]), y = D(a[1]); result = Math.Sqrt(x * x + y * y); return true; }
                case "signum":
                    if (d == "F") { float f = Vm.AsFloat(a[0]); result = float.IsNaN(f) || f == 0f ? f : (f > 0f ? 1f : -1f); }
                    else { double v = D(a[0]); result = double.IsNaN(v) || v == 0d ? v : (v > 0d ? 1d : -1d); }
                    return true;
                case "expm1": result = Math.Exp(D(a[0])) - 1.0; return true;
                case "log1p": result = Math.Log(1.0 + D(a[0])); return true;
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
                case "valueOf(Ljava/lang/String;I)Ljava/lang/Integer;": result = new JInteger(JavaFormat.ParseInt((string)a[0], I(a[1]))); return true;
                case "valueOf(I)Ljava/lang/Integer;": result = new JInteger(I(a[0])); return true;
                case "decode(Ljava/lang/String;)Ljava/lang/Integer;": result = new JInteger(DecodeInt((string)a[0])); return true;
                case "toString(I)Ljava/lang/String;": result = I(a[0]).ToString(); return true;
                case "toString(II)Ljava/lang/String;": result = Radix(I(a[0]), I(a[1])); return true;
                case "toBinaryString(I)Ljava/lang/String;": result = Convert.ToString(I(a[0]), 2); return true;
                case "toHexString(I)Ljava/lang/String;": result = Convert.ToString(I(a[0]), 16); return true;
                case "toOctalString(I)Ljava/lang/String;": result = Convert.ToString(I(a[0]), 8); return true;
                case "compare(II)I": { int x = I(a[0]), y = I(a[1]); result = x < y ? -1 : (x == y ? 0 : 1); return true; }
                case "signum(I)I": { int x = I(a[0]); result = x == 0 ? 0 : (x > 0 ? 1 : -1); return true; }
                case "hashCode(I)I": result = I(a[0]); return true;
                case "sum(II)I": result = unchecked(I(a[0]) + I(a[1])); return true;
                case "min(II)I": result = Math.Min(I(a[0]), I(a[1])); return true;
                case "max(II)I": result = Math.Max(I(a[0]), I(a[1])); return true;
                case "bitCount(I)I": result = BitCount32((uint)I(a[0])); return true;
                case "numberOfLeadingZeros(I)I": result = Nlz32((uint)I(a[0])); return true;
                case "numberOfTrailingZeros(I)I": result = Ntz32((uint)I(a[0])); return true;
                case "highestOneBit(I)I": { uint u = (uint)I(a[0]); result = u == 0 ? 0 : (int)(1u << (31 - Nlz32(u))); return true; }
                case "lowestOneBit(I)I": { int x = I(a[0]); result = x & -x; return true; }
                case "rotateLeft(II)I": { uint u = (uint)I(a[0]); int s = I(a[1]) & 31; result = (int)((u << s) | (u >> (32 - s))); return true; }
                case "rotateRight(II)I": { uint u = (uint)I(a[0]); int s = I(a[1]) & 31; result = (int)((u >> s) | (u << (32 - s))); return true; }
                case "reverseBytes(I)I": { uint u = (uint)I(a[0]); result = (int)(((u & 0xff) << 24) | ((u & 0xff00) << 8) | ((u & 0xff0000) >> 8) | (u >> 24)); return true; }
                case "reverse(I)I":
                {
                    uint u = (uint)I(a[0]), r = 0;
                    for (int k = 0; k < 32; k++) { r = (r << 1) | (u & 1); u >>= 1; }
                    result = (int)r;
                    return true;
                }
                default: return false;
            }
        }

        private static int DecodeInt(string s)
        {
            if (s == null || s.Length == 0) throw new HostJavaException("java/lang/NumberFormatException", "Zero length string");
            bool neg = false;
            int i = 0;
            if (s[0] == '-') { neg = true; i = 1; }
            else if (s[0] == '+') { i = 1; }
            int radix = 10;
            if (s.IndexOf("0x", i, StringComparison.OrdinalIgnoreCase) == i) { radix = 16; i += 2; }
            else if (i < s.Length && s[i] == '#') { radix = 16; i++; }
            else if (i + 1 < s.Length && s[i] == '0') { radix = 8; i++; }
            string num = (neg ? "-" : "") + s.Substring(i);
            return JavaFormat.ParseInt(num, radix);
        }

        private static int BitCount32(uint u) { int c = 0; while (u != 0) { u &= u - 1; c++; } return c; }
        private static int Nlz32(uint u) { if (u == 0) return 32; int n = 0; while ((u & 0x80000000u) == 0) { n++; u <<= 1; } return n; }
        private static int Ntz32(uint u) { if (u == 0) return 32; int n = 0; while ((u & 1u) == 0) { n++; u >>= 1; } return n; }

        private static bool LongCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "parseLong(Ljava/lang/String;)J": result = JavaFormat.ParseLong((string)a[0], 10); return true;
                case "parseLong(Ljava/lang/String;I)J": result = JavaFormat.ParseLong((string)a[0], I(a[1])); return true;
                case "valueOf(J)Ljava/lang/Long;": result = J(a[0]); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/Long;": result = JavaFormat.ParseLong((string)a[0], 10); return true;
                case "valueOf(Ljava/lang/String;I)Ljava/lang/Long;": result = JavaFormat.ParseLong((string)a[0], I(a[1])); return true;
                case "toString(J)Ljava/lang/String;": result = J(a[0]).ToString(); return true;
                case "toString(JI)Ljava/lang/String;": result = Radix(J(a[0]), I(a[1])); return true;
                case "toHexString(J)Ljava/lang/String;": result = Convert.ToString(J(a[0]), 16); return true;
                case "toBinaryString(J)Ljava/lang/String;": result = Convert.ToString(J(a[0]), 2); return true;
                case "toOctalString(J)Ljava/lang/String;": result = Convert.ToString(J(a[0]), 8); return true;
                case "compare(JJ)I": { long x = J(a[0]), y = J(a[1]); result = x < y ? -1 : (x == y ? 0 : 1); return true; }
                case "signum(J)I": { long x = J(a[0]); result = x == 0 ? 0 : (x > 0 ? 1 : -1); return true; }
                case "hashCode(J)I": { long x = J(a[0]); result = (int)(x ^ (x >> 32)); return true; }
                case "sum(JJ)J": result = unchecked(J(a[0]) + J(a[1])); return true;
                case "min(JJ)J": result = Math.Min(J(a[0]), J(a[1])); return true;
                case "max(JJ)J": result = Math.Max(J(a[0]), J(a[1])); return true;
                case "bitCount(J)I": { ulong u = (ulong)J(a[0]); int c = 0; while (u != 0) { u &= u - 1; c++; } result = c; return true; }
                case "numberOfLeadingZeros(J)I": { ulong u = (ulong)J(a[0]); if (u == 0) { result = 64; return true; } int n = 0; while ((u & 0x8000000000000000UL) == 0) { n++; u <<= 1; } result = n; return true; }
                case "numberOfTrailingZeros(J)I": { ulong u = (ulong)J(a[0]); if (u == 0) { result = 64; return true; } int n = 0; while ((u & 1UL) == 0) { n++; u >>= 1; } result = n; return true; }
                case "rotateLeft(JI)J": { ulong u = (ulong)J(a[0]); int s = I(a[1]) & 63; result = (long)((u << s) | (u >> (64 - s))); return true; }
                case "rotateRight(JI)J": { ulong u = (ulong)J(a[0]); int s = I(a[1]) & 63; result = (long)((u >> s) | (u << (64 - s))); return true; }
                case "reverseBytes(J)J":
                {
                    ulong u = (ulong)J(a[0]), r = 0;
                    for (int k = 0; k < 8; k++) { r = (r << 8) | (u & 0xffUL); u >>= 8; }
                    result = (long)r;
                    return true;
                }
                default: return false;
            }
        }

        private static double ParseJavaDouble(string s)
        {
            if (s == null) throw new NullReferenceException("parseDouble");
            string t = s.Trim();
            if (t == "NaN") return double.NaN;
            if (t == "Infinity" || t == "+Infinity") return double.PositiveInfinity;
            if (t == "-Infinity") return double.NegativeInfinity;
            return double.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static float ParseJavaFloat(string s)
        {
            if (s == null) throw new NullReferenceException("parseFloat");
            string t = s.Trim();
            if (t == "NaN") return float.NaN;
            if (t == "Infinity" || t == "+Infinity") return float.PositiveInfinity;
            if (t == "-Infinity") return float.NegativeInfinity;
            return float.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static bool DoubleCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "parseDouble(Ljava/lang/String;)D": result = ParseJavaDouble((string)a[0]); return true;
                case "valueOf(D)Ljava/lang/Double;": result = D(a[0]); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/Double;": result = ParseJavaDouble((string)a[0]); return true;
                case "toString(D)Ljava/lang/String;": result = JavaFormat.Double(D(a[0])); return true;
                case "isNaN(D)Z": result = Bool(double.IsNaN(D(a[0]))); return true;
                case "isInfinite(D)Z": result = Bool(double.IsInfinity(D(a[0]))); return true;
                case "isFinite(D)Z": { double v = D(a[0]); result = Bool(!double.IsNaN(v) && !double.IsInfinity(v)); return true; }
                case "doubleToLongBits(D)J":
                case "doubleToRawLongBits(D)J":
                    result = BitConverter.DoubleToInt64Bits(D(a[0])); return true;
                case "longBitsToDouble(J)D":
                    result = BitConverter.Int64BitsToDouble(J(a[0])); return true;
                case "compare(DD)I":
                {
                    double x = D(a[0]), y = D(a[1]);
                    if (double.IsNaN(x)) result = double.IsNaN(y) ? 0 : 1;
                    else if (double.IsNaN(y)) result = -1;
                    else result = x < y ? -1 : (x > y ? 1 : 0);
                    return true;
                }
                case "hashCode(D)I":
                {
                    long bits = BitConverter.DoubleToInt64Bits(D(a[0]));
                    result = (int)(bits ^ (bits >> 32));
                    return true;
                }
                default: return false;
            }
        }

        private static bool FloatCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "parseFloat(Ljava/lang/String;)F": result = ParseJavaFloat((string)a[0]); return true;
                case "valueOf(F)Ljava/lang/Float;": result = Vm.AsFloat(a[0]); return true;
                case "valueOf(Ljava/lang/String;)Ljava/lang/Float;": result = ParseJavaFloat((string)a[0]); return true;
                case "toString(F)Ljava/lang/String;": result = JavaFormat.Float(Vm.AsFloat(a[0])); return true;
                case "isNaN(F)Z": result = Bool(float.IsNaN(Vm.AsFloat(a[0]))); return true;
                case "isInfinite(F)Z": result = Bool(float.IsInfinity(Vm.AsFloat(a[0]))); return true;
                case "isFinite(F)Z": { float v = Vm.AsFloat(a[0]); result = Bool(!float.IsNaN(v) && !float.IsInfinity(v)); return true; }
                case "floatToIntBits(F)I":
                case "floatToRawIntBits(F)I":
                    result = BitConverter.ToInt32(BitConverter.GetBytes(Vm.AsFloat(a[0])), 0); return true;
                case "intBitsToFloat(I)F":
                    result = BitConverter.ToSingle(BitConverter.GetBytes(I(a[0])), 0); return true;
                case "compare(FF)I":
                {
                    float x = Vm.AsFloat(a[0]), y = Vm.AsFloat(a[1]);
                    if (float.IsNaN(x)) result = float.IsNaN(y) ? 0 : 1;
                    else if (float.IsNaN(y)) result = -1;
                    else result = x < y ? -1 : (x > y ? 1 : 0);
                    return true;
                }
                case "hashCode(F)I":
                    result = BitConverter.ToInt32(BitConverter.GetBytes(Vm.AsFloat(a[0])), 0); return true;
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
                case "isSpaceChar": result = Bool(char.IsWhiteSpace(ch)); return true;
                case "isJavaIdentifierStart": result = Bool(char.IsLetter(ch) || ch == '_' || ch == '$'); return true;
                case "isJavaIdentifierPart": result = Bool(char.IsLetterOrDigit(ch) || ch == '_' || ch == '$'); return true;
                case "isTitleCase": result = Bool(char.IsUpper(ch)); return true;
                case "toTitleCase": result = (int)char.ToUpperInvariant(ch); return true;
                case "getNumericValue":
                    {
                        int v = ch >= '0' && ch <= '9' ? ch - '0' : (ch >= 'a' && ch <= 'z') ? ch - 'a' + 10 : (ch >= 'A' && ch <= 'Z') ? ch - 'A' + 10 : -1;
                        result = v;
                        return true;
                    }
                case "isDefined": result = 1; return true;
                case "charCount": result = I(a[0]) >= 0x10000 ? 2 : 1; return true;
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
                case "identityHashCode(Ljava/lang/Object;)I":
                    result = a[0] == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a[0]);
                    return true;
                case "getProperty(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;":
                {
                    object prop;
                    SystemCall("getProperty", "(Ljava/lang/String;)Ljava/lang/String;", new object[] { a[0] }, out prop);
                    result = prop ?? a[1];
                    return true;
                }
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
                    Vm.Log("[RMS] openRecordStore(" + a[0] + ", create=" + Z(a[1]) + ")");
                    result = Rms.Open((string)a[0], Z(a[1])); return true;
                case "openRecordStore(Ljava/lang/String;ZZ)Ljavax/microedition/rms/RecordStore;":
                    Vm.Log("[RMS] openRecordStore(" + a[0] + ", create=" + Z(a[1]) + ")");
                    result = Rms.Open((string)a[0], Z(a[1])); return true;
                case "listRecordStores()[Ljava/lang/String;": result = Rms.List(); return true;
                case "deleteRecordStore(Ljava/lang/String;)V": Rms.Delete((string)a[0]); return true;
                default: return false;
            }
        }

        internal static byte[] ReadInputStream(object input)
        {
            if (input == null || input == System.IO.Stream.Null) return null;
            var s = input as System.IO.Stream;
            if (s != null)
            {
                try
                {
                    var ms = new System.IO.MemoryStream();
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
                catch { return null; }
            }

            var jo = input as JObject;
            var vm = Vm.Current;
            if (jo == null || vm == null) return null;
            try
            {
                var ms = new System.IO.MemoryStream();
                byte[] buf = new byte[4096];
                while (ms.Length < 64L * 1024 * 1024)
                {
                    object[] args = { buf, 0, buf.Length };
                    object r = vm.InvokeVirtualInternal(185, jo, "java/io/InputStream",
                        "read", "([BII)I", args);
                    int n = r is int ? (int)r : 0;
                    if (n <= 0) break;
                    ms.Write(buf, 0, n);
                }
                return ms.ToArray();
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Gameloft-style MIDlets often hand Manager.createPlayer() an interpreted
        // java.io.InputStream subclass (decrypting/buffered wrapper), not a host
        // Stream. Read either kind eagerly so the player has real bytes to decode.
        private static byte[] ReadPlayerInput(object input)
        {
            if (input == null || input == System.IO.Stream.Null) return null;
            var s = input as System.IO.Stream;
            if (s != null)
            {
                try
                {
                    if (s.CanSeek) s.Position = 0;
                    var ms = new System.IO.MemoryStream();
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
                catch { return null; }
            }

            var jo = input as JObject;
            var vm = Vm.Current;
            if (jo == null || vm == null) return null;
            try
            {
                var ms = new System.IO.MemoryStream();
                byte[] buf = new byte[4096];
                while (ms.Length < 64L * 1024 * 1024)
                {
                    object[] args = { buf, 0, buf.Length };
                    object r = vm.InvokeVirtualInternal(185, jo, "java/io/InputStream",
                        "read", "([BII)I", args);
                    int n = r is int ? (int)r : 0;
                    if (n <= 0) break;
                    ms.Write(buf, 0, n);
                }
                return ms.ToArray();
            }
            catch (Exception)
            {
                return null;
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
                    Vm.Log("[Media] createPlayer(" + a[0] + ")");
                    result = Manager.CreatePlayer((string)a[0]);
                    return true;
                case "createPlayer(Ljava/io/InputStream;Ljava/lang/String;)Ljavax/microedition/media/Player;":
                    if (a[0] == null) throw new NullReferenceException("createPlayer");
                    {
                        byte[] data = ReadPlayerInput(a[0]);
                        int off;
                        AudioKind kind = AudioFormatScanner.Scan(data, (string)a[1], out off);
                        Vm.Log("[Media] createPlayer(stream=" +
                               (a[0] is JObject ? "jobject" : (a[0] is System.IO.Stream ? "host" : "other")) +
                               ", " + a[1] + ") scan=" + AudioFormatScanner.Name(kind) + "@" + off +
                               " len=" + (data != null ? data.Length : 0) +
                               " hdr=" + (data != null && data.Length > 0
                                   ? BitConverter.ToString(data, 0, Math.Min(8, data.Length)) : "none"));
                        result = Manager.CreatePlayer(
                            new System.IO.MemoryStream(data ?? new byte[0], false), (string)a[1]);
                    }
                    return true;
                case "getSupportedContentTypes(Ljava/lang/String;)[Ljava/lang/String;":
                    result = new object[]
                    {
                        "audio/wav", "audio/x-wav", "audio/mpeg", "audio/mp3",
                        "audio/aac", "audio/mp4", "audio/ogg", "audio/amr",
                        "audio/3gpp", "audio/midi", "audio/mid", "audio/x-tone-seq"
                    };
                    return true;
                case "getSupportedProtocols(Ljava/lang/String;)[Ljava/lang/String;":
                    result = new object[] { "device", "http", "https", "file", "resource" };
                    return true;
                default:
                    return false;
            }
        }

        // Runs the file-system registry call off the UI thread (see Connector.OffUi).
        private static bool FileSystemRegistryCall(string name, string desc, object[] a, out object result)
        {
            object r = null;
            bool ok = false;
            Connector.OffUi(() => { ok = FileSystemRegistryCallCore(name, desc, a, out r); });
            result = r;
            return ok;
        }

        private static bool FileSystemRegistryCallCore(string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "listRoots()Ljava/util/Enumeration;":
                    Vm.Log("[File] FileSystemRegistry.listRoots()");
                    Connector.EnsureDefaultRoot();
                    result = new JEnumeration(new object[] { Connector.RootUrls[0], Connector.RootUrls[1], Connector.RootUrls[2] });
                    return true;
                case "addFileSystemListener(Ljavax/microedition/io/file/FileSystemListener;)Z":
                case "removeFileSystemListener(Ljavax/microedition/io/file/FileSystemListener;)Z":
                    result = 1;
                    return true;
                default:
                    return false;
            }
        }

        private static bool ConnectorCall(string name, string desc, object[] a, out object result)
        {
            result = null;
            if (a.Length > 0 && a[0] != null) Vm.Log("[Net] Connector." + name + "(" + a[0] + ")");
            Vm.ReleaseGilWhileBlocked();
            try
            {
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
            catch (Exception ex)
            {
                Vm.Log("[Net] Connector." + name + " failed: " + ex.Message);
                throw;
            }
            finally
            {
                Vm.ReacquireGilAfterBlocking();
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
                case "copyValueOf([CII)Ljava/lang/String;": result = new string((char[])a[0], I(a[1]), I(a[2])); return true;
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
            if (JavaUtil.TryInvokeVirtual(recv, name, desc, a, out result)) return true;
            var v = recv as JVector;
            if (v != null) return VectorCall(v, name, desc, a, out result);
            var r = recv as JRandom;
            if (r != null) return RandomCall(r, name, desc, a, out result);
            var h = recv as JHashtable;
            if (h != null) return HashtableCall(h, name, desc, a, out result);
            var dt = recv as JDate;
            if (dt != null)
            {
                switch (name + desc)
                {
                    case "getTime()J": result = dt.TimeMillis; return true;
                    case "setTime(J)V": dt.TimeMillis = J(a[0]); return true;
                    case "before(Ljava/util/Date;)Z": result = Bool(a[0] is JDate && dt.TimeMillis < ((JDate)a[0]).TimeMillis); return true;
                    case "after(Ljava/util/Date;)Z": result = Bool(a[0] is JDate && dt.TimeMillis > ((JDate)a[0]).TimeMillis); return true;
                    case "equals(Ljava/lang/Object;)Z": result = Bool(a[0] is JDate && ((JDate)a[0]).TimeMillis == dt.TimeMillis); return true;
                    case "hashCode()I": result = (int)(dt.TimeMillis ^ (dt.TimeMillis >> 32)); return true;
                    case "toString()Ljava/lang/String;":
                        result = DateTimeOffset.FromUnixTimeMilliseconds(dt.TimeMillis).UtcDateTime.ToString("ddd MMM dd HH:mm:ss 'UTC' yyyy", CultureInfo.InvariantCulture);
                        return true;
                    default: return false;
                }
            }
            var t = recv as JThread;
            if (t != null)
            {
                switch (name + desc)
                {
                    case "start()V": t.Start(); return true;
                    case "run()V": return true;
                    case "isAlive()Z": result = t.IsAlive() ? 1 : 0; return true;
                    case "setPriority(I)V": t.Priority = I(a[0]); return true;
                    case "getPriority()I": result = t.Priority; return true;
                    case "setDaemon(Z)V": t.Daemon = Z(a[0]); return true;
                    case "isDaemon()Z": result = Bool(t.Daemon); return true;
                    case "setName(Ljava/lang/String;)V": t.Name = (string)a[0]; return true;
                    case "getName()Ljava/lang/String;": result = t.Name; return true;
                    case "join()V": t.Join(); return true;
                    case "join(J)V": t.Join(J(a[0])); return true;
                    case "join(JI)V": t.Join(J(a[0]) + (I(a[1]) > 0 ? 1 : 0)); return true;
                    case "interrupt()V": t.Interrupt(); return true;
                    case "isInterrupted()Z": result = Bool(t.IsInterrupted()); return true;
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
                    case "byteValue()B": result = (int)(sbyte)i.Value; return true;
                    case "shortValue()S": result = (int)(short)i.Value; return true;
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
                    case "byteValue()B": result = (int)(sbyte)l; return true;
                    case "shortValue()S": result = (int)(short)l; return true;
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
                    case "byteValue()B": result = (int)(sbyte)d; return true;
                    case "shortValue()S": result = (int)(short)d; return true;
                    case "doubleValue()D": result = d; return true;
                    case "intValue()I": result = (int)d; return true;
                    case "longValue()J": result = (long)d; return true;
                    case "floatValue()F": result = (float)d; return true;
                    case "isNaN()Z": result = Bool(double.IsNaN(d)); return true;
                    case "isInfinite()Z": result = Bool(double.IsInfinity(d)); return true;
                    case "toString()Ljava/lang/String;": result = JavaFormat.Double(d); return true;
                    case "hashCode()I": { long b = BitConverter.DoubleToInt64Bits(d); result = (int)(b ^ (b >> 32)); return true; }
                    case "equals(Ljava/lang/Object;)Z": result = Bool(other is double && (double)other == d); return true;
                    case "compareTo(Ljava/lang/Object;)I":
                    case "compareTo(Ljava/lang/Double;)I":
                    {
                        double o = D(other);
                        result = double.IsNaN(d) ? (double.IsNaN(o) ? 0 : 1) : (double.IsNaN(o) ? -1 : (d < o ? -1 : (d > o ? 1 : 0)));
                        return true;
                    }
                    default: return false;
                }
            }
            if (recv is float)
            {
                float f = (float)recv;
                var other = a.Length > 0 ? a[0] : null;
                switch (name + desc)
                {
                    case "byteValue()B": result = (int)(sbyte)f; return true;
                    case "shortValue()S": result = (int)(short)f; return true;
                    case "floatValue()F": result = f; return true;
                    case "intValue()I": result = (int)f; return true;
                    case "longValue()J": result = (long)f; return true;
                    case "doubleValue()D": result = (double)f; return true;
                    case "isNaN()Z": result = Bool(float.IsNaN(f)); return true;
                    case "isInfinite()Z": result = Bool(float.IsInfinity(f)); return true;
                    case "toString()Ljava/lang/String;": result = JavaFormat.Float(f); return true;
                    case "hashCode()I": result = BitConverter.ToInt32(BitConverter.GetBytes(f), 0); return true;
                    case "equals(Ljava/lang/Object;)Z": result = Bool(other is float && (float)other == f); return true;
                    case "compareTo(Ljava/lang/Object;)I":
                    case "compareTo(Ljava/lang/Float;)I":
                    {
                        float o = Vm.AsFloat(other);
                        result = float.IsNaN(f) ? (float.IsNaN(o) ? 0 : 1) : (float.IsNaN(o) ? -1 : (f < o ? -1 : (f > o ? 1 : 0)));
                        return true;
                    }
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
                    case "availableProcessors()I": result = Environment.ProcessorCount; return true;
                    case "exit(I)V": case "halt(I)V": case "gc()V": return true;
                    default: return false;
                }
            }
            var rs = recv as JRecordStore;
            if (rs != null) return RecordStoreCall(rs, name, desc, a, out result);
            var player = recv as Player;
            if (player != null) return PlayerCall(player, name, desc, a, out result);
            var cam = recv as CameraVideoControl;
            if (cam != null) return CameraControlCall(cam, name, desc, a, out result);
            var mic = recv as MicRecordControl;
            if (mic != null) return MicControlCall(mic, name, desc, a, out result);
            var vc = recv as IVolumeControl;
            if (vc != null)
            {
                switch (name + desc)
                {
                    case "setLevel(I)I": vc.Level = Math.Max(0, Math.Min(100, I(a[0]))); result = vc.Level; return true;
                    case "getLevel()I": result = vc.Level; return true;
                    case "setMute(Z)V": vc.Muted = Z(a[0]); return true;
                    case "isMuted()Z": result = Bool(vc.Muted); return true;
                    default: return false;
                }
            }
            var tc = recv as IToneControl;
            if (tc != null)
            {
                if (name == "setSequence" && desc == "([B)V")
                {
                    var seq = a[0] as byte[];
                    Vm.Log("[Media] ToneControl.setSequence(len=" + (seq != null ? seq.Length : 0) + ")");
                    tc.SetSequence(seq);
                    return true;
                }
                return false;
            }
            var ns = recv as NokiaSound;
            if (ns != null)
            {
                switch (name + desc)
                {
                    case "init([BI)V": ns.Init((byte[])a[0], I(a[1])); return true;
                    case "init(IJ)V": ns.Init(I(a[0]), J(a[1])); return true;
                    case "play(I)V": ns.Play(I(a[0])); return true;
                    case "stop()V": ns.Stop(); return true;
                    case "resume()V": ns.Resume(); return true;
                    case "release()V": ns.Release(); return true;
                    case "setGain(I)V": ns.SetGain(I(a[0])); return true;
                    case "getGain()I": result = ns.GetGain(); return true;
                    case "getState()I": result = ns.GetState(); return true;
                    case "setSoundListener(Lcom/nokia/mid/sound/SoundListener;)V": return true;
                    default: return false;
                }
            }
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

        // javax.microedition.media.control.RecordControl (JSR-135 microphone). commit() writes the recording
        // to the app's OutputStream, as the MIDP spec describes.
        private static bool MicControlCall(MicRecordControl mic, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "setRecordStream(Ljava/io/OutputStream;)V":
                    mic.SetRecordStream(a[0]); return true;
                case "setRecordSizeLimit(I)V":
                    return true;   // size limits are not enforced
                case "setRecordLocation(Ljava/lang/String;)V":
                    return true;
                case "startRecord()V":
                    mic.StartRecord(); return true;
                case "stopRecord()V":
                    mic.StopRecord(); return true;
                case "commit()V":
                    {
                        if (mic.Stream == null) throw new InvalidOperationException("record stream is not set");
                        byte[] data = mic.TakePending();
                        var vm = Vm.Current;
                        if (data != null && data.Length > 0)
                            vm.InvokeVirtualInternal(182, mic.Stream, "java/io/OutputStream", "write", "([BII)V", new object[] { data, 0, data.Length });
                        vm.InvokeVirtualInternal(182, mic.Stream, "java/io/OutputStream", "flush", "()V", new object[0]);
                        return true;
                    }
                case "reset()V":
                    mic.Reset(); return true;
                case "getRecordedSize()I":
                    result = mic.RecordedSize; return true;
                // Apps call the content type through the record control; the recording is WAV.
                case "getContentType()Ljava/lang/String;":
                    result = "audio/x-wav"; return true;
                default:
                    Vm.Log("[Media] RecordControl." + name + desc + " is not supported");
                    return false;
            }
        }

        // javax.microedition.media.control.VideoControl (JSR-135 camera). Geometry is in game-screen pixels.
        private static bool CameraControlCall(CameraVideoControl cam, string name, string desc, object[] a, out object result)
        {
            result = null;
            switch (name + desc)
            {
                case "initDisplayMode(ILjava/lang/Object;)Ljava/lang/Object;":
                    // The preview is drawn over the game screen, so there is no separate container.
                    result = null; return true;
                case "setDisplayLocation(II)V": cam.SetLocation(I(a[0]), I(a[1])); return true;
                case "setDisplaySize(II)V": cam.SetSize(I(a[0]), I(a[1])); return true;
                case "setDisplayFullScreen(Z)V": cam.SetFullScreen(Z(a[0])); return true;
                case "setVisible(Z)V": cam.SetVisible(Z(a[0])); return true;
                case "isVisible()Z": result = Bool(cam.Visible); return true;
                case "getDisplayX()I": result = cam.X; return true;
                case "getDisplayY()I": result = cam.Y; return true;
                case "getDisplayWidth()I": result = cam.Width; return true;
                case "getDisplayHeight()I": result = cam.Height; return true;
                case "getSourceWidth()I": result = cam.SourceWidth; return true;
                case "getSourceHeight()I": result = cam.SourceHeight; return true;
                case "getSnapshot(Ljava/lang/String;)[B":
                    result = cam.Snapshot(a[0] as string); return true;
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
                case "start()V":
                    Vm.Log("[Media] Player.start ct=" + p.ContentType + " state=" + p.State);
                    p.Start();
                    return true;
                case "stop()V": p.Stop(); return true;
                case "close()V": p.Close(); return true;
                case "getState()I": result = p.State; return true;
                case "setLoopCount(I)V": p.SetLoopCount(I(a[0])); return true;
                case "setMediaTime(J)J": result = p.SetMediaTime(J(a[0])); return true;
                case "getMediaTime()J": result = p.GetMediaTime(); return true;
                case "getDuration()J": result = p.GetDuration(); return true;
                case "getContentType()Ljava/lang/String;": result = p.ContentType; return true;
                case "getControl(Ljava/lang/String;)Ljavax/microedition/media/Control;": result = p.GetControl((string)a[0]); return true;
                case "getControls()[Ljavax/microedition/media/Control;":
                {
                    var ctrls = p.GetControls();
                    var arr = new object[ctrls.Length];
                    for (int i = 0; i < ctrls.Length; i++) arr[i] = ctrls[i];
                    result = arr;
                    return true;
                }
                case "deallocate()V":
                    return true;
                case "addPlayerListener(Ljavax/microedition/media/PlayerListener;)V":
                {
                    // Games such as Gameloft's wait for PlayerListener.started /
                    // endOfMedia before driving the next sound. Dispatch those
                    // events back into the interpreted listener.
                    var jo = a[0] as JObject;
                    if (jo != null)
                    {
                        var vm = Vm.Current;
                        if (vm != null)
                            p.AddEventListener(ev => Javax.LcduiDisplay.CallSerially(() =>
                                vm.InvokeVirtualInternal(185, jo,
                                    "javax/microedition/media/PlayerListener", "playerUpdate",
                                    "(Ljavax/microedition/media/Player;Ljava/lang/String;Ljava/lang/Object;)V",
                                    new object[] { p, ev, null })));
                    }
                    return true;
                }
                case "removePlayerListener(Ljavax/microedition/media/PlayerListener;)V":
                    return true;
                default: return false;
            }
        }

        // File connections touch the file system, so they run off the UI thread (see Connector.OffUi).
        private static bool ConnectionCall(IConnection conn, string name, string desc, object[] a, out object result)
        {
            if (!(conn is JFileConnection)) return ConnectionCallCore(conn, name, desc, a, out result);
            object r = null;
            bool ok = false;
            Connector.OffUi(() => { ok = ConnectionCallCore(conn, name, desc, a, out r); });
            result = r;
            return ok;
        }

        private static bool ConnectionCallCore(IConnection conn, string name, string desc, object[] a, out object result)
        {
            result = null;
            var fc = conn as JFileConnection;
            if (fc != null)
            {
                switch (name + desc)
                {
                    case "isOpen()Z": result = Bool(fc.IsOpen); return true;
                    case "exists()Z": result = Bool(fc.Exists()); return true;
                    case "isDirectory()Z": result = Bool(fc.IsDirectory()); return true;
                    case "canRead()Z": result = Bool(fc.CanRead()); return true;
                    case "canWrite()Z": result = Bool(fc.CanWrite()); return true;
                    case "isHidden()Z": result = 0; return true;
                    case "setHidden(Z)V":
                    case "setReadable(Z)V":
                    case "setWritable(Z)V":
                        return true;
                    case "create()V": fc.Create(); return true;
                    case "mkdir()V": fc.Mkdir(); return true;
                    case "delete()V": fc.Delete(); return true;
                    case "rename(Ljava/lang/String;)V": fc.Rename((string)a[0]); return true;
                    case "truncate(J)V": fc.Truncate(J(a[0])); return true;
                    case "fileSize()J": result = fc.FileSize(); return true;
                    case "directorySize(Z)J": result = fc.DirectorySize(Z(a[0])); return true;
                    case "availableSize()J": result = 1024L * 1024L * 1024L; return true;
                    case "totalSize()J": result = 4L * 1024L * 1024L * 1024L; return true;
                    case "usedSize()J": result = 0L; return true;
                    case "lastModified()J": result = fc.LastModified(); return true;
                    case "getName()Ljava/lang/String;": result = fc.GetName(); return true;
                    case "getPath()Ljava/lang/String;": result = fc.VirtualPath; return true;
                    case "getURL()Ljava/lang/String;": result = fc.Url; return true;
                    case "list()Ljava/util/Enumeration;": result = new JEnumeration(fc.List(null, false)); return true;
                    case "list(Ljava/lang/String;Z)Ljava/util/Enumeration;": result = new JEnumeration(fc.List((string)a[0], Z(a[1]))); return true;
                    case "setFileConnection(Ljava/lang/String;)V": fc.SetFileConnection((string)a[0]); return true;
                    case "openOutputStream(J)Ljava/io/OutputStream;": result = fc.OpenOutputStream(J(a[0])); return true;
                }
            }
            var http = conn as HttpStreamConnection;
            if (http != null)
            {
                switch (name + desc)
                {
                    case "close()V": http.Close(); return true;
                    case "openInputStream()Ljava/io/InputStream;":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.OpenInputStream(); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "openDataInputStream()Ljava/io/DataInputStream;":
                    {
                        System.IO.Stream s;
                        Vm.ReleaseGilWhileBlocked();
                        try { s = http.OpenInputStream(); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        result = Vm.Current.NewInstance("java/io/DataInputStream", "(Ljava/io/InputStream;)V", s);
                        return true;
                    }
                    case "openOutputStream()Ljava/io/OutputStream;":
                        result = http.OpenOutputStream(); return true;
                    case "openDataOutputStream()Ljava/io/DataOutputStream;":
                        result = Vm.Current.NewInstance("java/io/DataOutputStream", "(Ljava/io/OutputStream;)V", http.OpenOutputStream());
                        return true;
                    case "setRequestMethod(Ljava/lang/String;)V":
                        http.RequestMethod = a[0] as string; return true;
                    case "getRequestMethod()Ljava/lang/String;":
                        result = http.RequestMethod; return true;
                    case "setRequestProperty(Ljava/lang/String;Ljava/lang/String;)V":
                        http.SetRequestProperty(a[0] as string, a[1] as string); return true;
                    case "getRequestProperty(Ljava/lang/String;)Ljava/lang/String;":
                        result = http.GetRequestProperty(a[0] as string); return true;
                    case "getResponseCode()I":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetResponseCode(); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getResponseMessage()Ljava/lang/String;":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetResponseMessage(); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getURL()Ljava/lang/String;": result = http.Url; return true;
                    case "getProtocol()Ljava/lang/String;": result = http.Protocol; return true;
                    case "getHost()Ljava/lang/String;": result = http.Host; return true;
                    case "getFile()Ljava/lang/String;": result = http.File; return true;
                    case "getPort()I": result = http.Port; return true;
                    case "getRef()Ljava/lang/String;": result = http.Ref; return true;
                    case "getQuery()Ljava/lang/String;": result = http.Query; return true;
                    case "getHeaderField(Ljava/lang/String;)Ljava/lang/String;":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetHeaderField(a[0] as string); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getHeaderField(I)Ljava/lang/String;":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetHeaderField(I(a[0])); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getHeaderFieldKey(I)Ljava/lang/String;":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetHeaderFieldKey(I(a[0])); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getEncoding()Ljava/lang/String;":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetEncoding(); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getType()Ljava/lang/String;":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetContentType(); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getHeaderFieldInt(Ljava/lang/String;I)I":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetHeaderFieldInt(a[0] as string, I(a[1])); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getHeaderFieldDate(Ljava/lang/String;J)J":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetHeaderFieldDate(a[0] as string, J(a[1])); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getDate()J":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetHeaderFieldDate("Date", 0L); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getExpiration()J":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetHeaderFieldDate("Expires", 0L); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getLastModified()J":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetHeaderFieldDate("Last-Modified", 0L); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                    case "getLength()J":
                        Vm.ReleaseGilWhileBlocked();
                        try { result = http.GetLength(); }
                        finally { Vm.ReacquireGilAfterBlocking(); }
                        return true;
                }
            }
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
                case "openDataInputStream()Ljava/io/DataInputStream;":
                {
                    var inp = conn as IInputConnection;
                    if (inp == null) return false;
                    result = Vm.Current.NewInstance("java/io/DataInputStream", "(Ljava/io/InputStream;)V", inp.OpenInputStream());
                    return true;
                }
                case "openOutputStream()Ljava/io/OutputStream;":
                {
                    var outp = conn as IOutputConnection;
                    if (outp == null) return false;
                    result = outp.OpenOutputStream();
                    return true;
                }
                case "openDataOutputStream()Ljava/io/DataOutputStream;":
                {
                    var outp = conn as IOutputConnection;
                    if (outp == null) return false;
                    result = Vm.Current.NewInstance("java/io/DataOutputStream", "(Ljava/io/OutputStream;)V", outp.OpenOutputStream());
                    return true;
                }
                case "setRequestMethod(Ljava/lang/String;)V":
                    return true;
                case "getRequestMethod()Ljava/lang/String;":
                    result = "GET"; return true;
                case "setRequestProperty(Ljava/lang/String;Ljava/lang/String;)V":
                {
                    var key = a[0] as string;
                    if (key != null)
                    {
                        var dict = HttpReqProps.GetOrCreateValue(conn);
                        dict[key] = a[1] as string;
                    }
                    return true;
                }
                case "getRequestProperty(Ljava/lang/String;)Ljava/lang/String;":
                {
                    var key = a[0] as string;
                    Dictionary<string, string> dict;
                    string val = null;
                    if (key != null && HttpReqProps.TryGetValue(conn, out dict))
                        dict.TryGetValue(key, out val);
                    result = val;
                    return true;
                }
                case "getResponseCode()I": result = 200; return true;
                case "getResponseMessage()Ljava/lang/String;": result = "OK"; return true;
                case "getURL()Ljava/lang/String;": result = ""; return true;
                case "getProtocol()Ljava/lang/String;": result = "http"; return true;
                case "getHost()Ljava/lang/String;": result = ""; return true;
                case "getFile()Ljava/lang/String;": result = "/"; return true;
                case "getPort()I": result = 80; return true;
                case "getRef()Ljava/lang/String;":
                case "getQuery()Ljava/lang/String;":
                case "getHeaderField(Ljava/lang/String;)Ljava/lang/String;":
                case "getHeaderField(I)Ljava/lang/String;":
                case "getHeaderFieldKey(I)Ljava/lang/String;":
                case "getEncoding()Ljava/lang/String;":
                case "getType()Ljava/lang/String;":
                    result = null; return true;
                case "getHeaderFieldInt(Ljava/lang/String;I)I":
                    result = I(a[1]); return true;
                case "getHeaderFieldDate(Ljava/lang/String;J)J":
                case "getDate()J":
                case "getExpiration()J":
                case "getLastModified()J":
                    result = 0L; return true;
                case "getLength()J":
                {
                    var mem = conn as MemoryStreamConnection;
                    result = mem != null ? (long)mem.ToArray().Length : -1L;
                    return true;
                }
                default: return false;
            }
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IConnection, Dictionary<string, string>> HttpReqProps =
            new System.Runtime.CompilerServices.ConditionalWeakTable<IConnection, Dictionary<string, string>>();

        // InputStream.mark/reset state per host stream. A seekable stream starts at position 0, as a ByteArrayInputStream does.
        private sealed class StreamMark { public long Position; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<System.IO.Stream, StreamMark> StreamMarks =
            new System.Runtime.CompilerServices.ConditionalWeakTable<System.IO.Stream, StreamMark>();

        private static bool StreamCall(System.IO.Stream s, string name, string desc, object[] a, out object result)
        {
            result = null;
            bool mayBlock = !(s is System.IO.MemoryStream);
            switch (name + desc)
            {
                case "read()I":
                    if (mayBlock) Vm.ReleaseGilWhileBlocked();
                    try { result = s.ReadByte(); }
                    finally { if (mayBlock) Vm.ReacquireGilAfterBlocking(); }
                    return true;
                case "read([B)I":
                {
                    var buf = (byte[])a[0];
                    if (buf.Length == 0) { result = 0; return true; }
                    int n;
                    if (mayBlock) Vm.ReleaseGilWhileBlocked();
                    try { n = s.Read(buf, 0, buf.Length); }
                    finally { if (mayBlock) Vm.ReacquireGilAfterBlocking(); }
                    result = n == 0 ? -1 : n;
                    return true;
                }
                case "read([BII)I":
                {
                    var buf = (byte[])a[0];
                    int off = I(a[1]), len = I(a[2]);
                    if (len == 0) { result = 0; return true; }
                    int n;
                    if (mayBlock) Vm.ReleaseGilWhileBlocked();
                    try { n = s.Read(buf, off, len); }
                    finally { if (mayBlock) Vm.ReacquireGilAfterBlocking(); }
                    result = n == 0 ? -1 : n;
                    return true;
                }
                case "write(I)V":
                    if (mayBlock) Vm.ReleaseGilWhileBlocked();
                    try { s.WriteByte(unchecked((byte)I(a[0]))); }
                    finally { if (mayBlock) Vm.ReacquireGilAfterBlocking(); }
                    return true;
                case "write([B)V":
                    if (mayBlock) Vm.ReleaseGilWhileBlocked();
                    try { s.Write((byte[])a[0], 0, ((byte[])a[0]).Length); }
                    finally { if (mayBlock) Vm.ReacquireGilAfterBlocking(); }
                    return true;
                case "write([BII)V":
                    if (mayBlock) Vm.ReleaseGilWhileBlocked();
                    try { s.Write((byte[])a[0], I(a[1]), I(a[2])); }
                    finally { if (mayBlock) Vm.ReacquireGilAfterBlocking(); }
                    return true;
                case "markSupported()Z":
                    result = Bool(s.CanSeek);
                    return true;
                case "mark(I)V":
                {
                    if (!s.CanSeek) return true;
                    StreamMark mark;
                    if (StreamMarks.TryGetValue(s, out mark)) mark.Position = s.Position;
                    else StreamMarks.Add(s, new StreamMark { Position = s.Position });
                    return true;
                }
                case "reset()V":
                {
                    if (!s.CanSeek) throw new JavaThrow(new JThrowable("java/io/IOException", "mark/reset not supported"));
                    StreamMark mark;
                    s.Position = StreamMarks.TryGetValue(s, out mark) ? mark.Position : 0;
                    return true;
                }
                case "skip(J)J":
                {
                    // java.io.InputStream.skip: skip up to n bytes, return how many were skipped.
                    long n = J(a[0]);
                    if (n <= 0) { result = 0L; return true; }
                    if (mayBlock) Vm.ReleaseGilWhileBlocked();
                    try
                    {
                        long skipped = 0;
                        if (s.CanSeek)
                        {
                            long start = s.Position;
                            long target = Math.Min(s.Length, start + n);
                            s.Position = target;
                            skipped = target - start;
                        }
                        else
                        {
                            byte[] tmp = new byte[(int)Math.Min(4096L, n)];
                            while (skipped < n)
                            {
                                int r = s.Read(tmp, 0, (int)Math.Min((long)tmp.Length, n - skipped));
                                if (r <= 0) break;
                                skipped += r;
                            }
                        }
                        result = skipped;
                    }
                    finally { if (mayBlock) Vm.ReacquireGilAfterBlocking(); }
                    return true;
                }
                case "flush()V":
                    if (mayBlock) Vm.ReleaseGilWhileBlocked();
                    try { s.Flush(); }
                    finally { if (mayBlock) Vm.ReacquireGilAfterBlocking(); }
                    return true;
                case "available()I":
                    // java.io.InputStream.available: bytes left without blocking; 0 when unknown.
                    result = s.CanSeek ? (int)Math.Min((long)int.MaxValue, Math.Max(0L, s.Length - s.Position)) : 0;
                    return true;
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
                case "lastIndexOf(Ljava/lang/String;I)I":
                {
                    string sub = (string)a[0];
                    int from = Math.Min(I(a[1]), s.Length);
                    result = from < 0 ? -1 : (sub.Length == 0 ? from : s.LastIndexOf(sub, Math.Min(from + sub.Length - 1, s.Length - 1), StringComparison.Ordinal));
                    return true;
                }
                case "substring(I)Ljava/lang/String;": result = s.Substring(I(a[0])); return true;
                case "substring(II)Ljava/lang/String;": result = s.Substring(I(a[0]), I(a[1]) - I(a[0])); return true;
                case "subSequence(II)Ljava/lang/CharSequence;": result = s.Substring(I(a[0]), I(a[1]) - I(a[0])); return true;
                case "regionMatches(ILjava/lang/String;II)Z":
                {
                    int toff = I(a[0]), ooff = I(a[2]), len = I(a[3]);
                    string other = (string)a[1];
                    result = Bool(toff >= 0 && ooff >= 0 && len >= 0 && toff + len <= s.Length && ooff + len <= other.Length &&
                        string.CompareOrdinal(s, toff, other, ooff, len) == 0);
                    return true;
                }
                case "regionMatches(ZILjava/lang/String;II)Z":
                {
                    bool ic = Z(a[0]);
                    int toff = I(a[1]), ooff = I(a[3]), len = I(a[4]);
                    string other = (string)a[2];
                    result = Bool(toff >= 0 && ooff >= 0 && len >= 0 && toff + len <= s.Length && ooff + len <= other.Length &&
                        string.Compare(s, toff, other, ooff, len, ic ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) == 0);
                    return true;
                }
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
                case "replace(Ljava/lang/CharSequence;Ljava/lang/CharSequence;)Ljava/lang/String;":
                    result = s.Replace(Str(a[0]), Str(a[1])); return true;
                case "replaceAll(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;":
                    result = Regex.Replace(s, (string)a[0], (string)a[1]); return true;
                case "replaceFirst(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;":
                    result = new Regex((string)a[0]).Replace(s, (string)a[1], 1); return true;
                case "split(Ljava/lang/String;)[Ljava/lang/String;":
                    result = (object[])Regex.Split(s, (string)a[0]); return true;
                case "split(Ljava/lang/String;I)[Ljava/lang/String;":
                {
                    int limit = I(a[1]);
                    var rgx = new Regex((string)a[0]);
                    result = limit > 0 ? (object[])rgx.Split(s, limit) : (object[])rgx.Split(s);
                    return true;
                }
                case "matches(Ljava/lang/String;)Z":
                    result = Bool(Regex.IsMatch(s, "^(?:" + (string)a[0] + ")$")); return true;
                case "concat(Ljava/lang/String;)Ljava/lang/String;": result = s + (string)a[0]; return true;
                case "contains(Ljava/lang/CharSequence;)Z": result = Bool(s.IndexOf((string)a[0], StringComparison.Ordinal) >= 0); return true;
                case "isEmpty()Z": result = Bool(s.Length == 0); return true;
                case "intern()Ljava/lang/String;": result = s; return true;
                case "getBytes()[B": result = Encoding.UTF8.GetBytes(s); return true;
                case "getBytes(Ljava/lang/String;)[B": result = Encoding.UTF8.GetBytes(s); return true;
                case "getBytes(II[BI)V":
                {
                    int sb = I(a[0]), se = I(a[1]), db = I(a[3]);
                    byte[] dst = (byte[])a[2];
                    for (int k = sb; k < se; k++) dst[db++] = unchecked((byte)s[k]);
                    return true;
                }
                default: return false;
            }
        }
    }
}
