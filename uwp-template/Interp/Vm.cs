// Port of interp/Interp.java (runtime: class init, objects, fields, invocation), part 2 of the interpreter port.
// Interpreted classes come from the ClassTable. Library classes go through HostBridge.
using System;
using System.Collections.Generic;

namespace MicroEmu.Interp
{
    public sealed class JObject
    {
        public readonly JClass Cls;
        public readonly Dictionary<string, object> Fields = new Dictionary<string, object>();
        // One-entry memo for the field last touched: game loops read the same few
        // fields (x, y, hp, state, ...) on every iteration, and the dictionary key
        // is the same interned string each time. Saves a hash + lookup per access.
        internal string LastFieldKey;
        internal object LastFieldValue;
        // C# delegate for a javax.microedition superclass (e.g. the Canvas or MIDlet part of the object).
        public object Host;
        public JObject(JClass cls) { Cls = cls; }

        internal void SetField(string key, object v)
        {
            Fields[key] = v;
            LastFieldKey = key;
            LastFieldValue = v;
        }
    }

    // `new X` of a library class, replaced by the real host object when its <init> runs.
    public sealed class Uninit
    {
        public readonly string Cls;
        public Uninit(string cls) { Cls = cls; }
    }

    // A Java exception travelling through interpreted code.
    public sealed class JavaThrow : Exception
    {
        public readonly object Obj;
        public readonly List<string> JavaFrames = new List<string>();
        public string Detail;
        public JavaThrow(object obj) : base(Describe(obj)) { Obj = obj; }

        public void AddFrame(string frame)
        {
            if (JavaFrames.Count < 32) JavaFrames.Add(frame);
        }

        public override string ToString()
        {
            if (JavaFrames.Count == 0 && string.IsNullOrEmpty(Detail)) return base.ToString();
            var sb = new System.Text.StringBuilder();
            sb.Append(Message).Append('\n');
            foreach (string fr in JavaFrames)
                sb.Append("  at ").Append(fr).Append('\n');
            if (!string.IsNullOrEmpty(Detail))
                sb.Append("Detail: ").Append(Detail).Append('\n');
            sb.Append(base.ToString());
            return sb.ToString();
        }

        private static string Describe(object o)
        {
            var jt = o as JThrowable;
            if (jt != null) return jt.ClassName.Replace('/', '.') + (jt.Message != null ? ": " + jt.Message : "");
            var jo = o as JObject;
            if (jo != null) return jo.Cls.Name.Replace('/', '.');
            return o == null ? "null" : o.ToString();
        }
    }

    // Library exception objects (NullPointerException, IllegalArgumentException, ...).
    // java.lang.Class instance: the name of a runtime class.
    public sealed class JClassObj
    {
        public readonly string Name;
        public readonly bool IsInterface;

        // A JVM has exactly one Class object per class, and MIDlets compare them with ==
        // (e.g. obj.getClass() == Class.forName("d")). Always hand out the same instance per name.
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, JClassObj> Interned =
            new System.Collections.Concurrent.ConcurrentDictionary<string, JClassObj>(StringComparer.Ordinal);

        private JClassObj(string internalName, bool isInterface) { Name = internalName; IsInterface = isInterface; }

        public static JClassObj Of(string internalName, bool isInterface = false)
        {
            return Interned.GetOrAdd(internalName, n => new JClassObj(n, isInterface));
        }

        public string DottedName { get { return Name.Replace('/', '.'); } }
    }

    public sealed class JThrowable
    {
        public readonly string ClassName;
        public string Message;
        public object Cause;
        public JThrowable(string className, string message, object cause = null) { ClassName = className; Message = message; Cause = cause; }
    }

    public sealed class VmStoppedException : Exception
    {
        public VmStoppedException() : base("VM stopped") { }
    }

    public sealed class Vm
    {
        public readonly ClassTable Classes;
        private static readonly JMethod NoMethod = new JMethod();
        public volatile bool Stopped;

        public static void StopCurrent()
        {
            var cur = Current;
            if (cur != null) cur.Stopped = true;
        }

        // The most recently created VM. Library code that must call back into interpreted code
        // (String.valueOf on an object, for example) uses it; the runtime runs one VM at a time.
        public static Vm Current;
        public static Action<string> LogSink;

