// Port of interp/Exec.java, DataOps.java, Ops.java and Flow.java: the opcode loop, one interpreted method per call.
// Values are boxed like the Java version: int, long, float, double, string, JObject, arrays, JThrowable, null.
// Single-threaded: monitorenter/monitorexit are no-ops for now.
using System;
using System.Collections.Generic;

namespace MicroEmu.Interp
{
    internal sealed class Frame
    {
        public readonly JMethod M;
        public readonly byte[] Code;
        public readonly object[] Cp;
        public readonly int[] Tags;
        public readonly object[] Locals;
        public readonly object[] Stack;
        public int Sp;
        public int Pc;
        public int Ipc;
        public bool Returned;
        public object Ret;

        public Frame(JMethod m, object[] locals)
        {
            M = m;
            Code = m.Code;
            Cp = m.Owner.Cp;
            Tags = m.Owner.Tags;
            Locals = locals;
            Stack = new object[m.MaxStack + 4];
        }

        public void Push(object v) { Stack[Sp++] = v; }
        public object Pop() { return Stack[--Sp]; }
        public int PopI() { return Vm.AsInt(Stack[--Sp]); }
    }

    public static class Exec
    {
        public static object Run(Vm vm, JMethod m, object[] locals)
        {
            var f = new Frame(m, locals);
            while (!f.Returned)
            {
                if (vm.Stopped) throw new VmStoppedException();
                f.Ipc = f.Pc;
                try
                {
                    int op = f.Code[f.Pc] & 0xff;
                    if (op <= 152) DataStep(f, op);
                    else FlowStep(vm, f, op);
                }
                catch (Exception t)
                {
                    object ex = ExceptionValue(t);
                    if (ex == null) throw;
                    int h = vm.FindHandler(m, f.Ipc, ex);
                    if (h < 0)
                    {
                        var jt = t as JavaThrow;
                        if (jt == null) jt = new JavaThrow(ex);
                        if (string.IsNullOrEmpty(jt.Detail))
                        {
                            jt.Detail = FormatFrameDetail(f);
                            Vm.Log("[VM] Uncaught " + jt.Message + " at " + m.Owner.Name + "." + m.Name + " | " + jt.Detail);
                        }
                        jt.AddFrame(m.Owner.Name + "." + m.Name + m.Desc + " (pc=" + f.Ipc + ")");
                        throw jt;
                    }
                    f.Sp = 0;
                    f.Push(ex);
                    f.Pc = h;
                }
            }
            return f.Ret;
        }

