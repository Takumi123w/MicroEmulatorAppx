// Runtime helpers and binder for AOT-compiled CLDC system classes (SystemClassesAot.g.cs).
// Pure C# 7.3 with zero reflection or dynamic codegen, safe for UWP / .NET Native ARM.
using System;
using System.Collections.Generic;
using System.Threading;

namespace MicroEmu.Interp
{
    // Per-VM inline-cache tables for AOT-compiled CLDC system classes.
    // Eliminates string dictionary lookups, class-hierarchy walks, and cross-VM stale state.
    internal sealed class AotCache
    {
        public readonly Exec.FieldRef[] Fields;
        public readonly Exec.MemberRef[] Members;
        public readonly string[] ClassNames;
        public readonly JClass[] Classes;

        public AotCache(Exec.FieldRef[] fields, Exec.MemberRef[] members, string[] classNames)
        {
            Fields = fields;
            Members = members;
            ClassNames = classNames;
            Classes = new JClass[classNames.Length];
        }
    }

    public static partial class AotSystemClasses
    {
        public static bool Enabled = true;
        public static int BoundCount;

        internal static AotCache GetCache(Vm vm)
        {
            var ac = Volatile.Read(ref vm.AotCache);
            if (ac != null) return ac;
            ac = CreateCache();
            return Interlocked.CompareExchange(ref vm.AotCache, ac, null) ?? ac;
        }

        // Bind AOT-compiled implementations onto every matching JMethod in cls.
        public static int BindClass(JClass cls)
        {
            if (!Enabled || cls == null) return 0;
            int count = 0;
            var methods = cls.Methods;
            for (int i = 0; i < methods.Count; i++)
            {
                var m = methods[i];
                if (m.Code == null || m.AotCompiled != null) continue;
                string key = cls.Name + "." + m.Name + m.Desc;
                Func<Vm, Slot[], object> fn = AotNativeRt.Lookup(key);
                if (fn != null || Methods.TryGetValue(key, out fn))
                {
                    m.AotCompiled = fn;
                    m.JitState = -1; // Already AOT-compiled; skip runtime JIT.
                    count++;
                }
            }
            if (count > 0) Interlocked.Add(ref BoundCount, count);
            return count;
        }

        public static int Bind(ClassTable table)
        {
            if (!Enabled || table == null) return 0;
            int count = 0;
            foreach (var cls in table.All)
                count += BindClass(cls);
            return count;
        }
    }

    internal static class AotRt
    {
        public static object NewObj(Vm vm, AotCache ac, int cid)
        {
            var c = Volatile.Read(ref ac.Classes[cid]);
            if (c == null)
            {
                string owner = ac.ClassNames[cid];
                c = vm.Classes.Get(owner);
                if (c == null) return new Uninit(owner);
                Volatile.Write(ref ac.Classes[cid], c);
            }
            if (!c.Initialized) vm.EnsureInit(c);
            return vm.NewObject(c);
        }

        public static int ArrayLen(object arr)
        {
            if (arr == null) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", "arraylength"));
            if (arr is Array a) return a.Length;
            throw new InvalidOperationException("arraylength on " + arr.GetType().Name);
        }

        public static object CheckCast(Vm vm, AotCache ac, int cid, object o)
        {
            if (o == null) return null;
            var jo = o as JObject;
            var c = Volatile.Read(ref ac.Classes[cid]);
            if (jo != null && c != null && ReferenceEquals(jo.Cls, c)) return o;
            string target = ac.ClassNames[cid];
            if (!vm.IsInstance(o, target))
                throw new JavaThrow(new JThrowable("java/lang/ClassCastException", target));
            return o;
        }

        public static int IsInstance(Vm vm, AotCache ac, int cid, object o)
        {
            if (o == null) return 0;
            var jo = o as JObject;
            var c = Volatile.Read(ref ac.Classes[cid]);
            if (jo != null && c != null && ReferenceEquals(jo.Cls, c)) return 1;
            return vm.IsInstance(o, ac.ClassNames[cid]) ? 1 : 0;
        }

        public static int IntDiv(int a, int b)
        {
            if (b == 0) throw new JavaThrow(new JThrowable("java/lang/ArithmeticException", "/ by zero"));
            return b == -1 && a == int.MinValue ? int.MinValue : a / b;
        }

        public static int IntRem(int a, int b)
        {
            if (b == 0) throw new JavaThrow(new JThrowable("java/lang/ArithmeticException", "/ by zero"));
            return b == -1 && a == int.MinValue ? 0 : a % b;
        }

        public static long LongDiv(long a, long b)
        {
            if (b == 0L) throw new JavaThrow(new JThrowable("java/lang/ArithmeticException", "/ by zero"));
            return b == -1L && a == long.MinValue ? long.MinValue : a / b;
        }

        public static long LongRem(long a, long b)
        {
            if (b == 0L) throw new JavaThrow(new JThrowable("java/lang/ArithmeticException", "/ by zero"));
            return b == -1L && a == long.MinValue ? 0L : a % b;
        }

        public static int CmpDouble(double a, double b, int nanResult)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return nanResult;
            return a < b ? -1 : (a > b ? 1 : 0);
        }

        public static object WrapException(Exception ex)
        {
            var jt = ex as JavaThrow;
            if (jt != null) return jt.Obj;
            if (ex is NullReferenceException) return new JThrowable("java/lang/NullPointerException", ex.Message);
            if (ex is IndexOutOfRangeException) return new JThrowable("java/lang/ArrayIndexOutOfBoundsException", ex.Message);
            if (ex is DivideByZeroException) return new JThrowable("java/lang/ArithmeticException", ex.Message);
            if (ex is InvalidCastException) return new JThrowable("java/lang/ClassCastException", ex.Message);
            if (ex is OverflowException) return new JThrowable("java/lang/ArithmeticException", ex.Message);
            if (ex is ArgumentException) return new JThrowable("java/lang/IllegalArgumentException", ex.Message);
            return new JThrowable("java/lang/RuntimeException", ex.GetType().Name + ": " + ex.Message);
        }

        public static Slot FromObj(object v, string retDesc)
        {
            if (retDesc == "I" || retDesc == "Z" || retDesc == "B" || retDesc == "S" || retDesc == "C")
                return Slots.MakeInt(Vm.AsInt(v));
            if (retDesc == "J") return Slots.MakeLong(Vm.AsLong(v));
            if (retDesc == "F") return Slots.MakeFloat(Vm.AsFloat(v));
            if (retDesc == "D") return Slots.MakeDouble(Vm.AsDouble(v));
            return Slots.MakeObj(v);
        }

        public static object InvStatic(Vm vm, Exec.MemberRef mr, object[] args)
        {
            return Exec.InvokeStaticFromJit(vm, mr, args);
        }

        public static object InvVirtual(Vm vm, int op, Exec.MemberRef mr, object recv, object[] args)
        {
            return Exec.InvokeVirtualFromJit(vm, op, mr, recv, args);
        }

        public static object InvSpecial(Vm vm, Exec.MemberRef mr, Slot[] s, int sp, Slot[] l, object recv, object[] args)
        {
            if (mr.Name == "<init>" && recv is Uninit u)
            {
                object host = HostBridge.NewLibrary(vm, u.Cls, mr.Desc, args);
                Vm.ReplaceRef(s, sp, l, recv, host);
                return null;
            }
            return Exec.InvokeVirtualFromJit(vm, 183, mr, recv, args);
        }
    }
}
