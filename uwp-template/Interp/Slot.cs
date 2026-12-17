// Tagged slot used for interpreter locals and operand stack entries. A primitive
// lives in the struct itself, so bytecode arithmetic never allocates a boxed
// Integer/Float/Double. Object references live in O.
using System;

namespace MicroEmu.Interp
{
    public struct Slot
    {
        public object O;
        public long N;
        public double D;
        public byte T; // Slots.Obj / Int / Long / Float / Double
    }

    internal static class Slots
    {
        public const byte TObj = 0, TInt = 1, TLong = 2, TFloat = 3, TDouble = 4;

        public static Slot MakeObj(object v) { var s = new Slot { O = v, T = TObj }; return s; }
        public static Slot MakeInt(int v) { var s = new Slot { N = v, T = TInt }; return s; }
        public static Slot MakeLong(long v) { var s = new Slot { N = v, T = TLong }; return s; }
        public static Slot MakeFloat(float v) { var s = new Slot { D = v, T = TFloat }; return s; }
        public static Slot MakeDouble(double v) { var s = new Slot { D = v, T = TDouble }; return s; }

        public static void SetObj(Slot[] a, int i, object v) { a[i] = MakeObj(v); }
        public static void SetInt(Slot[] a, int i, int v) { a[i] = MakeInt(v); }
        public static void SetLong(Slot[] a, int i, long v) { a[i] = MakeLong(v); }
        public static void SetFloat(Slot[] a, int i, float v) { a[i] = MakeFloat(v); }
        public static void SetDouble(Slot[] a, int i, double v) { a[i] = MakeDouble(v); }

        public static object Obj(Slot x)
        {
            switch (x.T)
            {
                case TInt: return Vm.Box((int)x.N);
                case TLong: return x.N;
                case TFloat: return (float)x.D;
                case TDouble: return x.D;
                default: return x.O;
            }
        }

        public static int Int(Slot x) { return x.T == TInt ? (int)x.N : Vm.AsInt(x.O); }
        public static long Long(Slot x)
        {
            switch (x.T)
            {
                case TLong: return x.N;
                case TInt: return x.N;
                case TFloat: return (long)(float)x.D;
                case TDouble: return (long)x.D;
                default: return Vm.AsLong(x.O);
            }
        }
        public static float Float(Slot x)
        {
            switch (x.T)
            {
                case TFloat: return (float)x.D;
                case TDouble: return (float)x.D;
                case TInt: return x.N;
                case TLong: return x.N;
                default: return Vm.AsFloat(x.O);
            }
        }
        public static double Double(Slot x)
        {
            switch (x.T)
            {
                case TDouble: return x.D;
                case TFloat: return x.D;
                case TInt: return x.N;
                case TLong: return x.N;
                default: return Vm.AsDouble(x.O);
            }
        }

        public static void Clear(Slot[] a, int len)
        {
            for (int i = 0; i < len && i < a.Length; i++) a[i] = default(Slot);
        }
    }
}
