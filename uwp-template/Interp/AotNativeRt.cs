// Direct C# 7.3 fast-path bindings for the hottest decompiled rt.jar classes.
// Wired ahead of SystemClassesAot.g.cs so Vector, StringBuffer, Random, Hashtable,
// ByteArrayInputStream, and ByteArrayOutputStream execute directly on JObject.FieldSlots
// with zero RentStack, zero RentArgs, zero InvokeMethodFast, and zero object[] boxing.
// 100% pure C# 7.3 (zero reflection / dynamic codegen, safe for UWP / .NET Native ARM).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;

namespace MicroEmu.Interp
{
    internal static class AotNativeRt
    {
        private static readonly Dictionary<string, Func<Vm, Slot[], object>> NativeMethods =
            new Dictionary<string, Func<Vm, Slot[], object>>(StringComparer.Ordinal)
        {
            // java/util/Vector
            { "java/util/Vector.<init>()V", Vector_Init0 },
            { "java/util/Vector.<init>(I)V", Vector_Init1 },
            { "java/util/Vector.<init>(II)V", Vector_Init2 },
            { "java/util/Vector.size()I", Vector_Size },
            { "java/util/Vector.isEmpty()Z", Vector_IsEmpty },
            { "java/util/Vector.capacity()I", Vector_Capacity },
            { "java/util/Vector.elementAt(I)Ljava/lang/Object;", Vector_ElementAt },
            { "java/util/Vector.get(I)Ljava/lang/Object;", Vector_ElementAt },
            { "java/util/Vector.firstElement()Ljava/lang/Object;", Vector_FirstElement },
            { "java/util/Vector.lastElement()Ljava/lang/Object;", Vector_LastElement },
            { "java/util/Vector.setElementAt(Ljava/lang/Object;I)V", Vector_SetElementAt },
            { "java/util/Vector.set(ILjava/lang/Object;)Ljava/lang/Object;", Vector_Set },
            { "java/util/Vector.addElement(Ljava/lang/Object;)V", Vector_AddElement },
            { "java/util/Vector.add(Ljava/lang/Object;)Z", Vector_Add },
            { "java/util/Vector.removeElementAt(I)V", Vector_RemoveElementAt },
            { "java/util/Vector.removeAllElements()V", Vector_RemoveAllElements },
            { "java/util/Vector.clear()V", Vector_RemoveAllElements },
            { "java/util/Vector.ensureCapacity(I)V", Vector_EnsureCapacity },

            // java/lang/StringBuffer
            { "java/lang/StringBuffer.<init>()V", Sb_Init0 },
            { "java/lang/StringBuffer.<init>(I)V", Sb_Init1 },
            { "java/lang/StringBuffer.<init>(Ljava/lang/String;)V", Sb_InitStr },
            { "java/lang/StringBuffer.length()I", Sb_Length },
            { "java/lang/StringBuffer.capacity()I", Sb_Capacity },
            { "java/lang/StringBuffer.charAt(I)C", Sb_CharAt },
            { "java/lang/StringBuffer.setCharAt(IC)V", Sb_SetCharAt },
            { "java/lang/StringBuffer.setLength(I)V", Sb_SetLength },
            { "java/lang/StringBuffer.append(Ljava/lang/String;)Ljava/lang/StringBuffer;", Sb_AppendStr },
            { "java/lang/StringBuffer.append(C)Ljava/lang/StringBuffer;", Sb_AppendChar },
            { "java/lang/StringBuffer.append(I)Ljava/lang/StringBuffer;", Sb_AppendInt },
            { "java/lang/StringBuffer.append(J)Ljava/lang/StringBuffer;", Sb_AppendLong },
            { "java/lang/StringBuffer.append(Z)Ljava/lang/StringBuffer;", Sb_AppendBool },
            { "java/lang/StringBuffer.append(F)Ljava/lang/StringBuffer;", Sb_AppendFloat },
            { "java/lang/StringBuffer.append(D)Ljava/lang/StringBuffer;", Sb_AppendDouble },
            { "java/lang/StringBuffer.append([CII)Ljava/lang/StringBuffer;", Sb_AppendCharsRange },
            { "java/lang/StringBuffer.append([C)Ljava/lang/StringBuffer;", Sb_AppendChars },
            { "java/lang/StringBuffer.toString()Ljava/lang/String;", Sb_ToString },
            { "java/lang/StringBuffer.reverse()Ljava/lang/StringBuffer;", Sb_Reverse },
            { "java/lang/StringBuffer.deleteCharAt(I)Ljava/lang/StringBuffer;", Sb_DeleteCharAt },

            // java/util/Random
            { "java/util/Random.<init>(J)V", Rnd_InitSeed },
            { "java/util/Random.setSeed(J)V", Rnd_SetSeed },
            { "java/util/Random.next(I)I", Rnd_Next },
            { "java/util/Random.nextInt()I", Rnd_NextInt0 },
            { "java/util/Random.nextInt(I)I", Rnd_NextInt1 },
            { "java/util/Random.nextLong()J", Rnd_NextLong },
            { "java/util/Random.nextBoolean()Z", Rnd_NextBoolean },
            { "java/util/Random.nextFloat()F", Rnd_NextFloat },
            { "java/util/Random.nextDouble()D", Rnd_NextDouble },

            // java/io/ByteArrayInputStream
            { "java/io/ByteArrayInputStream.<init>([B)V", Bais_Init1 },
            { "java/io/ByteArrayInputStream.<init>([BII)V", Bais_Init3 },
            { "java/io/ByteArrayInputStream.read()I", Bais_Read },
            { "java/io/ByteArrayInputStream.read([BII)I", Bais_ReadRange },
            { "java/io/ByteArrayInputStream.skip(J)J", Bais_Skip },
            { "java/io/ByteArrayInputStream.available()I", Bais_Available },
            { "java/io/ByteArrayInputStream.markSupported()Z", Bais_MarkSupported },
            { "java/io/ByteArrayInputStream.mark(I)V", Bais_Mark },
            { "java/io/ByteArrayInputStream.reset()V", Bais_Reset },
            { "java/io/ByteArrayInputStream.close()V", Bais_Close },

            // java/io/ByteArrayOutputStream
            { "java/io/ByteArrayOutputStream.<init>()V", Baos_Init0 },
            { "java/io/ByteArrayOutputStream.<init>(I)V", Baos_Init1 },
            { "java/io/ByteArrayOutputStream.write(I)V", Baos_Write },
            { "java/io/ByteArrayOutputStream.write([BII)V", Baos_WriteRange },
            { "java/io/ByteArrayOutputStream.reset()V", Baos_Reset },
            { "java/io/ByteArrayOutputStream.size()I", Baos_Size },
            { "java/io/ByteArrayOutputStream.toByteArray()[B", Baos_ToByteArray },
            { "java/io/ByteArrayOutputStream.toString()Ljava/lang/String;", Baos_ToString },
        };