        public static void Log(string msg)
        {
            var sink = LogSink;
            if (sink != null && msg != null) sink(msg + "\n");
        }

        public Vm(ClassTable classes)
        {
            Classes = classes;
            Current = this;
        }

        // ---------- entry points ----------

        public object InvokeStatic(string owner, string name, string desc, params object[] args)
        {
            return InvokeStaticInternal(owner, name, desc, args);
        }

        public JObject NewInstance(string className, string desc, params object[] args)
        {
            var c = Classes.Get(className);
            if (c == null) throw new TypeLoadException(className);
            EnsureInit(c);
            var o = NewObject(c);
            InvokeVirtualInternal(183, o, className, "<init>", desc, args);
            return o;
        }

        // ---------- class init and objects ----------

        public void EnsureInit(JClass c)
        {
            if (c.Initialized) return;
            // Per-class init lock so two threads can initialize different classes in parallel
            // while ensuring <clinit> runs only once per class.
            lock (c.InitLock)
            {
                if (c.Initialized) return;
                c.Initialized = true;
                if (c.Super != null) EnsureInit(c.Super);
                var clinit = FindDeclared(c, "<clinit>", "()V");
                if (clinit != null) Exec.Run(this, clinit, MakeLocals(clinit, null, new object[0]));
            }
        }

        public JObject NewObject(JClass c)
        {
            var o = new JObject(c);
            for (var k = c; k != null; k = k.Super)
            {
                foreach (var f in k.InstFields)
                {
                    o.SetField(ScopedFieldKey(k.Name, f[0], f[1]), ClassParser.DefaultValue(f[1]));
                }
            }
            return o;
        }

        // Replaces every reference to an Uninit placeholder with the constructed host object.
        public static void ReplaceRef(Slot[] stack, int sp, Slot[] locals, object oldRef, object newRef)
        {
            for (int i = 0; i < sp; i++) if (stack[i].T == Slots.TObj && ReferenceEquals(stack[i].O, oldRef)) Slots.SetObj(stack, i, newRef);
            for (int i = 0; i < locals.Length; i++) if (locals[i].T == Slots.TObj && ReferenceEquals(locals[i].O, oldRef)) Slots.SetObj(locals, i, newRef);
        }

        // ---------- Java value conversion ----------

        private static readonly object[] NoArgs = new object[0];

        // javac unboxes a Number object before passing it to a primitive parameter. Interpreted
        // Integers are JObjects whose intValue() is itself interpreted, so the host bridges must
        // ask the VM for the value instead of casting the JObject straight to int.
        private static object NumberValue(object v, string method, string desc)
        {
            var jo = v as JObject;
            if (jo == null || Current == null) return null;
            try
            {
                return Current.InvokeVirtualInternal(182, jo, "java/lang/Number", method, desc, NoArgs);
            }
            catch (MissingMethodException)
            {
                return null;
            }
        }

        public static int AsInt(object v)
        {
            if (v is int) return (int)v;
            var b = v as JBoxed;
            if (b != null) return b.Kind == "Boolean" ? (b.Value != 0 ? 1 : 0) : b.Value;
            var i = v as JInteger;
            if (i != null) return i.Value;
            if (v is char) return (int)(char)v;
            if (v is sbyte) return (int)(sbyte)v;
            if (v is byte) return (int)(byte)v;
            if (v is short) return (int)(short)v;
            if (v is long) return (int)(long)v;
            if (v is float) return (int)(float)v;
            if (v is double) return (int)(double)v;
            object r = NumberValue(v, "intValue", "()I");
            if (r != null && !ReferenceEquals(r, v)) return AsInt(r);
            if (v == null) throw new NullReferenceException("unboxing null to int");
            throw new InvalidCastException("Unable to cast object of type '" + v.GetType().FullName + "' to type 'System.Int32'.");
        }

        public static long AsLong(object v)
        {
            if (v is long) return (long)v;
            if (v is int) return (long)(int)v;
            if (v is float) return (long)(float)v;
            if (v is double) return (long)(double)v;
            object r = NumberValue(v, "longValue", "()J");
            if (r != null && !ReferenceEquals(r, v) && !(r is int)) return AsLong(r);
            return Convert.ToInt64(AsInt(v));
        }

