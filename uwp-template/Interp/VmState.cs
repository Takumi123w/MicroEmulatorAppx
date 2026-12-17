// Experimental VM heap/static state snapshot saver and loader.
// Saves static fields (and reachable pure-data JObject / array graphs) for every loaded class.
// Does NOT capture live .NET call stacks/threads or host-backed objects (Image, Display, M3G,
// MediaPlayer, Camera, sockets, etc.); those entries are marked unsupported and skipped on restore
// so they don't overwrite freshly initialized host objects with null.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

namespace MicroEmu.Interp
{
    public sealed class VmStateReport
    {
        public int ClassesSavedOrLoaded;
        public int FieldsSavedOrLoaded;
        public int ObjectsSerialized;
        public int UnsupportedSkipped;
    }

    public static class VmState
    {
        private const int Magic = 0x5453454D; // "MEST" little-endian
        private const int FormatVersion = 1;
        private const int MaxObjects = 50000;
        private const int MaxArrayLength = 1000000;

        // Sentinel returned when a value could not be serialized (live host object, thread, etc.).
        private static readonly object Unsupported = new object();

        // Value tags
        private const byte TagNull = 0;
        private const byte TagUnsupported = 1;
        private const byte TagRef = 2;
        private const byte TagBool = 3;
        private const byte TagByte = 4;
        private const byte TagSByte = 5;
        private const byte TagShort = 6;
        private const byte TagUShort = 7;
        private const byte TagChar = 8;
        private const byte TagInt = 9;
        private const byte TagUInt = 10;
        private const byte TagLong = 11;
        private const byte TagFloat = 12;
        private const byte TagDouble = 13;
        private const byte TagString = 14;
        private const byte TagClassObj = 15;
        private const byte TagBoxed = 16;
        private const byte TagInteger = 17;
        private const byte TagJObject = 18;
        private const byte TagByteArray = 19;
        private const byte TagSByteArray = 20;
        private const byte TagBoolArray = 21;
        private const byte TagShortArray = 22;
        private const byte TagCharArray = 23;
        private const byte TagIntArray = 24;
        private const byte TagLongArray = 25;
        private const byte TagFloatArray = 26;
        private const byte TagDoubleArray = 27;
        private const byte TagObjArray = 28;
        private const byte TagStringArray = 29;

        private sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();
            public new bool Equals(object x, object y) { return ReferenceEquals(x, y); }
            public int GetHashCode(object obj) { return RuntimeHelpers.GetHashCode(obj); }
        }

        private sealed class WriterState
        {
            public readonly BinaryWriter W;
            public readonly Dictionary<object, int> Ids = new Dictionary<object, int>(RefEq.Instance);
            public readonly VmStateReport Report = new VmStateReport();
            private int _nextId = 1;

            public WriterState(BinaryWriter w) { W = w; }

            public bool TryWriteRef(object o)
            {
                int id;
                if (Ids.TryGetValue(o, out id))
                {
                    W.Write(TagRef);
                    W.Write(id);
                    return true;
                }
                return false;
            }

            public bool Register(object o, out int id)
            {
                if (Ids.Count >= MaxObjects)
                {
                    id = 0;
                    return false;
                }
                id = _nextId++;
                Ids[o] = id;
                Report.ObjectsSerialized++;
                return true;
            }
        }