        public static Func<Vm, Slot[], object> Lookup(string key)
        {
            Func<Vm, Slot[], object> fn;
            return NativeMethods.TryGetValue(key, out fn) ? fn : null;
        }

        private static int SlotOf(JObject jo, string scopedKey)
        {
            var map = jo.Cls.FieldSlotMap;
            int idx;
            return (map != null && map.TryGetValue(scopedKey, out idx)) ? idx : -1;
        }

        // -------------------- java/util/Vector --------------------
        private const string V_DATA = "java/util/Vector.elementData:[Ljava/lang/Object;";
        private const string V_COUNT = "java/util/Vector.elementCount:I";
        private const string V_INC = "java/util/Vector.capacityIncrement:I";

        private static object Vector_Init0(Vm vm, Slot[] l)
        {
            return VectorInit((JObject)Slots.Obj(l[0]), 10, 0);
        }

        private static object Vector_Init1(Vm vm, Slot[] l)
        {
            return VectorInit((JObject)Slots.Obj(l[0]), Slots.Int(l[1]), 0);
        }

        private static object Vector_Init2(Vm vm, Slot[] l)
        {
            return VectorInit((JObject)Slots.Obj(l[0]), Slots.Int(l[1]), Slots.Int(l[2]));
        }

        private static object VectorInit(JObject jo, int cap, int inc)
        {
            if (cap < 0) throw new JavaThrow(new JThrowable("java/lang/IllegalArgumentException", "capacity " + cap));
            var arr = new object[cap == 0 ? 1 : cap];
            jo.SetField(V_DATA, arr);
            jo.SetField(V_COUNT, 0);
            jo.SetField(V_INC, inc);
            return null;
        }