        public static float AsFloat(object v)
        {
            if (v is float) return (float)v;
            if (v is double) return (float)(double)v;
            if (v is long) return (float)(long)v;
            if (v is int) return (float)(int)v;
            object r = NumberValue(v, "floatValue", "()F");
            if (r != null && !ReferenceEquals(r, v) && !(r is int)) return AsFloat(r);
            return Convert.ToSingle(AsDouble(v));
        }

        public static double AsDouble(object v)
        {
            if (v is double) return (double)v;
            if (v is float) return (double)(float)v;
            if (v is long) return (double)(long)v;
            if (v is int) return (double)(int)v;
            object r = NumberValue(v, "doubleValue", "()D");
            if (r != null && !ReferenceEquals(r, v) && !(r is int)) return AsDouble(r);
            return Convert.ToDouble(AsInt(v));
        }

        // Converts the arguments of a call to the primitive types in its descriptor. Host bridges
        // cast their arguments directly, so they must never see a JObject where Java declared int.
        // Descriptor parsing used to run on every bridge call (Graphics.setClip,
        // drawRegion, ...). Cache the parsed argument kinds per descriptor and use a
        // one-entry memo for the interned constant-pool string at the call site.
        private const int ArgRef = 0, ArgInt = 1, ArgLong = 2, ArgFloat = 3, ArgDouble = 4;
        private static readonly int[] NoArgs2 = new int[0];
        private static readonly Dictionary<string, int[]> ArgKindCache = new Dictionary<string, int[]>();
        [ThreadStatic] private static string _lastNormDesc;
        [ThreadStatic] private static int[] _lastNormKinds;

        private static int[] ParseArgKinds(string desc)
        {
            int end = desc.IndexOf(')');
            if (end < 0) return NoArgs2;
            var kinds = new System.Collections.Generic.List<int>(8);
            int p = 1;
            while (p < end)
            {
                char c = desc[p];
                if (c == 'L')
                {
                    int semi = desc.IndexOf(';', p);
                    if (semi < 0) break;
                    p = semi + 1;
                    kinds.Add(ArgRef);
                    continue;
                }
                if (c == '[')
                {
                    while (p < end && desc[p] == '[') p++;
                    if (p < end && desc[p] == 'L')
                    {
                        int semi = desc.IndexOf(';', p);
                        if (semi < 0) break;
                        p = semi + 1;
                    }
                    else p++;
                    kinds.Add(ArgRef);
                    continue;
                }
                p++;
                switch (c)
                {
                    case 'I': case 'B': case 'S': case 'C': case 'Z': kinds.Add(ArgInt); break;
                    case 'J': kinds.Add(ArgLong); break;
                    case 'F': kinds.Add(ArgFloat); break;
                    case 'D': kinds.Add(ArgDouble); break;
                    default: kinds.Add(ArgRef); break;
                }
            }
            return kinds.Count == 0 ? NoArgs2 : kinds.ToArray();
        }

        internal static void NormalizeArgs(string desc, object[] args)
        {
            if (desc == null || args == null) return;
            int[] kinds;
            if (ReferenceEquals(desc, _lastNormDesc) && _lastNormKinds != null)
                kinds = _lastNormKinds;
            else
            {
                lock (ArgKindCache)
                {
                    if (!ArgKindCache.TryGetValue(desc, out kinds))
                    {
                        kinds = ParseArgKinds(desc);
                        ArgKindCache[desc] = kinds;
                    }
                }
                _lastNormDesc = desc;
                _lastNormKinds = kinds;
            }
            int n = kinds.Length < args.Length ? kinds.Length : args.Length;
            for (int i = 0; i < n; i++)
            {
                switch (kinds[i])
                {
                    // Values coming from bytecode are already boxed to the right type;
                    // re-normalizing them used to unbox and box again on every call.
                    case ArgInt: if (!(args[i] is int)) args[i] = Box(AsInt(args[i])); break;
                    case ArgLong: if (!(args[i] is long)) args[i] = AsLong(args[i]); break;
                    case ArgFloat: if (!(args[i] is float)) args[i] = AsFloat(args[i]); break;
                    case ArgDouble: if (!(args[i] is double)) args[i] = AsDouble(args[i]); break;
                }
            }
        }