        private static string FormatFrameDetail(Frame f)
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                int op = f.Ipc >= 0 && f.Ipc < f.Code.Length ? (f.Code[f.Ipc] & 0xff) : -1;
                sb.Append("op=").Append(op).Append(" pc=").Append(f.Ipc);
                int lo = Math.Max(0, f.Ipc - 12);
                int hi = Math.Min(f.Code.Length, f.Ipc + 8);
                sb.Append(" bytes=[");
                for (int i = lo; i < hi; i++)
                {
                    if (i > lo) sb.Append(' ');
                    if (i == f.Ipc) sb.Append('*');
                    sb.Append(f.Code[i].ToString("X2"));
                }
                sb.Append("] sp=").Append(f.Sp);
                if (f.Sp > 0)
                {
                    sb.Append(" stack=[");
                    int start = Math.Max(0, f.Sp - 4);
                    for (int i = start; i < f.Sp; i++)
                    {
                        if (i > start) sb.Append(", ");
                        sb.Append(DescribeVal(f.Stack[i]));
                    }
                    sb.Append(']');
                }
                if (f.Locals != null && f.Locals.Length > 0)
                {
                    sb.Append(" locals=[");
                    int n = Math.Min(12, f.Locals.Length);
                    for (int i = 0; i < n; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(i).Append(':').Append(DescribeVal(f.Locals[i]));
                    }
                    sb.Append(']');
                }
                var refs = new System.Text.StringBuilder();
                for (int i = lo; i + 2 < hi; i++)
                {
                    int bop = f.Code[i] & 0xff;
                    if (bop >= 178 && bop <= 185)
                    {
                        int idx = U2(f.Code, i + 1);
                        if (idx > 0 && idx < f.Tags.Length)
                        {
                            if (bop <= 181 && f.Tags[idx] == 9)
                            {
                                FieldRef fr = FieldRefAt(f, idx);
                                if (refs.Length > 0) refs.Append(", ");
                                refs.Append('@').Append(i).Append(':').Append(fr.Owner).Append('.').Append(fr.Name).Append(':').Append(fr.Desc);
                            }
                            else if (bop >= 182 && (f.Tags[idx] == 10 || f.Tags[idx] == 11))
                            {
                                MemberRef mr = MemberRefAt(f, idx);
                                if (refs.Length > 0) refs.Append(", ");
                                refs.Append('@').Append(i).Append(':').Append(mr.Owner).Append('.').Append(mr.Name).Append(mr.Desc);
                            }
                        }
                    }
                }
                if (refs.Length > 0) sb.Append(" refs=[").Append(refs).Append(']');
                return sb.ToString();
            }
            catch { return ""; }
        }

        private static string DescribeVal(object v)
        {
            if (v == null) return "null";
            var jo = v as JObject;
            if (jo != null) return jo.Cls.Name;
            var arr = v as Array;
            if (arr != null) return v.GetType().Name + "(" + arr.Length + ")";
            if (v is string) return "\"" + ((string)v).Replace("\n", "\\n") + "\"";
            return v.ToString();
        }

        private static readonly System.Collections.Generic.HashSet<string> _loggedVmWarnings = new System.Collections.Generic.HashSet<string>();

        private static void LogOnce(string tag, string msg)
        {
            string key = tag + msg;
            lock (_loggedVmWarnings)
            {
                if (_loggedVmWarnings.Count > 256 || !_loggedVmWarnings.Add(key)) return;
            }
            Vm.Log(tag + msg);
        }

        // Converts a .NET exception to the Java exception object the bytecode sees.
        private static object ExceptionValue(Exception t)
        {
            var jt = t as JavaThrow;
            if (jt != null) return jt.Obj;
            // A library member this interpreter does not implement yet: catchable, so a program can continue.
            if (t is MissingMethodException) { LogOnce("[VM] NoSuchMethod: ", t.Message); return new JThrowable("java/lang/NoSuchMethodError", t.Message); }
            if (t is NullReferenceException) return new JThrowable("java/lang/NullPointerException", null);
            if (t is IndexOutOfRangeException) return new JThrowable("java/lang/ArrayIndexOutOfBoundsException", t.Message);
            if (t is DivideByZeroException) return new JThrowable("java/lang/ArithmeticException", "/ by zero");
            // .NET range errors come from String operations (substring, getChars, ...), which Java reports this way.
            if (t is ArgumentOutOfRangeException) return new JThrowable("java/lang/StringIndexOutOfBoundsException", t.Message);
            if (t is ArgumentException) return new JThrowable("java/lang/IllegalArgumentException", t.Message);
            if (t is FormatException || t is OverflowException) return new JThrowable("java/lang/NumberFormatException", t.Message);
            if (t is NotSupportedException) { LogOnce("[VM] Unsupported: ", t.Message); return new JThrowable("java/lang/UnsupportedOperationException", t.Message); }
            if (t is System.Threading.SynchronizationLockException) return new JThrowable("java/lang/IllegalMonitorStateException", t.Message);
            if (t is TypeLoadException) return new JThrowable("java/lang/ClassNotFoundException", t.Message);
            if (t is System.IO.FileNotFoundException) return new JThrowable("java/io/FileNotFoundException", t.Message);
            if (t is System.IO.EndOfStreamException) return new JThrowable("java/io/EOFException", t.Message);
            if (t is System.IO.InvalidDataException) return new JThrowable("java/lang/IllegalArgumentException", t.Message);
            if (t is System.IO.IOException || t is System.Net.Http.HttpRequestException || t is System.Threading.Tasks.TaskCanceledException || t is TimeoutException)
                return new JThrowable("java/io/IOException", t.Message);
            if (t is InvalidCastException) return new JThrowable("java/lang/ClassCastException", t.Message);
            var hj = t as HostJavaException;
            if (hj != null) return new JThrowable(hj.ClassName, hj.Message);
            return null;
        }

        // ---------- data opcodes (0..152) ----------

        private static void DataStep(Frame f, int op)
        {
            object[] s = f.Stack;
            object[] l = f.Locals;
            byte[] c = f.Code;
            int pc = f.Pc;
            switch (op)
            {
                case 0: f.Pc++; return;
                case 1: f.Push(null); f.Pc++; return;
                case 2: case 3: case 4: case 5: case 6: case 7: case 8:
                    f.Push(op - 3); f.Pc++; return;
                case 9: case 10: f.Push((long)(op - 9)); f.Pc++; return;
                case 11: case 12: case 13: f.Push((float)(op - 11)); f.Pc++; return;
                case 14: case 15: f.Push((double)(op - 14)); f.Pc++; return;
                case 16: f.Push((int)(sbyte)c[pc + 1]); f.Pc += 2; return;
                case 17: f.Push((int)S16(c, pc + 1)); f.Pc += 3; return;
                case 18: f.Push(ClassParser.Constant(f.Cp, f.Tags, c[pc + 1] & 0xff)); f.Pc += 2; return;
                case 19: case 20: f.Push(ClassParser.Constant(f.Cp, f.Tags, U2(c, pc + 1))); f.Pc += 3; return;
                // loads
                case 21: case 22: case 23: case 24: case 25:
                    f.Push(l[c[pc + 1] & 0xff]); f.Pc += 2; return;
                case 26: case 27: case 28: case 29: case 30: case 31: case 32: case 33:
                case 34: case 35: case 36: case 37: case 38: case 39: case 40: case 41:
                case 42: case 43: case 44: case 45:
                    f.Push(l[(op - 26) & 3]); f.Pc++; return;
                // array loads
                case 46: { int i = f.PopI(); var a = (int[])f.Pop(); f.Push(a[i]); f.Pc++; return; }
                case 47: { int i = f.PopI(); var a = (long[])f.Pop(); f.Push(a[i]); f.Pc++; return; }
                case 48: { int i = f.PopI(); var a = (float[])f.Pop(); f.Push(a[i]); f.Pc++; return; }
                case 49: { int i = f.PopI(); var a = (double[])f.Pop(); f.Push(a[i]); f.Pc++; return; }
                case 50: { int i = f.PopI(); var a = (object[])f.Pop(); f.Push(a[i]); f.Pc++; return; }
                case 51: { int i = f.PopI(); var a = (byte[])f.Pop(); f.Push((int)(sbyte)a[i]); f.Pc++; return; }
                case 52: { int i = f.PopI(); var a = (char[])f.Pop(); f.Push((int)a[i]); f.Pc++; return; }
                case 53: { int i = f.PopI(); var a = (short[])f.Pop(); f.Push((int)a[i]); f.Pc++; return; }
                // local stores
                case 54: case 55: case 56: case 57: case 58:
                    l[c[pc + 1] & 0xff] = f.Pop(); f.Pc += 2; return;
                case 59: case 60: case 61: case 62: case 63: case 64: case 65: case 66:
                case 67: case 68: case 69: case 70: case 71: case 72: case 73: case 74:
                case 75: case 76: case 77: case 78:
                    l[(op - 59) & 3] = f.Pop(); f.Pc++; return;
                // array stores
                case 79: { object v = f.Pop(); int i = f.PopI(); var a = (int[])f.Pop(); a[i] = Vm.AsInt(v); f.Pc++; return; }
                case 80: { object v = f.Pop(); int i = f.PopI(); var a = (long[])f.Pop(); a[i] = Vm.AsLong(v); f.Pc++; return; }
                case 81: { object v = f.Pop(); int i = f.PopI(); var a = (float[])f.Pop(); a[i] = Vm.AsFloat(v); f.Pc++; return; }
                case 82: { object v = f.Pop(); int i = f.PopI(); var a = (double[])f.Pop(); a[i] = Vm.AsDouble(v); f.Pc++; return; }
                case 83: { object v = f.Pop(); int i = f.PopI(); var a = (object[])f.Pop(); a[i] = v; f.Pc++; return; }
                case 84: { object v = f.Pop(); int i = f.PopI(); var a = (byte[])f.Pop(); a[i] = unchecked((byte)Vm.AsInt(v)); f.Pc++; return; }
                case 85: { object v = f.Pop(); int i = f.PopI(); var a = (char[])f.Pop(); a[i] = unchecked((char)Vm.AsInt(v)); f.Pc++; return; }
                case 86: { object v = f.Pop(); int i = f.PopI(); var a = (short[])f.Pop(); a[i] = unchecked((short)Vm.AsInt(v)); f.Pc++; return; }
                // stack manipulation (long and double count as one category-2 entry)
                case 87: f.Sp--; f.Pc++; return;
                case 88: { object v = f.Pop(); if (!IsCat2(v)) f.Sp--; f.Pc++; return; }
                case 89: { object v1 = s[f.Sp - 1]; f.Push(v1); f.Pc++; return; }
                case 90: { object v1 = f.Pop(), v2 = f.Pop(); f.Push(v1); f.Push(v2); f.Push(v1); f.Pc++; return; }
                case 91:
                {
                    object v1 = f.Pop(), v2 = f.Pop();
                    if (IsCat2(v2)) { f.Push(v1); f.Push(v2); f.Push(v1); }
                    else { object v3 = f.Pop(); f.Push(v1); f.Push(v3); f.Push(v2); f.Push(v1); }
                    f.Pc++; return;
                }
                case 92:
                {
                    object v1 = f.Pop();
                    if (IsCat2(v1)) { f.Push(v1); f.Push(v1); }
                    else { object v2 = f.Pop(); f.Push(v2); f.Push(v1); f.Push(v2); f.Push(v1); }
                    f.Pc++; return;
                }
                case 93:
                {
                    object v1 = f.Pop();
                    if (IsCat2(v1)) { object v2 = f.Pop(); f.Push(v1); f.Push(v2); f.Push(v1); }
                    else { object v2 = f.Pop(), v3 = f.Pop(); f.Push(v2); f.Push(v1); f.Push(v3); f.Push(v2); f.Push(v1); }
                    f.Pc++; return;
                }
                case 94:
                {
                    object v1 = f.Pop();
                    if (IsCat2(v1))
                    {
                        object v2 = f.Pop();
                        if (IsCat2(v2)) { f.Push(v1); f.Push(v2); f.Push(v1); }
                        else { object v3 = f.Pop(); f.Push(v1); f.Push(v3); f.Push(v2); f.Push(v1); }
                    }
                    else
                    {
                        object v2 = f.Pop(), v3 = f.Pop();
                        if (IsCat2(v3)) { f.Push(v2); f.Push(v1); f.Push(v3); f.Push(v2); f.Push(v1); }
                        else { object v4 = f.Pop(); f.Push(v2); f.Push(v1); f.Push(v4); f.Push(v3); f.Push(v2); f.Push(v1); }
                    }
                    f.Pc++; return;
                }
                case 95: { object v1 = f.Pop(), v2 = f.Pop(); f.Push(v1); f.Push(v2); f.Pc++; return; }
                default:
                    if (op >= 96 && op <= 115)
                    {
                        object b = f.Pop(); object a = f.Pop();
                        f.Push(Arith((op - 96) / 4, (op - 96) % 4, a, b)); f.Pc++; return;
                    }
                    if (op >= 116 && op <= 119)
                    {
                        object a = f.Pop(); f.Push(Neg(op - 116, a)); f.Pc++; return;
                    }
                    if (op >= 120 && op <= 125)
                    {
                        int sh = f.PopI(); object a = f.Pop();
                        f.Push(Shift((op - 120) / 2, (op - 120) % 2, a, sh)); f.Pc++; return;
                    }
                    if (op >= 126 && op <= 131)
                    {
                        object b = f.Pop(); object a = f.Pop();
                        f.Push(BitOp((op - 126) / 2, (op - 126) % 2, a, b)); f.Pc++; return;
                    }
                    if (op == 132)
                    {
                        int idx = c[pc + 1] & 0xff;
                        l[idx] = Vm.AsInt(l[idx]) + (sbyte)c[pc + 2];
                        f.Pc += 3; return;
                    }
                    if (op >= 133 && op <= 147)
                    {
                        s[f.Sp - 1] = Conv(op, s[f.Sp - 1]); f.Pc++; return;
                    }
                    if (op >= 148 && op <= 152)
                    {
                        Compare(f, op); f.Pc++; return;
                    }
                    throw new InvalidOperationException("not a data opcode: " + op);
            }
        }

        private static void Compare(Frame f, int op)
        {
            object b = f.Pop(), a = f.Pop();
            int r;
            if (op == 148)
            {
                long x = Vm.AsLong(a), y = Vm.AsLong(b);
                r = x < y ? -1 : (x == y ? 0 : 1);
            }
            else if (op == 149 || op == 150)
            {
                float x = Vm.AsFloat(a), y = Vm.AsFloat(b);
                if (float.IsNaN(x) || float.IsNaN(y)) r = (op == 149) ? -1 : 1;
                else r = x < y ? -1 : (x == y ? 0 : 1);
            }
            else
            {
                double x = Vm.AsDouble(a), y = Vm.AsDouble(b);
                if (double.IsNaN(x) || double.IsNaN(y)) r = (op == 151) ? -1 : 1;
                else r = x < y ? -1 : (x == y ? 0 : 1);
            }
            f.Push(r);
        }

        // ---------- arithmetic helpers (Ops.java) ----------

        // k: 0 add, 1 sub, 2 mul, 3 div, 4 rem. t: 0 int, 1 long, 2 float, 3 double.
        private static object Arith(int k, int t, object a, object b)
        {
            switch (t)
            {
                case 0:
                {
                    int x = Vm.AsInt(a), y = Vm.AsInt(b);
                    switch (k)
                    {
                        case 0: return unchecked(x + y);
                        case 1: return unchecked(x - y);
                        case 2: return unchecked(x * y);
                        case 3: return x / y;
                        default: return x % y;
                    }
                }
                case 1:
                {
                    long x = Vm.AsLong(a), y = Vm.AsLong(b);
                    switch (k)
                    {
                        case 0: return unchecked(x + y);
                        case 1: return unchecked(x - y);
                        case 2: return unchecked(x * y);
                        case 3: return x / y;
                        default: return x % y;
                    }
                }
                case 2:
                {
                    float x = Vm.AsFloat(a), y = Vm.AsFloat(b);
                    switch (k)
                    {
                        case 0: return x + y;
                        case 1: return x - y;
                        case 2: return x * y;
                        case 3: return x / y;
                        default: return x % y;
                    }
                }
                default:
                {
                    double x = Vm.AsDouble(a), y = Vm.AsDouble(b);
                    switch (k)
                    {
                        case 0: return x + y;
                        case 1: return x - y;
                        case 2: return x * y;
                        case 3: return x / y;
                        default: return x % y;
                    }
                }
            }
        }

        private static object Neg(int t, object a)
        {
            switch (t)
            {
                case 0: return unchecked(-Vm.AsInt(a));
                case 1: return unchecked(-Vm.AsLong(a));
                case 2: return -Vm.AsFloat(a);
                default: return -Vm.AsDouble(a);
            }
        }

        // kind: 0 shl, 1 shr, 2 ushr. t: 0 int, 1 long.
        private static object Shift(int kind, int t, object a, int s)
        {
            if (t == 0)
            {
                int x = Vm.AsInt(a);
                switch (kind)
                {
                    case 0: return x << s;
                    case 1: return x >> s;
                    default: return (int)((uint)x >> s);
                }
            }
            long lx = Vm.AsLong(a);
            switch (kind)
            {
                case 0: return lx << s;
                case 1: return lx >> s;
                default: return (long)((ulong)lx >> s);
            }
        }

        // kind: 0 and, 1 or, 2 xor. t: 0 int, 1 long.
        private static object BitOp(int kind, int t, object a, object b)
        {
            if (t == 0)
            {
                int x = Vm.AsInt(a), y = Vm.AsInt(b);
                switch (kind)
                {
                    case 0: return x & y;
                    case 1: return x | y;
                    default: return x ^ y;
                }
            }
            long lx = Vm.AsLong(a), ly = Vm.AsLong(b);
            switch (kind)
            {
                case 0: return lx & ly;
                case 1: return lx | ly;
                default: return lx ^ ly;
            }
        }

        private static object Conv(int op, object v)
        {
            switch (op)
            {
                case 133: return (long)Vm.AsInt(v);
                case 134: return (float)Vm.AsInt(v);
                case 135: return (double)Vm.AsInt(v);
                case 136: return unchecked((int)Vm.AsLong(v));
                case 137: return (float)Vm.AsLong(v);
                case 138: return (double)Vm.AsLong(v);
                case 139: return JavaF2I(Vm.AsFloat(v));
                case 140: return JavaF2L(Vm.AsFloat(v));
                case 141: return (double)Vm.AsFloat(v);
                case 142: return JavaD2I(Vm.AsDouble(v));
                case 143: return JavaD2L(Vm.AsDouble(v));
                case 144: return (float)Vm.AsDouble(v);
                case 145: return (int)unchecked((sbyte)Vm.AsInt(v));
                case 146: return (int)unchecked((char)Vm.AsInt(v));
                case 147: return (int)unchecked((short)Vm.AsInt(v));
                default: throw new InvalidOperationException("bad conversion " + op);
            }
        }

        // Java's float/double to int/long saturate and map NaN to 0. C# casts do not.
        private static int JavaF2I(float x) { return JavaD2I(x); }
        private static long JavaF2L(float x) { return JavaD2L(x); }
        private static int JavaD2I(double x)
        {
            if (double.IsNaN(x)) return 0;
            if (x >= int.MaxValue) return int.MaxValue;
            if (x <= int.MinValue) return int.MinValue;
            return (int)x;
        }
        private static long JavaD2L(double x)
        {
            if (double.IsNaN(x)) return 0L;
            if (x >= long.MaxValue) return long.MaxValue;
            if (x <= long.MinValue) return long.MinValue;
            return (long)x;
        }

        private static bool IsCat2(object v) { return v is long || v is double; }

        private static short S16(byte[] c, int i) { return unchecked((short)U2(c, i)); }
        private static int U2(byte[] c, int i) { return ((c[i] & 0xff) << 8) | (c[i + 1] & 0xff); }
        private static int S32(byte[] c, int i)
        {
            return (c[i] << 24) | ((c[i + 1] & 0xff) << 16) | ((c[i + 2] & 0xff) << 8) | (c[i + 3] & 0xff);
        }

        // ---------- control flow, fields, invocation and objects (opcodes 153..201) ----------

        private static void FlowStep(Vm vm, Frame f, int op)
        {
            byte[] c = f.Code;
            int pc = f.Pc, ipc = f.Ipc;
            switch (op)
            {
                case 153: case 154: case 155: case 156: case 157: case 158:
                {
                    int v = f.PopI();
                    Branch(f, CmpI(op - 153, v, 0), ipc, pc);
                    return;
                }
                case 159: case 160: case 161: case 162: case 163: case 164:
                {
                    int b = f.PopI(), a = f.PopI();
                    Branch(f, CmpI(op - 159, a, b), ipc, pc);
                    return;
                }
                case 165: case 166:
                {
                    object b = f.Pop(), a = f.Pop();
                    Branch(f, ReferenceEquals(a, b) == (op == 165), ipc, pc);
                    return;
                }
                case 167: f.Pc = ipc + S16(c, pc + 1); return;
                case 168: f.Push(ipc + 3); f.Pc = ipc + S16(c, pc + 1); return;
                case 169: f.Pc = Vm.AsInt(f.Locals[c[pc + 1] & 0xff]); return;
                case 170: // tableswitch
                {
                    int bas = (ipc + 4) & ~3;
                    int key = f.PopI();
                    int dflt = S32(c, bas), low = S32(c, bas + 4), high = S32(c, bas + 8);
                    int off = (key < low || key > high) ? dflt : S32(c, bas + 12 + 4 * (key - low));
                    f.Pc = ipc + off; return;
                }
                case 171: // lookupswitch
                {
                    int bas = (ipc + 4) & ~3;
                    int key = f.PopI();
                    int off = S32(c, bas);
                    int npairs = S32(c, bas + 4);
                    for (int i = 0; i < npairs; i++)
                    {
                        int p = bas + 8 + 8 * i;
                        if (S32(c, p) == key) { off = S32(c, p + 4); break; }
                    }
                    f.Pc = ipc + off; return;
                }
                case 172: case 173: case 174: case 175: case 176:
                    f.Ret = f.Pop(); f.Returned = true; return;
                case 177:
                    f.Returned = true; return;
                case 178: case 179: case 180: case 181:
                {
                    FieldRef fr = FieldRefAt(f, U2(c, pc + 1));
                    if (!fr.DeclResolved && (op == 180 || op == 181))
                    {
                        fr.DeclOwner = vm.ResolveFieldOwner(fr.Owner, fr.Name, fr.Desc);
                        fr.DeclResolved = true;
                    }
                    if (op == 178) f.Push(vm.GetStatic(fr.Owner, fr.Name, fr.Desc));
                    else if (op == 179) vm.PutStatic(fr.Owner, fr.Name, fr.Desc, f.Pop());
                    else if (op == 180) { object o = f.Pop(); f.Push(Vm.GetField(vm, o, fr.DeclOwner ?? fr.Owner, fr.Name, fr.Desc)); }
                    else { object v = f.Pop(); object o = f.Pop(); Vm.PutField(vm, o, fr.DeclOwner ?? fr.Owner, fr.Name, fr.Desc, v); }
                    f.Pc += 3; return;
                }
                case 182: case 183: case 184: case 185:
                {
                    MemberRef mr = MemberRefAt(f, U2(c, pc + 1));
                    var args = new object[mr.Params.Length];
                    for (int i = mr.Params.Length - 1; i >= 0; i--) args[i] = f.Pop();
                    object res = null;
                    if (op == 184)
                    {
                        res = vm.InvokeStaticInternal(mr.Owner, mr.Name, mr.Desc, args);
                    }
                    else
                    {
                        object recv = f.Pop();
                        if (op == 183 && mr.Name == "<init>" && recv is Uninit)
                        {
                            var u = (Uninit)recv;
                            object host = HostBridge.NewLibrary(vm, u.Cls, mr.Desc, args);
                            Vm.ReplaceRef(f.Stack, f.Sp, f.Locals, recv, host);
                        }
                        else
                        {
                            res = vm.InvokeVirtualInternal(op, recv, mr.Owner, mr.Name, mr.Desc, args);
                        }
                    }
                    if (!mr.Desc.EndsWith(")V", StringComparison.Ordinal)) f.Push(res);
                    f.Pc += (op == 185) ? 5 : 3;
                    return;
                }
                case 186:
                {
                    InvokeDynamic(vm, f, U2(c, pc + 1));
                    f.Pc += 5;
                    return;
                }
                case 187: // new
                {
                    ClassRef cr = ClassRefAt(vm, f, U2(c, pc + 1));
                    JClass k = cr.Resolve(vm);
                    if (k != null)
                    {
                        vm.EnsureInit(k);
                        f.Push(vm.NewObject(k));
                    }
                    else
                    {
                        f.Push(new Uninit(cr.Name));
                    }
                    f.Pc += 3; return;
                }
                case 188: // newarray
                {
                    int n = f.PopI();
                    f.Push(NewPrimArray(c[pc + 1] & 0xff, n));
                    f.Pc += 2; return;
                }
                case 189: // anewarray: element type is only used for casts, so object[] is enough here
                {
                    int n = f.PopI();
                    if (n < 0) throw new JavaThrow(new JThrowable("java/lang/NegativeArraySizeException", n.ToString()));
                    f.Push(new object[n]);
                    f.Pc += 3; return;
                }
                case 190: // arraylength
                {
                    object a = f.Pop();
                    if (a == null) throw new NullReferenceException("arraylength");
                    f.Push(((Array)a).Length);
                    f.Pc++; return;
                }
                case 191: // athrow
                {
                    object e = f.Pop();
                    if (e == null) throw new NullReferenceException("athrow");
                    throw new JavaThrow(e);
                }
                case 192: // checkcast
                {
                    string cn = ClassRefAt(vm, f, U2(c, pc + 1)).Name;
                    object o = f.Stack[f.Sp - 1];
                    if (o != null && !vm.IsInstance(o, cn)) throw new InvalidCastException(cn);
                    f.Pc += 3; return;
                }
                case 193: // instanceof
                {
                    string cn = ClassRefAt(vm, f, U2(c, pc + 1)).Name;
                    object o = f.Pop();
                    f.Push((o != null && vm.IsInstance(o, cn)) ? 1 : 0);
                    f.Pc += 3; return;
                }
                case 194: // monitorenter: acquires object monitor and tracks depth so GIL does not yield
                    Monitors.Enter(f.Pop()); Vm.MonitorDepth++; f.Pc++; return;
                case 195: // monitorexit
                    Monitors.Exit(f.Pop()); if (Vm.MonitorDepth > 0) Vm.MonitorDepth--; f.Pc++; return;
                case 196: // wide
                {
                    int op2 = c[pc + 1] & 0xff;
                    int idx = U2(c, pc + 2);
                    if (op2 == 132) { f.Locals[idx] = Vm.AsInt(f.Locals[idx]) + S16(c, pc + 4); f.Pc += 6; }
                    else if (op2 >= 21 && op2 <= 25) { f.Push(f.Locals[idx]); f.Pc += 4; }
                    else if (op2 >= 54 && op2 <= 58) { f.Locals[idx] = f.Pop(); f.Pc += 4; }
                    else if (op2 == 169) { f.Pc = Vm.AsInt(f.Locals[idx]); }
                    else throw new InvalidOperationException("bad wide opcode " + op2);
                    return;
                }
                case 197: // multianewarray
                {
                    string desc = ClassRefAt(vm, f, U2(c, pc + 1)).Name;
                    int dims = c[pc + 3] & 0xff;
                    var sizes = new int[dims];
                    for (int i = dims - 1; i >= 0; i--) sizes[i] = f.PopI();
                    f.Push(MultiArray(desc, sizes, 0));
                    f.Pc += 4; return;
                }
                case 198: case 199: // ifnull / ifnonnull
                {
                    object v = f.Pop();
                    Branch(f, (v == null) == (op == 198), ipc, pc);
                    return;
                }
                case 200: f.Pc = ipc + S32(c, pc + 1); return;
                case 201: f.Push(ipc + 5); f.Pc = ipc + S32(c, pc + 1); return;
                default:
                    throw new InvalidOperationException("unsupported opcode " + op + " at pc " + ipc);
            }
        }

        private static void Branch(Frame f, bool taken, int ipc, int pc)
        {
            if (taken) f.Pc = ipc + S16(f.Code, pc + 1);
            else f.Pc = pc + 3;
        }

        private static bool CmpI(int k, int a, int b)
        {
            switch (k)
            {
                case 0: return a == b;
                case 1: return a != b;
                case 2: return a < b;
                case 3: return a >= b;
                case 4: return a > b;
                default: return a <= b;
            }
        }

        private static object NewPrimArray(int atype, int n)
        {
            if (n < 0) throw new JavaThrow(new JThrowable("java/lang/NegativeArraySizeException", n.ToString()));
            switch (atype)
            {
                case 4: case 8: return new byte[n];   // boolean is stored as byte
                case 5: return new char[n];
                case 6: return new float[n];
                case 7: return new double[n];
                case 9: return new short[n];
                case 10: return new int[n];
                case 11: return new long[n];
                default: throw new InvalidOperationException("bad newarray type " + atype);
            }
        }

        private static object MultiArray(string desc, int[] sizes, int level)
        {
            string elem = desc.Substring(1);
            int n = sizes[level];
            if (n < 0) throw new JavaThrow(new JThrowable("java/lang/NegativeArraySizeException", n.ToString()));
            if (level == sizes.Length - 1)
            {
                switch (elem[0])
                {
                    case 'Z': case 'B': return new byte[n];
                    case 'C': return new char[n];
                    case 'S': return new short[n];
                    case 'I': return new int[n];
                    case 'J': return new long[n];
                    case 'F': return new float[n];
                    case 'D': return new double[n];
                    default: return new object[n];
                }
            }
            var arr = new object[n];
            for (int i = 0; i < n; i++) arr[i] = MultiArray(elem, sizes, level + 1);
            return arr;
        }

        // ---------- resolved constant-pool references (cached per method) ----------

        private sealed class FieldRef
        {
            public string Owner, Name, Desc;
            public string DeclOwner;
            public bool DeclResolved;
        }

        private sealed class MemberRef
        {
            public string Owner, Name, Desc;
            public string[] Params;
        }

        private sealed class ClassRef
        {
            public string Name;
            private JClass _jclass;
            private bool _resolved;

            public JClass Resolve(Vm vm)
            {
                if (!_resolved) { _jclass = vm.Classes.Get(Name); _resolved = true; }
                return _jclass;
            }
        }

        private static FieldRef FieldRefAt(Frame f, int idx)
        {
            var r = f.M.CpRefs[idx] as FieldRef;
            if (r == null)
            {
                var ref2 = (int[])f.Cp[idx];
                var nat = (int[])f.Cp[ref2[1]];
                r = new FieldRef { Owner = ClassParser.ClassName(f.Cp, ref2[0]), Name = (string)f.Cp[nat[0]], Desc = (string)f.Cp[nat[1]] };
                f.M.CpRefs[idx] = r;
            }
            return r;
        }

        private static MemberRef MemberRefAt(Frame f, int idx)
        {
            var r = f.M.CpRefs[idx] as MemberRef;
            if (r == null)
            {
                var ref2 = (int[])f.Cp[idx];
                var nat = (int[])f.Cp[ref2[1]];
                string desc = (string)f.Cp[nat[1]];
                r = new MemberRef
                {
                    Owner = ClassParser.ClassName(f.Cp, ref2[0]),
                    Name = (string)f.Cp[nat[0]],
                    Desc = desc,
                    Params = ClassParser.ParamDescs(desc),
                };
                f.M.CpRefs[idx] = r;
            }
            return r;
        }

        private static ClassRef ClassRefAt(Vm vm, Frame f, int idx)
        {
            var r = f.M.CpRefs[idx] as ClassRef;
            if (r == null)
            {
                r = new ClassRef { Name = ClassParser.ClassName(f.Cp, idx) };
                f.M.CpRefs[idx] = r;
            }
            return r;
        }

        private static void InvokeDynamic(Vm vm, Frame f, int idx)
        {
            var indy = (int[])f.Cp[idx];
            int bsmIdx = indy[0];
            var nat = (int[])f.Cp[indy[1]];
            string callName = (string)f.Cp[nat[0]];
            string callDesc = (string)f.Cp[nat[1]];
            string[] paramDescs = ClassParser.ParamDescs(callDesc);
            var args = new object[paramDescs.Length];
            for (int i = paramDescs.Length - 1; i >= 0; i--) args[i] = f.Pop();

            int[][] bsms = f.M.Owner.BootstrapMethods;
            if (bsms == null || bsmIdx < 0 || bsmIdx >= bsms.Length)
                throw new InvalidOperationException("missing BootstrapMethods for invokedynamic");
            int[] bsm = bsms[bsmIdx];
            var bsmMh = (int[])f.Cp[bsm[0]];
            var bsmMr = (int[])f.Cp[bsmMh[1]];
            var bsmNat = (int[])f.Cp[bsmMr[1]];
            string bsmOwner = ClassParser.ClassName(f.Cp, bsmMr[0]);
            string bsmName = (string)f.Cp[bsmNat[0]];

            if (bsmOwner == "java/lang/invoke/StringConcatFactory")
            {
                if (bsmName == "makeConcat")
                {
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < args.Length; i++) sb.Append(Libraries.Str(args[i]));
                    f.Push(sb.ToString());
                    return;
                }
                if (bsmName == "makeConcatWithConstants")
                {
                    string recipe = (string)f.Cp[(int)f.Cp[bsm[1]]];
                    var sb = new System.Text.StringBuilder();
                    int argI = 0, constI = 2;
                    for (int i = 0; i < recipe.Length; i++)
                    {
                        char ch = recipe[i];
                        if (ch == '\u0001') sb.Append(Libraries.Str(args[argI++]));
                        else if (ch == '\u0002') sb.Append(Libraries.Str(ClassParser.Constant(f.Cp, f.Tags, bsm[constI++])));
                        else sb.Append(ch);
                    }
                    f.Push(sb.ToString());
                    return;
                }
            }

            if (bsmOwner == "java/lang/invoke/LambdaMetafactory")
            {
                var implMh = (int[])f.Cp[bsm[2]];
                int refKind = implMh[0];
                var implMr = (int[])f.Cp[implMh[1]];
                var implNat = (int[])f.Cp[implMr[1]];
                string ret = callDesc.Substring(callDesc.IndexOf(')') + 1);
                string ifaceName = (ret.StartsWith("L", StringComparison.Ordinal) && ret.EndsWith(";", StringComparison.Ordinal))
                    ? ret.Substring(1, ret.Length - 2) : "java/lang/Object";
                string samDesc = (string)f.Cp[(int)f.Cp[bsm[1]]];
                f.Push(new JLambda
                {
                    InterfaceName = ifaceName,
                    SamName = callName,
                    SamDesc = samDesc,
                    RefKind = refKind,
                    TargetOwner = ClassParser.ClassName(f.Cp, implMr[0]),
                    TargetName = (string)f.Cp[implNat[0]],
                    TargetDesc = (string)f.Cp[implNat[1]],
                    Captured = args
                });
                return;
            }

            throw new NotSupportedException("invokedynamic bootstrap not supported: " + bsmOwner + "." + bsmName);
        }
    }

    public sealed class JLambda
    {
        public string InterfaceName;
        public string SamName;
        public string SamDesc;
        public int RefKind;
        public string TargetOwner;
        public string TargetName;
        public string TargetDesc;
        public object[] Captured;

        public object Invoke(Vm vm, object[] callArgs)
        {
            int capLen = Captured != null ? Captured.Length : 0;
            int callLen = callArgs != null ? callArgs.Length : 0;
            var all = new object[capLen + callLen];
            if (capLen > 0) Array.Copy(Captured, 0, all, 0, capLen);
            if (callLen > 0) Array.Copy(callArgs, 0, all, capLen, callLen);

            if (RefKind == 6) // REF_invokeStatic
            {
                return vm.InvokeStaticInternal(TargetOwner, TargetName, TargetDesc, all);
            }
            if (RefKind == 8) // REF_newInvokeSpecial
            {
                return vm.NewInstance(TargetOwner, TargetDesc, all);
            }
            // REF_invokeVirtual (5), REF_invokeSpecial (7), REF_invokeInterface (9)
            object recv = all[0];
            var rest = new object[all.Length - 1];
            Array.Copy(all, 1, rest, 0, rest.Length);
            int op = RefKind == 7 ? 183 : (RefKind == 9 ? 185 : 182);
            return vm.InvokeVirtualInternal(op, recv, TargetOwner, TargetName, TargetDesc, rest);
        }
    }
}