        private static void VectorGrow(JObject jo, object[] data, int count, int inc, int min, int sData)
        {
            if (min <= data.Length) return;
            int n = inc > 0 ? data.Length + inc : data.Length * 2;
            if (n < min) n = min;
            var nd = new object[n];
            Array.Copy(data, 0, nd, 0, count);
            Volatile.Write(ref jo.FieldSlots[sData], nd);
        }

        private static object Vector_Size(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sCount = SlotOf(jo, V_COUNT);
            Monitors.Enter(jo);
            try { return sCount >= 0 ? (object)Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount])) : Vm.AsInt(Vm.GetField(jo, "elementCount", "I")); }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_IsEmpty(Vm vm, Slot[] l)
        {
            return (int)Vector_Size(vm, l) == 0 ? 1 : 0;
        }

        private static object Vector_Capacity(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sData = SlotOf(jo, V_DATA);
            Monitors.Enter(jo);
            try
            {
                var data = (object[])(sData >= 0 ? Volatile.Read(ref jo.FieldSlots[sData]) : Vm.GetField(jo, "elementData", "[Ljava/lang/Object;"));
                return data.Length;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_ElementAt(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int idx = Slots.Int(l[1]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                if (idx < 0 || idx >= count)
                    throw new JavaThrow(new JThrowable("java/lang/ArrayIndexOutOfBoundsException", idx + " >= " + count));
                var data = (object[])Volatile.Read(ref jo.FieldSlots[sData]);
                return data[idx];
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_FirstElement(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                if (count == 0) throw new JavaThrow(new JThrowable("java/util/NoSuchElementException", ""));
                return ((object[])Volatile.Read(ref jo.FieldSlots[sData]))[0];
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_LastElement(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                if (count == 0) throw new JavaThrow(new JThrowable("java/util/NoSuchElementException", ""));
                return ((object[])Volatile.Read(ref jo.FieldSlots[sData]))[count - 1];
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_SetElementAt(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            object obj = Slots.Obj(l[1]);
            int idx = Slots.Int(l[2]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                if (idx < 0 || idx >= count)
                    throw new JavaThrow(new JThrowable("java/lang/ArrayIndexOutOfBoundsException", idx + " >= " + count));
                ((object[])Volatile.Read(ref jo.FieldSlots[sData]))[idx] = obj;
                return null;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_Set(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int idx = Slots.Int(l[1]);
            object obj = Slots.Obj(l[2]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                if (idx < 0 || idx >= count)
                    throw new JavaThrow(new JThrowable("java/lang/ArrayIndexOutOfBoundsException", idx + " >= " + count));
                var data = (object[])Volatile.Read(ref jo.FieldSlots[sData]);
                object old = data[idx];
                data[idx] = obj;
                return old;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_AddElement(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            object obj = Slots.Obj(l[1]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            int sInc = SlotOf(jo, V_INC);
            Monitors.Enter(jo);
            try
            {
                var data = (object[])Volatile.Read(ref jo.FieldSlots[sData]);
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                if (count + 1 > data.Length)
                {
                    int inc = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sInc]));
                    VectorGrow(jo, data, count, inc, count + 1, sData);
                    data = (object[])Volatile.Read(ref jo.FieldSlots[sData]);
                }
                data[count] = obj;
                Volatile.Write(ref jo.FieldSlots[sCount], count + 1);
                return null;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_Add(Vm vm, Slot[] l)
        {
            Vector_AddElement(vm, l);
            return 1;
        }

        private static object Vector_EnsureCapacity(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int min = Slots.Int(l[1]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            int sInc = SlotOf(jo, V_INC);
            Monitors.Enter(jo);
            try
            {
                var data = (object[])Volatile.Read(ref jo.FieldSlots[sData]);
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                int inc = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sInc]));
                VectorGrow(jo, data, count, inc, min, sData);
                return null;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_RemoveElementAt(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int idx = Slots.Int(l[1]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                if (idx < 0 || idx >= count)
                    throw new JavaThrow(new JThrowable("java/lang/ArrayIndexOutOfBoundsException", idx + " >= " + count));
                var data = (object[])Volatile.Read(ref jo.FieldSlots[sData]);
                int move = count - idx - 1;
                if (move > 0) Array.Copy(data, idx + 1, data, idx, move);
                count--;
                data[count] = null;
                Volatile.Write(ref jo.FieldSlots[sCount], count);
                return null;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Vector_RemoveAllElements(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sData = SlotOf(jo, V_DATA);
            int sCount = SlotOf(jo, V_COUNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCount]));
                if (count > 0)
                {
                    var data = (object[])Volatile.Read(ref jo.FieldSlots[sData]);
                    Array.Clear(data, 0, count);
                    Volatile.Write(ref jo.FieldSlots[sCount], 0);
                }
                return null;
            }
            finally { Monitors.Exit(jo); }
        }

        // -------------------- java/lang/StringBuffer --------------------
        private const string SB_VAL = "java/lang/StringBuffer.value:[C";
        private const string SB_CNT = "java/lang/StringBuffer.count:I";

        private static object Sb_Init0(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            jo.SetField(SB_VAL, new char[16]);
            jo.SetField(SB_CNT, 0);
            return null;
        }

        private static object Sb_Init1(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int cap = Slots.Int(l[1]);
            if (cap < 0) throw new JavaThrow(new JThrowable("java/lang/NegativeArraySizeException", cap.ToString(CultureInfo.InvariantCulture)));
            jo.SetField(SB_VAL, new char[cap]);
            jo.SetField(SB_CNT, 0);
            return null;
        }

        private static object Sb_InitStr(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var s = Slots.Obj(l[1]) as string;
            if (s == null) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", ""));
            var buf = new char[s.Length + 16];
            s.CopyTo(0, buf, 0, s.Length);
            jo.SetField(SB_VAL, buf);
            jo.SetField(SB_CNT, s.Length);
            return null;
        }

        private static char[] SbEnsure(JObject jo, int sVal, char[] val, int count, int min)
        {
            if (min <= val.Length) return val;
            int n = val.Length * 2 + 2;
            if (n < min) n = min;
            var nv = new char[n];
            Array.Copy(val, 0, nv, 0, count);
            Volatile.Write(ref jo.FieldSlots[sVal], nv);
            return nv;
        }

        private static object SbAppendStringCore(JObject jo, string str)
        {
            if (str == null) str = "null";
            int len = str.Length;
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                var val = (char[])Volatile.Read(ref jo.FieldSlots[sVal]);
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
                val = SbEnsure(jo, sVal, val, count, count + len);
                str.CopyTo(0, val, count, len);
                Volatile.Write(ref jo.FieldSlots[sCnt], count + len);
                return jo;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_Length(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try { return Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt])); }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_Capacity(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sVal = SlotOf(jo, SB_VAL);
            Monitors.Enter(jo);
            try { return ((char[])Volatile.Read(ref jo.FieldSlots[sVal])).Length; }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_CharAt(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int idx = Slots.Int(l[1]);
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
                if (idx < 0 || idx >= count)
                    throw new JavaThrow(new JThrowable("java/lang/StringIndexOutOfBoundsException", "index " + idx));
                return (int)((char[])Volatile.Read(ref jo.FieldSlots[sVal]))[idx];
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_SetCharAt(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int idx = Slots.Int(l[1]);
            char ch = (char)Slots.Int(l[2]);
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
                if (idx < 0 || idx >= count)
                    throw new JavaThrow(new JThrowable("java/lang/StringIndexOutOfBoundsException", "index " + idx));
                ((char[])Volatile.Read(ref jo.FieldSlots[sVal]))[idx] = ch;
                return null;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_SetLength(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int newLen = Slots.Int(l[1]);
            if (newLen < 0)
                throw new JavaThrow(new JThrowable("java/lang/StringIndexOutOfBoundsException", "length " + newLen));
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                var val = (char[])Volatile.Read(ref jo.FieldSlots[sVal]);
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
                val = SbEnsure(jo, sVal, val, count, newLen);
                if (newLen > count) Array.Clear(val, count, newLen - count);
                Volatile.Write(ref jo.FieldSlots[sCnt], newLen);
                return null;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_AppendStr(Vm vm, Slot[] l) { return SbAppendStringCore((JObject)Slots.Obj(l[0]), Slots.Obj(l[1]) as string); }
        private static object Sb_AppendInt(Vm vm, Slot[] l) { return SbAppendStringCore((JObject)Slots.Obj(l[0]), Slots.Int(l[1]).ToString(CultureInfo.InvariantCulture)); }
        private static object Sb_AppendLong(Vm vm, Slot[] l) { return SbAppendStringCore((JObject)Slots.Obj(l[0]), Slots.Long(l[1]).ToString(CultureInfo.InvariantCulture)); }
        private static object Sb_AppendBool(Vm vm, Slot[] l) { return SbAppendStringCore((JObject)Slots.Obj(l[0]), Slots.Int(l[1]) != 0 ? "true" : "false"); }
        private static object Sb_AppendFloat(Vm vm, Slot[] l) { return SbAppendStringCore((JObject)Slots.Obj(l[0]), JavaFormat.Float(Slots.Float(l[1]))); }
        private static object Sb_AppendDouble(Vm vm, Slot[] l) { return SbAppendStringCore((JObject)Slots.Obj(l[0]), JavaFormat.Double(Slots.Double(l[1]))); }

        private static object Sb_AppendChar(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            char ch = (char)Slots.Int(l[1]);
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                var val = (char[])Volatile.Read(ref jo.FieldSlots[sVal]);
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
                val = SbEnsure(jo, sVal, val, count, count + 1);
                val[count] = ch;
                Volatile.Write(ref jo.FieldSlots[sCnt], count + 1);
                return jo;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_AppendChars(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var src = (char[])Slots.Obj(l[1]);
            return SbAppendCharsCore(jo, src, 0, src.Length);
        }

        private static object Sb_AppendCharsRange(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var src = (char[])Slots.Obj(l[1]);
            int off = Slots.Int(l[2]);
            int len = Slots.Int(l[3]);
            return SbAppendCharsCore(jo, src, off, len);
        }

        private static object SbAppendCharsCore(JObject jo, char[] src, int off, int len)
        {
            if (off < 0 || len < 0 || off + len > src.Length)
                throw new JavaThrow(new JThrowable("java/lang/StringIndexOutOfBoundsException", "append"));
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                var val = (char[])Volatile.Read(ref jo.FieldSlots[sVal]);
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
                val = SbEnsure(jo, sVal, val, count, count + len);
                Array.Copy(src, off, val, count, len);
                Volatile.Write(ref jo.FieldSlots[sCnt], count + len);
                return jo;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_ToString(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                var val = (char[])Volatile.Read(ref jo.FieldSlots[sVal]);
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
                return new string(val, 0, count);
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_Reverse(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                var val = (char[])Volatile.Read(ref jo.FieldSlots[sVal]);
                int i = 0, j = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt])) - 1;
                while (i < j)
                {
                    char t = val[i];
                    val[i] = val[j];
                    val[j] = t;
                    i++;
                    j--;
                }
                return jo;
            }
            finally { Monitors.Exit(jo); }
        }

        private static object Sb_DeleteCharAt(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int idx = Slots.Int(l[1]);
            int sVal = SlotOf(jo, SB_VAL);
            int sCnt = SlotOf(jo, SB_CNT);
            Monitors.Enter(jo);
            try
            {
                var val = (char[])Volatile.Read(ref jo.FieldSlots[sVal]);
                int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
                if (idx < 0 || idx >= count)
                    throw new JavaThrow(new JThrowable("java/lang/StringIndexOutOfBoundsException", "index " + idx));
                int move = count - idx - 1;
                if (move > 0) Array.Copy(val, idx + 1, val, idx, move);
                Volatile.Write(ref jo.FieldSlots[sCnt], count - 1);
                return jo;
            }
            finally { Monitors.Exit(jo); }
        }

        // -------------------- java/util/Random --------------------
        private const string R_SEED = "java/util/Random.seed:J";
        private const long R_MULT = 0x5DEECE66DL;
        private const long R_ADD = 0xBL;
        private const long R_MASK = (1L << 48) - 1;

        private static object Rnd_InitSeed(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            long seed = (Slots.Long(l[1]) ^ R_MULT) & R_MASK;
            jo.SetField(R_SEED, seed);
            return null;
        }

        private static object Rnd_SetSeed(Vm vm, Slot[] l)
        {
            return Rnd_InitSeed(vm, l);
        }

        private static int RndNextCore(JObject jo, int bits)
        {
            int sSeed = SlotOf(jo, R_SEED);
            long seed = Vm.AsLong(Volatile.Read(ref jo.FieldSlots[sSeed]));
            seed = unchecked(seed * R_MULT + R_ADD) & R_MASK;
            Volatile.Write(ref jo.FieldSlots[sSeed], seed);
            return (int)((ulong)seed >> (48 - bits));
        }

        private static object Rnd_Next(Vm vm, Slot[] l) { return RndNextCore((JObject)Slots.Obj(l[0]), Slots.Int(l[1])); }
        private static object Rnd_NextInt0(Vm vm, Slot[] l) { return RndNextCore((JObject)Slots.Obj(l[0]), 32); }

        private static object Rnd_NextInt1(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int n = Slots.Int(l[1]);
            if (n <= 0) throw new JavaThrow(new JThrowable("java/lang/IllegalArgumentException", "n must be positive"));
            if ((n & -n) == n) return (int)((n * (long)RndNextCore(jo, 31)) >> 31);
            int bits, val;
            do
            {
                bits = RndNextCore(jo, 31);
                val = bits % n;
            } while (unchecked(bits - val + (n - 1)) < 0);
            return val;
        }

        private static object Rnd_NextLong(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            return ((long)RndNextCore(jo, 32) << 32) + RndNextCore(jo, 32);
        }

        private static object Rnd_NextBoolean(Vm vm, Slot[] l) { return RndNextCore((JObject)Slots.Obj(l[0]), 1) != 0 ? 1 : 0; }
        private static object Rnd_NextFloat(Vm vm, Slot[] l) { return RndNextCore((JObject)Slots.Obj(l[0]), 24) / ((float)(1 << 24)); }

        private static object Rnd_NextDouble(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            return (((long)RndNextCore(jo, 26) << 27) + RndNextCore(jo, 27)) * 1.1102230246251565E-16;
        }

        // -------------------- java/io/ByteArrayInputStream --------------------
        private const string BI_BUF = "java/io/ByteArrayInputStream.buf:[B";
        private const string BI_POS = "java/io/ByteArrayInputStream.pos:I";
        private const string BI_CNT = "java/io/ByteArrayInputStream.count:I";
        private const string BI_MARK = "java/io/ByteArrayInputStream.mark:I";

        private static object Bais_Init1(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var buf = (byte[])Slots.Obj(l[1]);
            jo.SetField(BI_BUF, buf);
            jo.SetField(BI_POS, 0);
            jo.SetField(BI_CNT, buf.Length);
            jo.SetField(BI_MARK, 0);
            return null;
        }

        private static object Bais_Init3(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var buf = (byte[])Slots.Obj(l[1]);
            int off = Slots.Int(l[2]);
            int len = Slots.Int(l[3]);
            jo.SetField(BI_BUF, buf);
            jo.SetField(BI_POS, off);
            jo.SetField(BI_CNT, Math.Min(off + len, buf.Length));
            jo.SetField(BI_MARK, off);
            return null;
        }

        private static object Bais_Read(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int sPos = SlotOf(jo, BI_POS);
            int sCnt = SlotOf(jo, BI_CNT);
            int sBuf = SlotOf(jo, BI_BUF);
            int pos = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sPos]));
            int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
            if (pos >= count) return -1;
            var buf = (byte[])Volatile.Read(ref jo.FieldSlots[sBuf]);
            Volatile.Write(ref jo.FieldSlots[sPos], pos + 1);
            return (int)buf[pos];
        }

        private static object Bais_ReadRange(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var b = (byte[])Slots.Obj(l[1]);
            int off = Slots.Int(l[2]);
            int len = Slots.Int(l[3]);
            if (b == null) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", ""));
            if (off < 0 || len < 0 || off + len > b.Length)
                throw new JavaThrow(new JThrowable("java/lang/IndexOutOfBoundsException", ""));
            int sPos = SlotOf(jo, BI_POS);
            int sCnt = SlotOf(jo, BI_CNT);
            int sBuf = SlotOf(jo, BI_BUF);
            int pos = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sPos]));
            int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
            if (pos >= count) return -1;
            int avail = count - pos;
            if (len > avail) len = avail;
            if (len <= 0) return 0;
            var buf = (byte[])Volatile.Read(ref jo.FieldSlots[sBuf]);
            Buffer.BlockCopy(buf, pos, b, off, len);
            Volatile.Write(ref jo.FieldSlots[sPos], pos + len);
            return len;
        }

        private static object Bais_Skip(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            long n = Slots.Long(l[1]);
            int sPos = SlotOf(jo, BI_POS);
            int sCnt = SlotOf(jo, BI_CNT);
            int pos = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sPos]));
            int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
            long k = count - pos;
            if (n < k) k = n < 0 ? 0 : n;
            Volatile.Write(ref jo.FieldSlots[sPos], pos + (int)k);
            return k;
        }

        private static object Bais_Available(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            return Vm.AsInt(Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BI_CNT)]))
                 - Vm.AsInt(Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BI_POS)]));
        }

        private static object Bais_MarkSupported(Vm vm, Slot[] l) { return 1; }
        private static object Bais_Mark(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            jo.SetField(BI_MARK, Vm.AsInt(Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BI_POS)])));
            return null;
        }
        private static object Bais_Reset(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            jo.SetField(BI_POS, Vm.AsInt(Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BI_MARK)])));
            return null;
        }
        private static object Bais_Close(Vm vm, Slot[] l) { return null; }

        // -------------------- java/io/ByteArrayOutputStream --------------------
        private const string BO_BUF = "java/io/ByteArrayOutputStream.buf:[B";
        private const string BO_CNT = "java/io/ByteArrayOutputStream.count:I";

        private static object Baos_Init0(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            jo.SetField(BO_BUF, new byte[32]);
            jo.SetField(BO_CNT, 0);
            return null;
        }

        private static object Baos_Init1(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int size = Slots.Int(l[1]);
            if (size < 0) throw new JavaThrow(new JThrowable("java/lang/IllegalArgumentException", "size " + size));
            jo.SetField(BO_BUF, new byte[size]);
            jo.SetField(BO_CNT, 0);
            return null;
        }

        private static byte[] BaosEnsure(JObject jo, int sBuf, byte[] buf, int count, int min)
        {
            if (min <= buf.Length) return buf;
            int n = buf.Length * 2 + 16;
            if (n < min) n = min;
            var nb = new byte[n];
            Buffer.BlockCopy(buf, 0, nb, 0, count);
            Volatile.Write(ref jo.FieldSlots[sBuf], nb);
            return nb;
        }

        private static object Baos_Write(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            int b = Slots.Int(l[1]);
            int sBuf = SlotOf(jo, BO_BUF);
            int sCnt = SlotOf(jo, BO_CNT);
            var buf = (byte[])Volatile.Read(ref jo.FieldSlots[sBuf]);
            int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
            buf = BaosEnsure(jo, sBuf, buf, count, count + 1);
            buf[count] = (byte)b;
            Volatile.Write(ref jo.FieldSlots[sCnt], count + 1);
            return null;
        }

        private static object Baos_WriteRange(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var b = (byte[])Slots.Obj(l[1]);
            int off = Slots.Int(l[2]);
            int len = Slots.Int(l[3]);
            if (b == null) throw new JavaThrow(new JThrowable("java/lang/NullPointerException", ""));
            if (off < 0 || len < 0 || off + len > b.Length)
                throw new JavaThrow(new JThrowable("java/lang/IndexOutOfBoundsException", ""));
            int sBuf = SlotOf(jo, BO_BUF);
            int sCnt = SlotOf(jo, BO_CNT);
            var buf = (byte[])Volatile.Read(ref jo.FieldSlots[sBuf]);
            int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[sCnt]));
            buf = BaosEnsure(jo, sBuf, buf, count, count + len);
            Buffer.BlockCopy(b, off, buf, count, len);
            Volatile.Write(ref jo.FieldSlots[sCnt], count + len);
            return null;
        }

        private static object Baos_Reset(Vm vm, Slot[] l)
        {
            ((JObject)Slots.Obj(l[0])).SetField(BO_CNT, 0);
            return null;
        }

        private static object Baos_Size(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            return Vm.AsInt(Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BO_CNT)]));
        }

        private static object Baos_ToByteArray(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var buf = (byte[])Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BO_BUF)]);
            int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BO_CNT)]));
            var copy = new byte[count];
            Buffer.BlockCopy(buf, 0, copy, 0, count);
            return copy;
        }

        private static object Baos_ToString(Vm vm, Slot[] l)
        {
            var jo = (JObject)Slots.Obj(l[0]);
            var buf = (byte[])Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BO_BUF)]);
            int count = Vm.AsInt(Volatile.Read(ref jo.FieldSlots[SlotOf(jo, BO_CNT)]));
            return Encoding.UTF8.GetString(buf, 0, count);
        }
    }
}