        // Java autoboxes small ints through Integer.valueOf, which caches -128..127.
        // The CLR does not cache boxes, so every iadd/iload in a game loop allocated
        // a fresh object. Use a wider cache (-512..3583) so screen coordinates,
        // sprite positions and timers are allocation-free too. ~100 KB total.
        private const int BoxMin = -512;
        private const int BoxCount = 4096;
        private static readonly object[] SmallBoxes = MakeSmallBoxes();

        private static object[] MakeSmallBoxes()
        {
            var a = new object[BoxCount];
            for (int i = 0; i < a.Length; i++) a[i] = BoxMin + i;
            return a;
        }

        public static object Box(int v)
        {
            int u = v - BoxMin;
            return (uint)u < BoxCount ? SmallBoxes[u] : (object)v;
        }

        // ---------- method lookup ----------

        // Walks superclasses, then interfaces for default methods. Results are cached per class.
        public JMethod FindMethod(JClass c, string name, string desc)
        {
            string key = name + desc;
            JMethod cached;
            if (c.MethodCache.TryGetValue(key, out cached)) return cached == NoMethod ? null : cached;

            JMethod found = null;
            for (var k = c; k != null && found == null; k = k.Super)
            {
                foreach (var m in k.Methods)
                {
                    if (m.Code != null && m.Name == name && m.Desc == desc) { found = m; break; }
                }
            }
            if (found == null)
            {
                for (var k = c; k != null && found == null; k = k.Super)
                {
                    foreach (var i in k.Interfaces)
                    {
                        var ic = Classes.Get(i);
                        if (ic == null) continue;
                        var m = FindMethod(ic, name, desc);
                        if (m != null && !m.IsStatic) { found = m; break; }
                    }
                }
            }
            c.MethodCache[key] = found ?? NoMethod;
            return found;
        }

        public static JMethod FindDeclared(JClass c, string name, string desc)
        {
            foreach (var m in c.Methods)
            {
                if (m.Name == name && m.Desc == desc) return m;
            }
            return null;
        }

        public static Slot[] MakeLocals(JMethod m, object recv, object[] args)
        {
            var locals = Exec.RentLocals(Math.Max(m.MaxLocals, 1));
            int idx = 0;
            if (!m.IsStatic) Slots.SetObj(locals, idx++, recv);
            for (int i = 0; i < args.Length; i++)
            {
                Slots.SetObj(locals, idx, args[i]);
                idx += ClassParser.IsWideDesc(m.Params[i]) ? 2 : 1;
            }
            return locals;
        }

        // ---------- statics and fields ----------

        // Obfuscated jars can declare several fields with the same name but different types
        // (e.g. two fields called "a"), or a subclass and superclass can declare fields with the
        // same name and type (e.g. w.b:I and aa.b:I). Key instance fields by declaring class + name + desc.
        public static string FieldKey(string name, string desc) { return name + ":" + desc; }
        public static string ScopedFieldKey(string owner, string name, string desc) { return owner + "." + name + ":" + desc; }

        public string ResolveFieldOwner(string owner, string name, string desc)
        {
            var c = owner != null ? Classes.Get(owner) : null;
            for (var k = c; k != null; k = k.Super)
            {
                foreach (var f in k.InstFields)
                {
                    if (f[0] == name && (desc == null || f[1] == desc)) return k.Name;
                }
            }
            return null;
        }

        private static JClass StaticOwner(JClass c, string name, string desc)
        {
            if (desc != null)
            {
                string key = FieldKey(name, desc);
                for (var k = c; k != null; k = k.Super)
                {
                    if (k.TypedStatics.ContainsKey(key)) return k;
                }
            }
            for (var k = c; k != null; k = k.Super)
            {
                if (k.Statics.ContainsKey(name)) return k;
            }
            return null;
        }

        private static string FindKey<T>(System.Collections.Generic.Dictionary<string, T> map, string name)
        {
            string prefix = name + ":";
            foreach (var kv in map) if (kv.Key.StartsWith(prefix, StringComparison.Ordinal)) return kv.Key;
            return null;
        }

        public object GetStatic(string owner, string name)
        {
            return GetStatic(owner, name, null);
        }

        public object GetStatic(string owner, string name, string desc)
        {
            var c = Classes.Get(owner);
            if (c == null) return HostBridge.GetStaticField(owner, name);
            EnsureInit(c);
            var decl = StaticOwner(c, name, desc);
            if (decl == null) throw new MissingFieldException(owner + "." + name);
            if (desc != null)
            {
                object v;
                if (decl.TypedStatics.TryGetValue(FieldKey(name, desc), out v)) return v;
            }
            return decl.Statics[name];
        }

