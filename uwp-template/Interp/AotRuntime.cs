// Runtime helpers and binder for AOT-compiled CLDC system classes (SystemClassesAot.g.cs).
// Pure C# 7.3 with zero reflection or dynamic codegen, safe for UWP / .NET Native ARM.
using System;
using System.Collections.Generic;
using System.Threading;

namespace MicroEmu.Interp
{
    public static partial class AotSystemClasses
    {
        public static bool Enabled = true;
        public static int BoundCount;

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
                Func<Vm, Slot[], object> fn;
                if (Methods.TryGetValue(cls.Name + "." + m.Name + m.Desc, out fn))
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
        public static object NewObj(Vm vm, string owner)
        {
            var c = vm.Classes.Get(owner);
            if (c != null)
            {
                vm.EnsureInit(c);
                return vm.NewObject(c);
            }
            return new Uninit(owner);
        }

        public static int ArrayLen(object arr)
        {
            if (arr == null) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", "arraylength"));
            if (arr is Array a) return a.Length;
            throw new InvalidOperationException("arraylength on " + arr.GetType().Name);
        }

        public static object CheckCast(Vm vm, object o, string target)
        {
            if (o != null && !vm.IsInstance(o, target))
                throw new JavaThrow(new JThrowable("java/lang/ClassCastException", target));
            return o;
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

        public static object InvStatic(Vm vm, string owner, string name, string desc, object[] args)
        {
            return vm.InvokeStaticInternal(owner, name, desc, args);
        }

        public static object InvVirtual(Vm vm, int op, object recv, string owner, string name, string desc, object[] args)
        {
            return vm.InvokeVirtualInternal(op, recv, owner, name, desc, args);
        }

        public static object InvSpecial(Vm vm, Slot[] s, int sp, Slot[] l, object recv, string owner, string name, string desc, object[] args)
        {
            if (name == "<init>" && recv is Uninit u)
            {
                object host = HostBridge.NewLibrary(vm, u.Cls, desc, args);
                Vm.ReplaceRef(s, sp, l, recv, host);
                return null;
            }
            return vm.InvokeVirtualInternal(183, recv, owner, name, desc, args);
        }
    }
}
