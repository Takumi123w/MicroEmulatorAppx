// Port of interp/Model.java (class model and class-file parser), part 1 of the interpreter port.
// Plain C#, no UWP types, so it can be tested on any .NET host.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MicroEmu.Interp
{
    public sealed class JClass
    {
        public readonly string Name;
        public string SuperName;
        public JClass Super;
        public readonly List<string> Interfaces = new List<string>();
        public object[] Cp;
        public int[] Tags;
        public readonly List<string[]> InstFields = new List<string[]>();   // {name, desc}
        public readonly ConcurrentDictionary<string, object> Statics = new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
        public readonly ConcurrentDictionary<string, object> TypedStatics = new ConcurrentDictionary<string, object>(StringComparer.Ordinal);
        // Flat indexed static field storage (populated during ClassParser.Parse).
        internal readonly Dictionary<string, int> StaticSlotMap = new Dictionary<string, int>(StringComparer.Ordinal);
        internal object[] StaticSlots;
        public readonly List<JMethod> Methods = new List<JMethod>();
        public int[][] BootstrapMethods;
        public bool IsInterface;
        public bool IsAbstract;
        public bool IsEnum;
        public volatile bool Initialized;
        internal int InitState;          // 0 = uninitialized, 1 = initializing, 2 = initialized
        internal int InitThreadId = -1;
        internal readonly object InitLock = new object();
        // Interpreter caches: resolved method by name+desc, and subtype answers by class name.
        public readonly ConcurrentDictionary<string, JMethod> MethodCache = new ConcurrentDictionary<string, JMethod>(StringComparer.Ordinal);
        public readonly ConcurrentDictionary<string, bool> SubtypeCache = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);
        // Indexed instance field slot layout across the superclass chain (built once per class).
        internal volatile Dictionary<string, int> FieldSlotMap;
        internal object[] DefaultSlotValues;
        internal int InstSlotCount;
        private readonly object _slotMapLock = new object();

        internal void EnsureFieldSlots()
        {
            if (FieldSlotMap != null) return;
            lock (_slotMapLock)
            {
                if (FieldSlotMap != null) return;
                var chain = new List<JClass>(4);
                for (var k = this; k != null; k = k.Super) chain.Add(k);
                chain.Reverse();
                var map = new Dictionary<string, int>(StringComparer.Ordinal);
                var defaults = new List<object>();
                for (int ci = 0; ci < chain.Count; ci++)
                {
                    var k = chain[ci];
                    for (int fi = 0; fi < k.InstFields.Count; fi++)
                    {
                        var f = k.InstFields[fi];
                        string skey = k.Name + "." + f[0] + ":" + f[1];
                        if (!map.ContainsKey(skey))
                        {
                            map[skey] = defaults.Count;
                            defaults.Add(ClassParser.DefaultValue(f[1]));
                        }
                    }
                }
                DefaultSlotValues = defaults.Count > 0 ? defaults.ToArray() : null;
                InstSlotCount = defaults.Count;
                FieldSlotMap = map;
            }
        }

        public JClass(string name) { Name = name; }
    }

    public sealed class JMethod
    {
        public JClass Owner;
        public string Name, Desc;
        public bool IsStatic;
        public bool IsSynchronized;
        public int MaxLocals, MaxStack;
        public byte[] Code;
        public int[][] Handlers = new int[0][];   // {start, end, handler, catchTypeCpIdx}
        public string[] Params;
        public string Ret;
        // Resolved constant-pool references (FieldRef/MemberRef/ClassRef), indexed by cp index.
        public object[] CpRefs;
        // Lazily decoded instruction stream + superinstructions (populated by Exec).
        public object DecodedCode;
        // Tiered JIT compilation state (populated by Jit.cs): 0 = uncompiled, 1 = compiling/compiled, -1 = ineligible.
        internal int JitCallCount;
        internal int JitState;
        internal Func<Vm, Slot[], object> JitCompiled;
        // Ahead-of-time compiled implementation for CLDC system classes (AotSystemClasses).
        internal Func<Vm, Slot[], object> AotCompiled;
    }

    public sealed class ClassFormatException : Exception
    {
        public ClassFormatException(string message) : base(message) { }
    }

    public static class ClassParser
    {
        public static JClass Parse(byte[] bytes)
        {
            var d = new BigEndianReader(bytes);
            if (d.ReadInt() != unchecked((int)0xCAFEBABE)) throw new ClassFormatException("not a class file");
            d.ReadU2(); // minor
            d.ReadU2(); // major
            int n = d.ReadU2();
            var cp = new object[n];
            var tags = new int[n];
            for (int i = 1; i < n; i++)
            {
                int tag = d.ReadU1();
                tags[i] = tag;
                switch (tag)
                {
                    case 1: cp[i] = d.ReadModifiedUtf8(); break;
                    case 3: cp[i] = d.ReadInt(); break;
                    case 4: cp[i] = d.ReadFloat(); break;
                    case 5: cp[i] = d.ReadLong(); i++; break;
                    case 6: cp[i] = d.ReadDouble(); i++; break;
                    case 7:
                    case 8: cp[i] = d.ReadU2(); break;
                    case 9:
                    case 10:
                    case 11:
                    case 12: cp[i] = new int[] { d.ReadU2(), d.ReadU2() }; break;
                    case 15: cp[i] = new int[] { d.ReadU1(), d.ReadU2() }; break;
                    case 16: cp[i] = d.ReadU2(); break;
                    case 17:
                    case 18: cp[i] = new int[] { d.ReadU2(), d.ReadU2() }; break;
                    case 19:
                    case 20: cp[i] = d.ReadU2(); break;
                    default: throw new ClassFormatException("bad constant tag " + tag);
                }
            }
            int classAcc = d.ReadU2(); // access flags
            string name = ClassName(cp, d.ReadU2());
            var c = new JClass(name)
            {
                Cp = cp,
                Tags = tags,
                IsInterface = (classAcc & 0x0200) != 0,
                IsAbstract = (classAcc & 0x0400) != 0,
                IsEnum = (classAcc & 0x4000) != 0
            };
            int sup = d.ReadU2();
            c.SuperName = sup == 0 ? null : ClassName(cp, sup);
            int ni = d.ReadU2();
            for (int k = 0; k < ni; k++) c.Interfaces.Add(ClassName(cp, d.ReadU2()));

            int nf = d.ReadU2();
            var staticSlotVals = new List<object>();
            for (int k = 0; k < nf; k++)
            {
                int acc = d.ReadU2();
                string fname = (string)cp[d.ReadU2()];
                string fdesc = (string)cp[d.ReadU2()];
                object cv = null;
                int na = d.ReadU2();
                for (int a = 0; a < na; a++)
                {
                    string an = (string)cp[d.ReadU2()];
                    int len = d.ReadInt();
                    byte[] ab = d.ReadBytes(len);
                    if (an == "ConstantValue")
                    {
                        cv = Constant(cp, tags, (ab[0] << 8) | ab[1]);
                    }
                }
                if ((acc & 0x0008) != 0)
                {
                    object val = cv ?? DefaultValue(fdesc);
                    string tkey = Vm.FieldKey(fname, fdesc);
                    c.Statics[fname] = val;
                    c.TypedStatics[tkey] = val;
                    c.StaticSlotMap[tkey] = staticSlotVals.Count;
                    staticSlotVals.Add(val);
                }
                else
                {
                    c.InstFields.Add(new string[] { fname, fdesc });
                }
            }
            if (staticSlotVals.Count > 0) c.StaticSlots = staticSlotVals.ToArray();

            int nm = d.ReadU2();
            for (int k = 0; k < nm; k++)
            {
                int acc = d.ReadU2();
                var m = new JMethod { Owner = c };
                m.Name = (string)cp[d.ReadU2()];
                m.Desc = (string)cp[d.ReadU2()];
                m.IsStatic = (acc & 0x0008) != 0;
                m.IsSynchronized = (acc & 0x0020) != 0;
                m.Params = ParamDescs(m.Desc);
                m.Ret = m.Desc.Substring(m.Desc.IndexOf(')') + 1);
                int na = d.ReadU2();
                for (int a = 0; a < na; a++)
                {
                    string an = (string)cp[d.ReadU2()];
                    int len = d.ReadInt();
                    byte[] ab = d.ReadBytes(len);
                    if (an == "Code") ReadCode(m, ab);
                }
                m.CpRefs = new object[n];
                c.Methods.Add(m);
            }
            if (d.Remaining >= 2)
            {
                int nca = d.ReadU2();
                for (int a = 0; a < nca && d.Remaining >= 6; a++)
                {
                    string an = (string)cp[d.ReadU2()];
                    int len = d.ReadInt();
                    if (len < 0 || len > d.Remaining) break;
                    byte[] ab = d.ReadBytes(len);
                    if (an == "BootstrapMethods") ReadBootstrapMethods(c, ab);
                }
            }
            return c;
        }

        private static void ReadBootstrapMethods(JClass c, byte[] ab)
        {
            var bd = new BigEndianReader(ab);
            int num = bd.ReadU2();
            c.BootstrapMethods = new int[num][];
            for (int i = 0; i < num; i++)
            {
                int mh = bd.ReadU2();
                int nargs = bd.ReadU2();
                var entry = new int[1 + nargs];
                entry[0] = mh;
                for (int j = 0; j < nargs; j++) entry[1 + j] = bd.ReadU2();
                c.BootstrapMethods[i] = entry;
            }
        }

        private static void ReadCode(JMethod m, byte[] ab)
        {
            var cd = new BigEndianReader(ab);
            m.MaxStack = cd.ReadU2();
            m.MaxLocals = cd.ReadU2();
            m.Code = cd.ReadBytes(cd.ReadInt());
            int ne = cd.ReadU2();
            m.Handlers = new int[ne][];
            for (int i = 0; i < ne; i++)
            {
                m.Handlers[i] = new int[4];
                for (int k = 0; k < 4; k++) m.Handlers[i][k] = cd.ReadU2();
            }
        }

        public static string ClassName(object[] cp, int idx)
        {
            return (string)cp[(int)cp[idx]];
        }

        // Constant values for ConstantValue attributes and ldc. A JVM resolves a class constant
        // (tag 7) to java.lang.Class, which the interpreter represents with JClassObj.
        public static object Constant(object[] cp, int[] tags, int idx)
        {
            switch (tags[idx])
            {
                case 3: case 4: case 5: case 6: return cp[idx];
                case 8: return cp[(int)cp[idx]];
                case 7: return JClassObj.Of(ClassName(cp, idx));
                default: throw new ClassFormatException("bad ldc constant tag " + tags[idx]);
            }
        }

        public static object DefaultValue(string d)
        {
            switch (d[0])
            {
                case 'J': return 0L;
                case 'F': return 0f;
                case 'D': return 0d;
                case 'L':
                case '[': return null;
                default: return 0;
            }
        }

        private static readonly Dictionary<string, string[]> ParamCache = new Dictionary<string, string[]>();

        // Parameter descriptors of a method descriptor, e.g. "(I[Ljava/lang/String;)V" -> {"I", "[Ljava/lang/String;"}.
        public static string[] ParamDescs(string desc)
        {
            lock (ParamCache)
            {
                string[] cached;
                if (ParamCache.TryGetValue(desc, out cached)) return cached;
                var outList = new List<string>();
                int i = 1;
                while (desc[i] != ')')
                {
                    int start = i;
                    while (desc[i] == '[') i++;
                    if (desc[i] == 'L') i = desc.IndexOf(';', i) + 1; else i++;
                    outList.Add(desc.Substring(start, i - start));
                }
                cached = outList.ToArray();
                ParamCache[desc] = cached;
                return cached;
            }
        }

        public static bool IsWideDesc(string d) { return d == "J" || d == "D"; }
    }

    // Big-endian reader over a byte array (class files are big-endian), with Java's modified UTF-8.
    internal sealed class BigEndianReader
    {
        private readonly byte[] _b;
        private int _pos;

        public BigEndianReader(byte[] b) { _b = b; }
        public int Remaining { get { return _b.Length - _pos; } }

        public int ReadU1()
        {
            return _b[_pos++];
        }

        public int ReadU2()
        {
            int v = (_b[_pos] << 8) | _b[_pos + 1];
            _pos += 2;
            return v;
        }

        public int ReadInt()
        {
            int v = (_b[_pos] << 24) | (_b[_pos + 1] << 16) | (_b[_pos + 2] << 8) | _b[_pos + 3];
            _pos += 4;
            return v;
        }

        public long ReadLong()
        {
            long hi = (uint)ReadInt();
            long lo = (uint)ReadInt();
            return (hi << 32) | lo;
        }

        // BitConverter.Int32BitsToSingle is not in the UWP (.NET Native) subset, so go through bytes.
        public float ReadFloat()
        {
            byte[] b = BitConverter.GetBytes(ReadInt());
            if (BitConverter.IsLittleEndian == false) Array.Reverse(b);
            return BitConverter.ToSingle(b, 0);
        }

        public double ReadDouble()
        {
            byte[] b = BitConverter.GetBytes(ReadLong());
            if (BitConverter.IsLittleEndian == false) Array.Reverse(b);
            return BitConverter.ToDouble(b, 0);
        }

        public byte[] ReadBytes(int n)
        {
            var r = new byte[n];
            Buffer.BlockCopy(_b, _pos, r, 0, n);
            _pos += n;
            return r;
        }

        // Java's DataInput.readUTF: 2-byte length, then modified UTF-8 (NUL as C0 80, supplementary as surrogate pairs).
        public string ReadModifiedUtf8()
        {
            int len = ReadU2();
            var sb = new StringBuilder(len);
            int end = _pos + len;
            while (_pos < end)
            {
                int c = _b[_pos] & 0xFF;
                if (c < 0x80)
                {
                    sb.Append((char)c);
                    _pos++;
                }
                else if ((c & 0xE0) == 0xC0)
                {
                    sb.Append((char)(((c & 0x1F) << 6) | (_b[_pos + 1] & 0x3F)));
                    _pos += 2;
                }
                else
                {
                    sb.Append((char)(((c & 0x0F) << 12) | ((_b[_pos + 1] & 0x3F) << 6) | (_b[_pos + 2] & 0x3F)));
                    _pos += 3;
                }
            }
            return sb.ToString();
        }
    }
}