        public void PutStatic(string owner, string name, object v)
        {
            PutStatic(owner, name, null, v);
        }

        public void PutStatic(string owner, string name, string desc, object v)
        {
            var c = Classes.Get(owner);
            if (c == null) throw new MissingFieldException(owner + "." + name);
            EnsureInit(c);
            var decl = StaticOwner(c, name, desc);
            if (decl == null) throw new MissingFieldException(owner + "." + name);
            if (desc != null) decl.TypedStatics[FieldKey(name, desc)] = v;
            decl.Statics[name] = v;
        }

        public static object GetField(object o, string name)
        {
            return GetField(Current, o, null, name, null);
        }

        public static object GetField(object o, string name, string desc)
        {
            return GetField(Current, o, null, name, desc);
        }

        public static object GetField(Vm vm, object o, string owner, string name, string desc)
        {
            if (o == null) throw new NullReferenceException(name);
            var jo = o as JObject;
            if (jo == null) throw new MissingFieldException(name);
            string decl = vm != null ? vm.ResolveFieldOwner(owner ?? jo.Cls.Name, name, desc) : null;
            object v;
            if (decl != null)
            {
                string skey = ScopedFieldKey(decl, name, desc);
                if (jo.Fields.TryGetValue(skey, out v))
                {
                    jo.LastFieldKey = skey;
                    jo.LastFieldValue = v;
                    return v;
                }
            }
            string key = desc == null ? (FindKey(jo.Fields, name) ?? FieldKey(name, "")) : FieldKey(name, desc);
            if (jo.Fields.TryGetValue(key, out v))
            {
                jo.LastFieldKey = key;
                jo.LastFieldValue = v;
                return v;
            }
            return null;
        }

        public static void PutField(object o, string name, object v)
        {
            PutField(Current, o, null, name, null, v);
        }

        public static void PutField(object o, string name, string desc, object v)
        {
            PutField(Current, o, null, name, desc, v);
        }

        public static void PutField(Vm vm, object o, string owner, string name, string desc, object v)
        {
            if (o == null) throw new NullReferenceException(name);
            var jo = o as JObject;
            if (jo == null) throw new MissingFieldException(name);
            string decl = vm != null ? vm.ResolveFieldOwner(owner ?? jo.Cls.Name, name, desc) : null;
            if (decl != null)
            {
                jo.SetField(ScopedFieldKey(decl, name, desc), v);
                return;
            }
            string key = desc == null ? (FindKey(jo.Fields, name) ?? FieldKey(name, "")) : FieldKey(name, desc);
            jo.SetField(key, v);
        }

        internal static object GetFieldFast(object o, string scopedKey, string fallbackKey)
        {
            if (o == null) throw new NullReferenceException(fallbackKey);
            var jo = o as JObject;
            if (jo == null) throw new MissingFieldException(fallbackKey);
            string key = scopedKey ?? fallbackKey;
            if (ReferenceEquals(key, jo.LastFieldKey)) return jo.LastFieldValue;
            object v;
            if (scopedKey != null && jo.Fields.TryGetValue(scopedKey, out v))
            {
                jo.LastFieldKey = scopedKey;
                jo.LastFieldValue = v;
                return v;
            }
            if (jo.Fields.TryGetValue(fallbackKey, out v))
            {
                jo.LastFieldKey = fallbackKey;
                jo.LastFieldValue = v;
                return v;
            }
            return null;
        }

        internal static void PutFieldFast(object o, string scopedKey, string fallbackKey, object v)
        {
            if (o == null) throw new NullReferenceException(fallbackKey);
            var jo = o as JObject;
            if (jo == null) throw new MissingFieldException(fallbackKey);
            jo.SetField(scopedKey ?? fallbackKey, v);
        }