        public static byte[] Save(Vm vm, out VmStateReport report)
        {
            report = new VmStateReport();
            if (vm == null || vm.Classes == null) return null;

            var classes = new List<JClass>();
            foreach (var c in vm.Classes.All)
            {
                if (c != null && c.Initialized)
                {
                    classes.Add(c);
                }
            }

            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                var st = new WriterState(bw);
                bw.Write(Magic);
                bw.Write(FormatVersion);
                bw.Write(classes.Count);

                for (int i = 0; i < classes.Count; i++)
                {
                    var c = classes[i];
                    bw.Write(c.Name);

                    var typedList = new List<KeyValuePair<string, object>>(c.TypedStatics);
                    bw.Write(typedList.Count);
                    for (int j = 0; j < typedList.Count; j++)
                    {
                        var kv = typedList[j];
                        bw.Write(kv.Key);
                        WriteValue(st, kv.Value);
                        st.Report.FieldsSavedOrLoaded++;
                    }

                    var staticsList = new List<KeyValuePair<string, object>>(c.Statics);
                    bw.Write(staticsList.Count);
                    for (int j = 0; j < staticsList.Count; j++)
                    {
                        var kv = staticsList[j];
                        bw.Write(kv.Key);
                        WriteValue(st, kv.Value);
                    }

                    st.Report.ClassesSavedOrLoaded++;
                }

                bw.Flush();
                report = st.Report;
                return ms.ToArray();
            }
        }

        public static VmStateReport Load(ClassTable table, byte[] data)
        {
            var report = new VmStateReport();
            if (table == null || data == null || data.Length < 12) return report;

            using (var ms = new MemoryStream(data))
            using (var br = new BinaryReader(ms))
            {
                int magic = br.ReadInt32();
                int version = br.ReadInt32();
                if (magic != Magic || version != FormatVersion)
                    throw new InvalidDataException("Invalid save state header");

                int classCount = br.ReadInt32();
                if (classCount < 0 || classCount > 50000)
                    throw new InvalidDataException("Invalid class count in save state");

                var objs = new Dictionary<int, object>();

                for (int i = 0; i < classCount; i++)
                {
                    string className = br.ReadString();
                    JClass cls = table.Get(className);

                    int typedCount = br.ReadInt32();
                    if (typedCount < 0 || typedCount > 100000)
                        throw new InvalidDataException("Invalid typed static count");

                    for (int j = 0; j < typedCount; j++)
                    {
                        string key = br.ReadString();
                        object val = ReadValue(br, table, objs, report);
                        if (cls != null && !ReferenceEquals(val, Unsupported))
                        {
                            // Do not overwrite a freshly created host object with null.
                            object existing;
                            bool keepExisting = val == null &&
                                cls.TypedStatics.TryGetValue(key, out existing) &&
                                existing != null &&
                                !IsPureData(existing);
                            if (!keepExisting)
                            {
                                cls.TypedStatics[key] = val;
                                report.FieldsSavedOrLoaded++;
                            }
                        }
                    }

                    int staticsCount = br.ReadInt32();
                    if (staticsCount < 0 || staticsCount > 100000)
                        throw new InvalidDataException("Invalid static count");

                    for (int j = 0; j < staticsCount; j++)
                    {
                        string key = br.ReadString();
                        object val = ReadValue(br, table, objs, report);
                        if (cls != null && !ReferenceEquals(val, Unsupported))
                        {
                            object existing;
                            bool keepExisting = val == null &&
                                cls.Statics.TryGetValue(key, out existing) &&
                                existing != null &&
                                !IsPureData(existing);
                            if (!keepExisting)
                            {
                                cls.Statics[key] = val;
                            }
                        }
                    }

                    if (cls != null) report.ClassesSavedOrLoaded++;
                }
            }

            return report;
        }

        private static bool IsPureData(object o)
        {
            if (o == null) return true;
            if (o is bool || o is byte || o is sbyte || o is short || o is ushort ||
                o is char || o is int || o is uint || o is long || o is float ||
                o is double || o is string || o is JBoxed || o is JInteger ||
                o is JClassObj || o is JObject)
                return true;
            if (o is byte[] || o is sbyte[] || o is bool[] || o is short[] ||
                o is char[] || o is int[] || o is long[] || o is float[] ||
                o is double[] || o is string[] || o is object[])
                return true;
            return false;
        }

        private static void WriteValue(WriterState st, object v)
        {
            var w = st.W;
            if (v == null) { w.Write(TagNull); return; }

            if (v is bool) { w.Write(TagBool); w.Write((bool)v); return; }
            if (v is byte) { w.Write(TagByte); w.Write((byte)v); return; }
            if (v is sbyte) { w.Write(TagSByte); w.Write((sbyte)v); return; }
            if (v is short) { w.Write(TagShort); w.Write((short)v); return; }
            if (v is ushort) { w.Write(TagUShort); w.Write((ushort)v); return; }
            if (v is char) { w.Write(TagChar); w.Write((char)v); return; }
            if (v is int) { w.Write(TagInt); w.Write((int)v); return; }
            if (v is uint) { w.Write(TagUInt); w.Write((uint)v); return; }
            if (v is long) { w.Write(TagLong); w.Write((long)v); return; }
            if (v is float) { w.Write(TagFloat); w.Write((float)v); return; }
            if (v is double) { w.Write(TagDouble); w.Write((double)v); return; }
            if (v is string) { w.Write(TagString); w.Write((string)v); return; }

            var co = v as JClassObj;
            if (co != null)
            {
                w.Write(TagClassObj);
                w.Write(co.Name ?? "");
                w.Write(co.IsInterface);
                return;
            }

            var bx = v as JBoxed;
            if (bx != null)
            {
                w.Write(TagBoxed);
                w.Write(bx.Kind ?? "");
                w.Write(bx.Value);
                return;
            }

            var ji = v as JInteger;
            if (ji != null)
            {
                w.Write(TagInteger);
                w.Write(ji.Value);
                return;
            }

            if (st.TryWriteRef(v)) return;

            var jo = v as JObject;
            if (jo != null)
            {
                // Skip JObjects that wrap live host objects (Canvas, MIDlet, Form, Image, etc.).
                if (jo.Host != null)
                {
                    st.Report.UnsupportedSkipped++;
                    w.Write(TagUnsupported);
                    return;
                }
                int id;
                if (!st.Register(jo, out id))
                {
                    st.Report.UnsupportedSkipped++;
                    w.Write(TagUnsupported);
                    return;
                }
                w.Write(TagJObject);
                w.Write(id);
                w.Write(jo.Cls != null ? jo.Cls.Name : "");
                var fields = new List<KeyValuePair<string, object>>(jo.Fields);
                w.Write(fields.Count);
                for (int i = 0; i < fields.Count; i++)
                {
                    w.Write(fields[i].Key);
                    WriteValue(st, fields[i].Value);
                }
                return;
            }

            var ba = v as byte[];
            if (ba != null && ba.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(ba, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagByteArray); w.Write(id); w.Write(ba.Length); w.Write(ba);
                return;
            }

            var sba = v as sbyte[];
            if (sba != null && sba.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(sba, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagSByteArray); w.Write(id); w.Write(sba.Length);
                for (int i = 0; i < sba.Length; i++) w.Write(sba[i]);
                return;
            }

            var boa = v as bool[];
            if (boa != null && boa.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(boa, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagBoolArray); w.Write(id); w.Write(boa.Length);
                for (int i = 0; i < boa.Length; i++) w.Write(boa[i]);
                return;
            }

            var sha = v as short[];
            if (sha != null && sha.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(sha, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagShortArray); w.Write(id); w.Write(sha.Length);
                for (int i = 0; i < sha.Length; i++) w.Write(sha[i]);
                return;
            }

            var cha = v as char[];
            if (cha != null && cha.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(cha, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagCharArray); w.Write(id); w.Write(cha.Length);
                for (int i = 0; i < cha.Length; i++) w.Write(cha[i]);
                return;
            }

            var ia = v as int[];
            if (ia != null && ia.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(ia, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagIntArray); w.Write(id); w.Write(ia.Length);
                for (int i = 0; i < ia.Length; i++) w.Write(ia[i]);
                return;
            }

            var la = v as long[];
            if (la != null && la.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(la, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagLongArray); w.Write(id); w.Write(la.Length);
                for (int i = 0; i < la.Length; i++) w.Write(la[i]);
                return;
            }

            var fa = v as float[];
            if (fa != null && fa.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(fa, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagFloatArray); w.Write(id); w.Write(fa.Length);
                for (int i = 0; i < fa.Length; i++) w.Write(fa[i]);
                return;
            }

            var da = v as double[];
            if (da != null && da.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(da, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagDoubleArray); w.Write(id); w.Write(da.Length);
                for (int i = 0; i < da.Length; i++) w.Write(da[i]);
                return;
            }

            var stra = v as string[];
            if (stra != null && stra.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(stra, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagStringArray); w.Write(id); w.Write(stra.Length);
                for (int i = 0; i < stra.Length; i++)
                {
                    w.Write(stra[i] != null);
                    if (stra[i] != null) w.Write(stra[i]);
                }
                return;
            }

            var oa = v as object[];
            if (oa != null && oa.Length <= MaxArrayLength)
            {
                int id;
                if (!st.Register(oa, out id)) { st.Report.UnsupportedSkipped++; w.Write(TagUnsupported); return; }
                w.Write(TagObjArray); w.Write(id); w.Write(oa.Length);
                for (int i = 0; i < oa.Length; i++) WriteValue(st, oa[i]);
                return;
            }

            st.Report.UnsupportedSkipped++;
            w.Write(TagUnsupported);
        }

        private static object ReadValue(BinaryReader r, ClassTable table, Dictionary<int, object> objs, VmStateReport report)
        {
            byte tag = r.ReadByte();
            switch (tag)
            {
                case TagNull: return null;
                case TagUnsupported:
                    report.UnsupportedSkipped++;
                    return Unsupported;
                case TagRef:
                    {
                        int id = r.ReadInt32();
                        object existing;
                        return objs.TryGetValue(id, out existing) ? existing : Unsupported;
                    }
                case TagBool: return r.ReadBoolean();
                case TagByte: return r.ReadByte();
                case TagSByte: return r.ReadSByte();
                case TagShort: return r.ReadInt16();
                case TagUShort: return r.ReadUInt16();
                case TagChar: return r.ReadChar();
                case TagInt: return r.ReadInt32();
                case TagUInt: return r.ReadUInt32();
                case TagLong: return r.ReadInt64();
                case TagFloat: return r.ReadSingle();
                case TagDouble: return r.ReadDouble();
                case TagString: return r.ReadString();
                case TagClassObj:
                    {
                        string name = r.ReadString();
                        bool isIface = r.ReadBoolean();
                        return JClassObj.Of(name, isIface);
                    }
                case TagBoxed:
                    {
                        string kind = r.ReadString();
                        int val = r.ReadInt32();
                        return new JBoxed(kind, val);
                    }
                case TagInteger:
                    return new JInteger(r.ReadInt32());
                case TagJObject:
                    {
                        int id = r.ReadInt32();
                        string clsName = r.ReadString();
                        int fieldCount = r.ReadInt32();
                        if (fieldCount < 0 || fieldCount > 100000)
                            throw new InvalidDataException("Invalid field count");
                        var cls = table.Get(clsName);
                        JObject jo = cls != null ? new JObject(cls) : null;
                        if (jo != null) objs[id] = jo;
                        report.ObjectsSerialized++;
                        for (int i = 0; i < fieldCount; i++)
                        {
                            string key = r.ReadString();
                            object fval = ReadValue(r, table, objs, report);
                            if (jo != null && !ReferenceEquals(fval, Unsupported))
                            {
                                jo.Fields[key] = fval;
                            }
                        }
                        return jo != null ? (object)jo : Unsupported;
                    }
                case TagByteArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid byte[] length");
                        byte[] arr = r.ReadBytes(len);
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagSByteArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid sbyte[] length");
                        var arr = new sbyte[len];
                        for (int i = 0; i < len; i++) arr[i] = r.ReadSByte();
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagBoolArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid bool[] length");
                        var arr = new bool[len];
                        for (int i = 0; i < len; i++) arr[i] = r.ReadBoolean();
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagShortArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid short[] length");
                        var arr = new short[len];
                        for (int i = 0; i < len; i++) arr[i] = r.ReadInt16();
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagCharArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid char[] length");
                        var arr = new char[len];
                        for (int i = 0; i < len; i++) arr[i] = r.ReadChar();
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagIntArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid int[] length");
                        var arr = new int[len];
                        for (int i = 0; i < len; i++) arr[i] = r.ReadInt32();
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagLongArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid long[] length");
                        var arr = new long[len];
                        for (int i = 0; i < len; i++) arr[i] = r.ReadInt64();
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagFloatArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid float[] length");
                        var arr = new float[len];
                        for (int i = 0; i < len; i++) arr[i] = r.ReadSingle();
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagDoubleArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid double[] length");
                        var arr = new double[len];
                        for (int i = 0; i < len; i++) arr[i] = r.ReadDouble();
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagStringArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid string[] length");
                        var arr = new string[len];
                        for (int i = 0; i < len; i++)
                            arr[i] = r.ReadBoolean() ? r.ReadString() : null;
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        return arr;
                    }
                case TagObjArray:
                    {
                        int id = r.ReadInt32();
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxArrayLength) throw new InvalidDataException("Invalid object[] length");
                        var arr = new object[len];
                        objs[id] = arr;
                        report.ObjectsSerialized++;
                        for (int i = 0; i < len; i++)
                        {
                            object item = ReadValue(r, table, objs, report);
                            arr[i] = ReferenceEquals(item, Unsupported) ? null : item;
                        }
                        return arr;
                    }
                default:
                    throw new InvalidDataException("Unknown save state value tag: " + tag);
            }
        }
    }
}