        internal object InvokeMethodFast(JMethod m, object recv, object[] args)
        {
            NormalizeArgs(m.Desc, args);
            // Interpreted call sites with a cached target come through here, not InvokeStaticInternal,
            // so the level-placement diagnostics hook in at this point too.
            string owner = m.Owner != null ? m.Owner.Name : null;
            bool levelLoad = owner == "dp" && m.Name == "a" && m.Desc == "(Ljava/lang/String;)Z";
            bool prevDiag = _diagLevel;
            if (levelLoad)
            {
                _diagLevel = true;
                Log("[Diag] level load start: " + (args.Length > 0 ? args[0] : null));
            }
            if (_diagLevel && owner == "cp" && m.Name == "a" && recv is JObject)
                LogPlacement((JObject)recv, m.Desc, args);
            EnterGil();
            try
            {
                MaybeYield();
                return Exec.Run(this, m, MakeLocals(m, recv, args));
            }
            finally
            {
                ExitGil();
                if (levelLoad)
                {
                    Log("[Diag] level load end");
                    _diagLevel = prevDiag;
                }
            }
        }

        // One line per cp.a placement: the args, plus the bird and block counts before the call.
        private static void LogPlacement(JObject cpo, string desc, object[] args)
        {
            object birds, blocks;
            cpo.Fields.TryGetValue("cp.a:I", out birds);
            cpo.Fields.TryGetValue("cp.b:I", out blocks);
            Log("[Diag] cp.a" + desc + " args=" + string.Join(",", args) +
                " birdCount=" + (birds ?? "?") + " blockCount=" + (blocks ?? "?"));
        }

        // ---------- invocation ----------

        // ---------- interpreter lock ----------
        // Interpreted threads (Thread.start) and the UI thread share one VM. Only the holder of this lock
        // runs interpreted code. It is released by Thread.sleep and handed over now and then between calls,
        // so a game loop cannot starve the screen. A thread inside a synchronized block does not yield.
        // Dual-core execution is always on. Interpreted threads run in parallel across CPU cores
        // using per-class init locks, ConcurrentDictionary class caches/statics, and real per-object
        // Java monitors (Monitors.cs). The single-core GIL path is no longer selectable (const, not
        // a runtime toggle), so nothing can switch back to serializing bytecode.
        public const bool MultiCore = true;

        private static readonly System.Threading.SemaphoreSlim Gil = new System.Threading.SemaphoreSlim(1, 1);
        private static int _gilWaiting;
        private static int _yieldCounter;
        [ThreadStatic] private static int _gilDepth;
        [ThreadStatic] internal static int MonitorDepth;

        internal static bool GilHeldByThisThread { get { return MultiCore || _gilDepth > 0; } }

        internal static void EnterGil()
        {
            if (MultiCore) return;
            if (_gilDepth++ == 0) WaitGil();
        }

        internal static void ExitGil()
        {
            if (MultiCore) return;
            if (--_gilDepth == 0) Gil.Release();
        }

        private static void WaitGil()
        {
            System.Threading.Interlocked.Increment(ref _gilWaiting);
            try { Gil.Wait(); }
            finally { System.Threading.Interlocked.Decrement(ref _gilWaiting); }
        }

        internal static bool TryEnterGil(int timeoutMs)
        {
            if (MultiCore) return true;
            if (_gilDepth++ > 0) return true;
            System.Threading.Interlocked.Increment(ref _gilWaiting);
            bool acquired = false;
            try { acquired = Gil.Wait(timeoutMs); }
            finally { System.Threading.Interlocked.Decrement(ref _gilWaiting); }
            if (!acquired) _gilDepth--;
            return acquired;
        }

        // Hands the interpreter lock to a thread that is waiting for it (normally the UI thread
        // wanting to paint the next frame). Task.Delay(1).Wait() used to cost up to ~15 ms on
        // Windows because of the default timer granularity, which stalled the game loop on
        // Windows 10 Mobile. UWP has no System.Threading.Thread, so queue an empty thread-pool
        // work item and wait for it: that yields the CPU without going through a timer, giving
        // the waiter a chance to take the lock before we try to reacquire it.
        private static void YieldGil()
        {
            if (MultiCore) return;
            Gil.Release();
            System.Threading.Tasks.Task.Run(() => { }).Wait();
            WaitGil();
        }

        internal static void YieldIfWaiting()
        {
            if (MultiCore || SuppressYield || _gilDepth <= 0 || MonitorDepth != 0) return;
            if (System.Threading.Volatile.Read(ref _gilWaiting) == 0) return;
            YieldGil();
        }

        // Java Thread.yield() / Canvas.serviceRepaints(): really give up the CPU.
        // GameCanvas games don't take the interpreter lock to paint, so YieldIfWaiting()
        // was a no-op for them and their loop starved the UI thread at 100% CPU.
        // Task.Delay(0).Wait() also returned immediately. UWP has no Thread.Yield, so
        // queue an empty work item and block on it: the OS schedules other threads
        // (including the UI repaint) while this thread waits, without a timer delay.
        internal static void YieldThread()
        {
            if (SuppressYield || MonitorDepth != 0) return;
            // Plain Canvas paint needs the VM lock, so hand it over if the UI is
            // blocked on it. GameCanvas never takes the lock, so just give up the CPU.
            if (_gilDepth > 0 && System.Threading.Volatile.Read(ref _gilWaiting) > 0)
            {
                YieldGil();
                return;
            }
            System.Threading.Tasks.Task.Run(() => { }).Wait();
        }

        // Gives the lock up while blocked (sleep), if this thread holds it.
        internal static void ReleaseGilWhileBlocked()
        {
            if (!MultiCore && _gilDepth > 0) Gil.Release();
        }

        internal static void ReacquireGilAfterBlocking()
        {
            if (!MultiCore && _gilDepth > 0) WaitGil();
        }

        [ThreadStatic] internal static bool SuppressYield;

        // Called on method entry: hands the lock to a waiting thread every so often.
        private static void MaybeYield()
        {
            if (MultiCore || SuppressYield || _gilDepth <= 0 || MonitorDepth != 0) return;
            if (System.Threading.Volatile.Read(ref _gilWaiting) == 0) return;
            if ((++_yieldCounter & 255) != 0) return;
            YieldGil();
        }

        // Level-placement diagnostics. Only on while the game's level loader (dp.a) is running,
        // so the log shows exactly which objects are placed and with what scale.
        [ThreadStatic] private static bool _diagLevel;

        public object InvokeStaticInternal(string owner, string name, string desc, object[] args)
        {
            NormalizeArgs(desc, args);
            bool levelLoad = owner == "dp" && name == "a" && desc == "(Ljava/lang/String;)Z";
            bool prevDiag = _diagLevel;
            if (levelLoad)
            {
                _diagLevel = true;
                Log("[Diag] level load start: " + (args.Length > 0 ? args[0] : null));
            }
            EnterGil();
            try
            {
                MaybeYield();
                return InvokeStaticCore(owner, name, desc, args);
            }
            finally
            {
                ExitGil();
                if (levelLoad)
                {
                    Log("[Diag] level load end");
                    _diagLevel = prevDiag;
                }
            }
        }

        private object InvokeStaticCore(string owner, string name, string desc, object[] args)
        {
            if (owner == "java/lang/Enum" && name == "valueOf" && desc == "(Ljava/lang/Class;Ljava/lang/String;)Ljava/lang/Enum;")
            {
                var jcls = args[0] as JClassObj;
                string ename = args[1] as string;
                if (jcls == null || ename == null) throw new NullReferenceException("Enum.valueOf");
                var ec = Classes.Get(jcls.Name);
                if (ec != null)
                {
                    var vals = InvokeStaticCore(jcls.Name, "values", "()[L" + jcls.Name + ";", NoArgs) as object[];
                    if (vals != null)
                    {
                        foreach (var item in vals)
                        {
                            if (item != null && string.Equals(InvokeVirtualCore(182, item, "java/lang/Enum", "name", "()Ljava/lang/String;", NoArgs) as string, ename, StringComparison.Ordinal))
                                return item;
                        }
                    }
                }
                throw new HostJavaException("java/lang/IllegalArgumentException", "No enum constant " + jcls.DottedName + "." + ename);
            }
            var c = Classes.Get(owner);
            if (c != null)
            {
                EnsureInit(c);
                var m = FindMethod(c, name, desc);
                if (m == null) throw new MissingMethodException(owner + "." + name + desc);
                return Exec.Run(this, m, MakeLocals(m, null, args));
            }
            if (_diagLevel && owner == "java/lang/Math" && name == "min")
                Log("[Diag] Math.min" + desc + " " + string.Join(",", args));
            return HostBridge.InvokeStatic(this, owner, name, desc, args);
        }

        public object InvokeVirtualInternal(int op, object recv, string owner, string name, string desc, object[] args)
        {
            NormalizeArgs(desc, args);
            if (_diagLevel && owner == "cp" && name == "a" && recv is JObject)
            {
                // Log each placement with the count before it: the object is dropped when the count is at capacity.
                var cpo = (JObject)recv;
                object birds, blocks;
                cpo.Fields.TryGetValue("cp.a:I", out birds);
                cpo.Fields.TryGetValue("cp.b:I", out blocks);
                Log("[Diag] cp.a" + desc + " args=" + string.Join(",", args) +
                    " birdCount=" + (birds ?? "?") + " blockCount=" + (blocks ?? "?"));
            }
            EnterGil();
            try
            {
                MaybeYield();
                return InvokeVirtualCore(op, recv, owner, name, desc, args);
            }
            finally
            {
                ExitGil();
            }
        }

        internal bool TryInvokeVirtualInternal(int timeoutMs, int op, object recv, string owner, string name, string desc, object[] args, out object result)
        {
            NormalizeArgs(desc, args);
            if (!TryEnterGil(timeoutMs))
            {
                result = null;
                return false;
            }
            try
            {
                result = InvokeVirtualCore(op, recv, owner, name, desc, args);
                return true;
            }
            finally
            {
                ExitGil();
            }
        }

        private object InvokeVirtualCore(int op, object recv, string owner, string name, string desc, object[] args)
        {
            if (recv == null) throw new NullReferenceException(owner + "." + name);
            // getClass() and wait/notify/notifyAll are final in java.lang.Object.
            if (name == "getClass" && desc == "()Ljava/lang/Class;")
            {
                string rcn = HostBridge.RuntimeClassName(recv);
                var rc = Classes.Get(rcn);
                return JClassObj.Of(rcn, rc != null && rc.IsInterface);
            }
            if (Monitors.IsMonitorCall(name, desc)) return Monitors.Call(recv, name, args);
            var lam = recv as JLambda;
            if (lam != null && name == lam.SamName) return lam.Invoke(this, args);
            var jo = recv as JObject;
            if (jo != null)
            {
                // invokespecial (op 183) starts the lookup at the named owner, otherwise at the runtime class.
                var start = op == 183 ? Classes.Get(owner) : jo.Cls;
                if (start != null)
                {
                    var m = FindMethod(start, name, desc);
                    if (m != null) return Exec.Run(this, m, MakeLocals(m, recv, args));
                }
                if (name == "<init>")
                {
                    HostBridge.InitLibrarySuper(this, jo, owner, desc, args);
                    return null;
                }
                return HostBridge.InvokeVirtualOnObject(this, jo, owner, name, desc, args);
            }
            return HostBridge.InvokeVirtual(this, recv, owner, name, desc, args);
        }

        // ---------- type tests ----------

        public bool IsInstance(object o, string cn)
        {
            if (cn == "java/lang/Object") return true;
            var jo = o as JObject;
            if (jo != null) return IsSubclassName(jo.Cls, cn);
            return HostBridge.IsHostInstance(o, cn);
        }

        public bool IsSubclassName(JClass c, string cn)
        {
            bool cached;
            if (c.SubtypeCache.TryGetValue(cn, out cached)) return cached;
            bool found = false;
            for (var k = c; k != null && !found; k = k.Super)
            {
                if (k.Name == cn) { found = true; break; }
                foreach (var i in k.Interfaces)
                {
                    if (i == cn) { found = true; break; }
                    var ic = Classes.Get(i);
                    if (ic != null && IsSubclassName(ic, cn)) { found = true; break; }
                }
                // a library superclass at the top of the chain (e.g. RuntimeException)
                if (!found && k.Super == null && k.SuperName != null && HostBridge.LibraryIsA(k.SuperName, cn)) found = true;
            }
            c.SubtypeCache[cn] = found;
            return found;
        }

        // Handler pc for an exception thrown at `at`, or -1.
        public int FindHandler(JMethod m, int at, object ex)
        {
            foreach (var h in m.Handlers)
            {
                if (at >= h[0] && at < h[1])
                {
                    if (h[3] == 0 || IsInstance(ex, ClassParser.ClassName(m.Owner.Cp, h[3]))) return h[2];
                }
            }
            return -1;
        }
    }
}
