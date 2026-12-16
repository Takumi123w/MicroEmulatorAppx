// JSR-184 (.m3g) binary file loader and PNG/Image2D fallback for Loader.load().
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using MicroEmu.Lcdui;

namespace MicroEmu.Interp
{
    public static class M3gLoader
    {
        private static readonly byte[] Magic = new byte[]
        {
            0xAB, 0x4A, 0x53, 0x52, 0x31, 0x38, 0x34, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A
        };

        public static object[] Load(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentNullException("name");
            byte[] data = Image.ResourceLoader != null ? Image.ResourceLoader(name) : null;
            if (data == null && name.StartsWith("/", StringComparison.Ordinal))
                data = Image.ResourceLoader != null ? Image.ResourceLoader(name.Substring(1)) : null;
            if (data == null) throw new IOException("M3G resource not found: " + name);
            return Load(data, 0);
        }

        public static object[] Load(byte[] data, int offset)
        {
            if (data == null) throw new NullReferenceException("data");
            if (offset < 0 || offset >= data.Length) throw new IndexOutOfRangeException("offset");

            if (!HasMagic(data, offset))
            {
                // JSR-184 allows Loader.load to load PNG/image files as a single Image2D.
                var img = Image.CreateImage(data, offset, data.Length - offset);
                return new object[] { new M3gImage2D(M3g.IMG_RGBA, img) };
            }

            var objects = new List<object>();
            objects.Add(null); // index 0 is null in M3G
            var types = new List<int>();
            types.Add(-1);
            var refd = new HashSet<int>();

            int pos = offset + Magic.Length;
            while (pos + 13 <= data.Length)
            {
                byte comp = data[pos];
                uint totalLen = ReadUInt32(data, pos + 1);
                uint uncompLen = ReadUInt32(data, pos + 5);
                if (totalLen < 13 || pos + (int)totalLen > data.Length) break;

                int objPayloadLen = (int)totalLen - 13;
                byte[] sectionBytes;
                if (comp == 0)
                {
                    sectionBytes = new byte[objPayloadLen];
                    Buffer.BlockCopy(data, pos + 9, sectionBytes, 0, objPayloadLen);
                }
                else if (comp == 1)
                {
                    sectionBytes = InflateZlib(data, pos + 9, objPayloadLen, (int)uncompLen);
                }
                else
                {
                    throw new IOException("Unsupported M3G compression scheme: " + comp);
                }

                ParseSection(sectionBytes, objects, types, refd);
                pos += (int)totalLen;
            }

            var roots = new List<object>();
            for (int i = 1; i < objects.Count; i++)
            {
                if (types[i] != 0 && types[i] != 255 && objects[i] != null && !refd.Contains(i))
                    roots.Add(objects[i]);
            }
            // Diagnostics: every object in the file with its M3G type, user ID and emulator class.
            Libraries.LogLine("[M3G] loaded " + objects.Count + " objects, " + roots.Count + " roots");
            for (int i = 1; i < objects.Count; i++)
            {
                var m = objects[i] as M3gObject3D;
                Libraries.LogLine("[M3G]   #" + i + " type=" + types[i] + " class=" + (objects[i] == null ? "null" : objects[i].GetType().Name)
                    + (m != null ? " userID=" + m.UserId : "") + (refd.Contains(i) ? " (referenced)" : ""));
            }
            return roots.ToArray();
        }

        private static bool HasMagic(byte[] data, int offset)
        {
            if (offset + Magic.Length > data.Length) return false;
            for (int i = 0; i < Magic.Length; i++)
                if (data[offset + i] != Magic[i]) return false;
            return true;
        }

        private static byte[] InflateZlib(byte[] src, int offset, int len, int expectedLen)
        {
            if (len < 2) return new byte[0];
            int hdr = 2;
            if ((src[offset + 1] & 0x20) != 0 && len >= 6) hdr = 6; // FDICT
            int deflateLen = Math.Max(0, len - hdr - 4);
            using (var ms = new MemoryStream(src, offset + hdr, deflateLen, false))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            {
                var outBuf = new byte[Math.Max(1, expectedLen)];
                int total = 0;
                while (total < outBuf.Length)
                {
                    int n = ds.Read(outBuf, total, outBuf.Length - total);
                    if (n <= 0) break;
                    total += n;
                }
                return outBuf;
            }
        }

        private sealed class Reader
        {
            private readonly byte[] _b;
            private int _p;
            private readonly int _end;

            public Reader(byte[] b, int start, int len)
            {
                _b = b; _p = start; _end = Math.Min(b.Length, start + len);
            }

            public bool HasMore { get { return _p < _end; } }
            public int Remaining { get { return _end - _p; } }
            public void Skip(int n) { _p = Math.Min(_end, _p + n); }

            public byte ReadByte() { return _p < _end ? _b[_p++] : (byte)0; }
            public sbyte ReadSByte() { return (sbyte)ReadByte(); }
            public bool ReadBool() { return ReadByte() != 0; }
            public ushort ReadUInt16()
            {
                if (_p + 2 > _end) { _p = _end; return 0; }
                ushort v = (ushort)(_b[_p] | (_b[_p + 1] << 8));
                _p += 2;
                return v;
            }
            public short ReadInt16() { return (short)ReadUInt16(); }
            public uint ReadUInt32()
            {
                if (_p + 4 > _end) { _p = _end; return 0; }
                uint v = (uint)(_b[_p] | (_b[_p + 1] << 8) | (_b[_p + 2] << 16) | (_b[_p + 3] << 24));
                _p += 4;
                return v;
            }
            public int ReadInt32() { return (int)ReadUInt32(); }
            public float ReadFloat()
            {
                if (_p + 4 > _end) { _p = _end; return 0f; }
                var tmp = new byte[4];
                if (!BitConverter.IsLittleEndian)
                {
                    tmp[0] = _b[_p + 3]; tmp[1] = _b[_p + 2]; tmp[2] = _b[_p + 1]; tmp[3] = _b[_p];
                    _p += 4;
                    return BitConverter.ToSingle(tmp, 0);
                }
                float f = BitConverter.ToSingle(_b, _p);
                _p += 4;
                return f;
            }
            public byte[] ReadBytes(int n)
            {
                int avail = Math.Max(0, Math.Min(n, _end - _p));
                var r = new byte[avail];
                Buffer.BlockCopy(_b, _p, r, 0, avail);
                _p += avail;
                return r;
            }
            public string ReadUtf8()
            {
                var bytes = new List<byte>();
                while (_p < _end)
                {
                    byte c = _b[_p++];
                    if (c == 0) break;
                    bytes.Add(c);
                }
                return Encoding.UTF8.GetString(bytes.ToArray());
            }
            public int ReadColorRGB()
            {
                int r = ReadByte(), g = ReadByte(), b = ReadByte();
                return (r << 16) | (g << 8) | b;
            }
            public int ReadColorRGBA()
            {
                int r = ReadByte(), g = ReadByte(), b = ReadByte(), a = ReadByte();
                return (a << 24) | (r << 16) | (g << 8) | b;
            }
            public float[] ReadFloatArray(int count)
            {
                var f = new float[count];
                for (int i = 0; i < count; i++) f[i] = ReadFloat();
                return f;
            }
        }

        private static uint ReadUInt32(byte[] b, int p)
        {
            return (uint)(b[p] | (b[p + 1] << 8) | (b[p + 2] << 16) | (b[p + 3] << 24));
        }

        private static T Ref<T>(List<object> objs, HashSet<int> refd, int idx) where T : class
        {
            if (idx <= 0 || idx >= objs.Count) return null;
            refd.Add(idx);
            return objs[idx] as T;
        }

        private static void ParseSection(byte[] sec, List<object> objs, List<int> types, HashSet<int> refd)
        {
            int pos = 0;
            while (pos + 5 <= sec.Length)
            {
                byte objType = sec[pos];
                uint objLen = ReadUInt32(sec, pos + 1);
                pos += 5;
                int len = (int)Math.Min((long)objLen, sec.Length - pos);
                var r = new Reader(sec, pos, len);
                pos += len;

                object obj = ParseObject(objType, r, objs, refd);
                objs.Add(obj);
                types.Add(objType);
            }
        }

        private static object ParseObject(int type, Reader r, List<object> objs, HashSet<int> refd)
        {
            switch (type)
            {
                case 0: // HeaderObject
                    return new object();
                case 255: // ExternalReference
                {
                    string uri = r.ReadUtf8();
                    try
                    {
                        var ext = Load(uri);
                        return ext.Length > 0 ? ext[0] : null;
                    }
                    catch { return null; }
                }
                case 1: // AnimationController
                {
                    var ac = new M3gAnimationController();
                    ReadObject3D(ac, r, objs, refd);
                    ac.Speed = r.ReadFloat();
                    ac.Weight = r.ReadFloat();
                    ac.ActiveStart = r.ReadInt32();
                    ac.ActiveEnd = r.ReadInt32();
                    ac.HasActiveInterval = ac.ActiveStart != ac.ActiveEnd;
                    ac.RefSeqTime = r.ReadFloat();
                    ac.RefWorldTime = r.ReadInt32();
                    return ac;
                }
                case 2: // AnimationTrack
                {
                    // Note: Object3D fields come first, then keyframeSequence, animationController, propertyID
                    int dummyUid = 0;
                    var tracks = new List<M3gAnimationTrack>();
                    ReadObject3DRaw(r, objs, refd, out dummyUid, tracks);
                    var seq = Ref<M3gKeyframeSequence>(objs, refd, r.ReadInt32());
                    var ctrl = Ref<M3gAnimationController>(objs, refd, r.ReadInt32());
                    int prop = r.ReadInt32();
                    var at = new M3gAnimationTrack(seq, prop) { Controller = ctrl, UserId = dummyUid };
                    at.AnimationTracks.AddRange(tracks);
                    return at;
                }
                case 3: // Appearance
                {
                    var ap = new M3gAppearance();
                    ReadObject3D(ap, r, objs, refd);
                    ap.Layer = r.ReadSByte();
                    ap.CompositingMode = Ref<M3gCompositingMode>(objs, refd, r.ReadInt32());
                    ap.Fog = Ref<M3gFog>(objs, refd, r.ReadInt32());
                    ap.PolygonMode = Ref<M3gPolygonMode>(objs, refd, r.ReadInt32());
                    ap.Material = Ref<M3gMaterial>(objs, refd, r.ReadInt32());
                    uint texCount = r.ReadUInt32();
                    for (uint i = 0; i < texCount; i++)
                    {
                        var tex = Ref<M3gTexture2D>(objs, refd, r.ReadInt32());
                        if (i < ap.Textures.Length) ap.Textures[i] = tex;
                    }
                    return ap;
                }
                case 4: // Background
                {
                    var bg = new M3gBackground();
                    ReadObject3D(bg, r, objs, refd);
                    bg.Color = r.ReadColorRGBA();
                    bg.Image = Ref<M3gImage2D>(objs, refd, r.ReadInt32());
                    bg.ModeX = r.ReadByte();
                    bg.ModeY = r.ReadByte();
                    bg.CropX = r.ReadInt32();
                    bg.CropY = r.ReadInt32();
                    bg.CropW = r.ReadInt32();
                    bg.CropH = r.ReadInt32();
                    bg.DepthClearEnable = r.ReadBool();
                    bg.ColorClearEnable = r.ReadBool();
                    return bg;
                }
                case 5: // Camera
                {
                    var cam = new M3gCamera();
                    ReadNode(cam, r, objs, refd);
                    cam.ProjectionType = r.ReadByte();
                    if (cam.ProjectionType == M3g.CAMERA_GENERIC)
                    {
                        cam.GenericMatrix.Set(r.ReadFloatArray(16));
                    }
                    else
                    {
                        float fovy = r.ReadFloat();
                        float aspect = r.ReadFloat();
                        float near = r.ReadFloat();
                        float far = r.ReadFloat();
                        if (cam.ProjectionType == M3g.CAMERA_PARALLEL) cam.SetParallel(fovy, aspect, near, far);
                        else cam.SetPerspective(fovy, aspect, near, far);
                    }
                    return cam;
                }
                case 6: // CompositingMode
                {
                    var cm = new M3gCompositingMode();
                    ReadObject3D(cm, r, objs, refd);
                    cm.DepthTest = r.ReadBool();
                    cm.DepthWrite = r.ReadBool();
                    cm.ColorWrite = r.ReadBool();
                    cm.AlphaWrite = r.ReadBool();
                    cm.Blending = r.ReadByte();
                    cm.AlphaThreshold = r.ReadByte() / 255f;
                    cm.DepthOffsetFactor = r.ReadFloat();
                    cm.DepthOffsetUnits = r.ReadFloat();
                    return cm;
                }
                case 7: // Fog
                {
                    var f = new M3gFog();
                    ReadObject3D(f, r, objs, refd);
                    f.Color = r.ReadColorRGB();
                    f.Mode = r.ReadByte();
                    if (f.Mode == M3g.FOG_EXPONENTIAL) f.Density = r.ReadFloat();
                    else { f.Near = r.ReadFloat(); f.Far = r.ReadFloat(); }
                    return f;
                }
                case 8: // PolygonMode
                {
                    var pm = new M3gPolygonMode();
                    ReadObject3D(pm, r, objs, refd);
                    pm.Culling = r.ReadByte();
                    pm.Shading = r.ReadByte();
                    pm.Winding = r.ReadByte();
                    pm.TwoSidedLighting = r.ReadBool();
                    pm.LocalCameraLighting = r.ReadBool();
                    pm.PerspectiveCorrection = r.ReadBool();
                    return pm;
                }
                case 9: // Group
                {
                    var g = new M3gGroup();
                    ReadNode(g, r, objs, refd);
                    uint cc = r.ReadUInt32();
                    for (uint i = 0; i < cc; i++)
                    {
                        var child = Ref<M3gNode>(objs, refd, r.ReadInt32());
                        if (child != null && child.Parent == null) g.AddChild(child);
                    }
                    return g;
                }
                case 10: // Image2D
                {
                    int uid; var tracks = new List<M3gAnimationTrack>();
                    ReadObject3DRaw(r, objs, refd, out uid, tracks);
                    int fmt = r.ReadByte();
                    bool mut = r.ReadBool();
                    int w = r.ReadInt32();
                    int h = r.ReadInt32();
                    M3gImage2D img;
                    if (!mut)
                    {
                        uint palLen = r.ReadUInt32();
                        byte[] pal = palLen > 0 ? r.ReadBytes((int)palLen) : null;
                        uint pixLen = r.ReadUInt32();
                        byte[] pix = pixLen > 0 ? r.ReadBytes((int)pixLen) : null;
                        img = new M3gImage2D(fmt, w, h, pix, pal);
                    }
                    else
                    {
                        img = new M3gImage2D(fmt, w, h);
                    }
                    img.UserId = uid;
                    img.AnimationTracks.AddRange(tracks);
                    return img;
                }
                case 11: // TriangleStripArray
                {
                    int uid; var tracks = new List<M3gAnimationTrack>();
                    ReadObject3DRaw(r, objs, refd, out uid, tracks);
                    byte enc = r.ReadByte();
                    int[] indices;
                    int firstIdx = 0;
                    if (enc == 0 || enc == 1 || enc == 2)
                    {
                        firstIdx = enc == 0 ? r.ReadInt32() : (enc == 1 ? r.ReadByte() : r.ReadUInt16());
                        uint sc = r.ReadUInt32();
                        var strips = new int[sc];
                        for (uint i = 0; i < sc; i++) strips[i] = r.ReadInt32();
                        var tsa = new M3gTriangleStripArray(firstIdx, strips) { UserId = uid };
                        tsa.AnimationTracks.AddRange(tracks);
                        return tsa;
                    }
                    else
                    {
                        uint ic = r.ReadUInt32();
                        indices = new int[ic];
                        for (uint i = 0; i < ic; i++)
                            indices[i] = enc == 128 ? r.ReadInt32() : (enc == 129 ? r.ReadByte() : r.ReadUInt16());
                        uint sc = r.ReadUInt32();
                        var strips = new int[sc];
                        for (uint i = 0; i < sc; i++) strips[i] = r.ReadInt32();
                        var tsa = new M3gTriangleStripArray(indices, strips) { UserId = uid };
                        tsa.AnimationTracks.AddRange(tracks);
                        return tsa;
                    }
                }
                case 12: // Light
                {
                    var l = new M3gLight();
                    ReadNode(l, r, objs, refd);
                    l.ConstAtten = r.ReadFloat();
                    l.LinearAtten = r.ReadFloat();
                    l.QuadAtten = r.ReadFloat();
                    l.Color = r.ReadColorRGB();
                    l.Mode = r.ReadByte();
                    l.Intensity = r.ReadFloat();
                    l.SpotAngle = r.ReadFloat();
                    l.SpotExponent = r.ReadFloat();
                    return l;
                }
                case 13: // Material
                {
                    var m = new M3gMaterial();
                    ReadObject3D(m, r, objs, refd);
                    m.AmbientColor = r.ReadColorRGB();
                    m.DiffuseColor = r.ReadColorRGBA();
                    m.EmissiveColor = r.ReadColorRGB();
                    m.SpecularColor = r.ReadColorRGB();
                    m.Shininess = r.ReadFloat();
                    m.VertexColorTracking = r.ReadBool();
                    return m;
                }
                case 14: // Mesh
                {
                    var m = new M3gMesh();
                    ReadMesh(m, r, objs, refd);
                    return m;
                }
                case 15: // MorphingMesh
                {
                    var mm = new M3gMorphingMesh();
                    ReadMesh(mm, r, objs, refd);
                    uint tc = r.ReadUInt32();
                    mm.Targets = new M3gVertexBuffer[tc];
                    mm.Weights = new float[tc];
                    for (uint i = 0; i < tc; i++)
                    {
                        mm.Targets[i] = Ref<M3gVertexBuffer>(objs, refd, r.ReadInt32());
                        mm.Weights[i] = r.ReadFloat();
                    }
                    return mm;
                }
                case 16: // SkinnedMesh
                {
                    var sm = new M3gSkinnedMesh();
                    ReadMesh(sm, r, objs, refd);
                    sm.Skeleton = Ref<M3gGroup>(objs, refd, r.ReadInt32());
                    uint bc = r.ReadUInt32();
                    for (uint i = 0; i < bc; i++)
                    {
                        var bone = Ref<M3gNode>(objs, refd, r.ReadInt32());
                        int first = r.ReadInt32();
                        int count = r.ReadInt32();
                        int weight = r.ReadInt32();
                        sm.Bones.Add(new M3gSkinnedMesh.BoneWeight
                        {
                            Bone = bone, FirstVertex = first, NumVertices = count, Weight = weight
                        });
                    }
                    return sm;
                }
                case 17: // Texture2D
                {
                    var t = new M3gTexture2D();
                    ReadTransformable(t, r, objs, refd);
                    t.Image = Ref<M3gImage2D>(objs, refd, r.ReadInt32());
                    t.BlendColor = r.ReadColorRGB();
                    t.Blending = r.ReadByte();
                    t.WrapS = r.ReadByte();
                    t.WrapT = r.ReadByte();
                    t.LevelFilter = r.ReadByte();
                    t.ImageFilter = r.ReadByte();
                    return t;
                }
                case 18: // Sprite3D
                {
                    var s = new M3gSprite3D();
                    ReadNode(s, r, objs, refd);
                    s.Image = Ref<M3gImage2D>(objs, refd, r.ReadInt32());
                    s.Appearance = Ref<M3gAppearance>(objs, refd, r.ReadInt32());
                    s.Scaled = r.ReadBool();
                    s.CropX = r.ReadInt32();
                    s.CropY = r.ReadInt32();
                    s.CropW = r.ReadInt32();
                    s.CropH = r.ReadInt32();
                    return s;
                }
                case 19: // KeyframeSequence
                {
                    int uid; var tracks = new List<M3gAnimationTrack>();
                    ReadObject3DRaw(r, objs, refd, out uid, tracks);
                    byte interp = r.ReadByte();
                    byte repeat = r.ReadByte();
                    byte enc = r.ReadByte();
                    int duration = r.ReadInt32();
                    int vFirst = r.ReadInt32();
                    int vLast = r.ReadInt32();
                    uint compCount = r.ReadUInt32();
                    uint kfCount = r.ReadUInt32();
                    var ks = new M3gKeyframeSequence((int)kfCount, (int)compCount, interp)
                    {
                        UserId = uid,
                        RepeatMode = repeat,
                        Duration = duration,
                        ValidFirst = vFirst,
                        ValidLast = vLast
                    };
                    ks.AnimationTracks.AddRange(tracks);
                    if (enc == 0)
                    {
                        var val = new float[compCount];
                        for (int i = 0; i < kfCount; i++)
                        {
                            int time = r.ReadInt32();
                            for (int c = 0; c < compCount; c++) val[c] = r.ReadFloat();
                            ks.SetKeyframe(i, time, val);
                        }
                    }
                    else
                    {
                        var bias = r.ReadFloatArray((int)compCount);
                        var scale = r.ReadFloatArray((int)compCount);
                        var val = new float[compCount];
                        for (int i = 0; i < kfCount; i++)
                        {
                            int time = r.ReadInt32();
                            for (int c = 0; c < compCount; c++)
                            {
                                float norm = enc == 1 ? r.ReadByte() / 255f : r.ReadUInt16() / 65535f;
                                val[c] = bias[c] + norm * scale[c];
                            }
                            ks.SetKeyframe(i, time, val);
                        }
                    }
                    return ks;
                }
                case 20: // VertexArray
                {
                    int uid; var tracks = new List<M3gAnimationTrack>();
                    ReadObject3DRaw(r, objs, refd, out uid, tracks);
                    int compSize = r.ReadByte();
                    int compCount = r.ReadByte();
                    byte enc = r.ReadByte();
                    int vCount = r.ReadUInt16();
                    var va = new M3gVertexArray(vCount, compCount, compSize) { UserId = uid };
                    va.AnimationTracks.AddRange(tracks);
                    if (compSize == 1)
                    {
                        var acc = new int[compCount];
                        for (int i = 0; i < vCount; i++)
                        {
                            for (int c = 0; c < compCount; c++)
                            {
                                int v = r.ReadSByte();
                                if (enc == 1) { v = (sbyte)(acc[c] + v); acc[c] = v; }
                                va.ByteData[i * compCount + c] = (sbyte)v;
                            }
                        }
                    }
                    else
                    {
                        var acc = new int[compCount];
                        for (int i = 0; i < vCount; i++)
                        {
                            for (int c = 0; c < compCount; c++)
                            {
                                int v = r.ReadInt16();
                                if (enc == 1) { v = (short)(acc[c] + v); acc[c] = v; }
                                va.ShortData[i * compCount + c] = (short)v;
                            }
                        }
                    }
                    return va;
                }
                case 21: // VertexBuffer
                {
                    var vb = new M3gVertexBuffer();
                    ReadObject3D(vb, r, objs, refd);
                    vb.DefaultColor = r.ReadColorRGBA();
                    vb.Positions = Ref<M3gVertexArray>(objs, refd, r.ReadInt32());
                    vb.PosBias[0] = r.ReadFloat(); vb.PosBias[1] = r.ReadFloat(); vb.PosBias[2] = r.ReadFloat();
                    vb.PosScale = r.ReadFloat();
                    vb.Normals = Ref<M3gVertexArray>(objs, refd, r.ReadInt32());
                    vb.Colors = Ref<M3gVertexArray>(objs, refd, r.ReadInt32());
                    uint tcCount = r.ReadUInt32();
                    for (uint i = 0; i < tcCount; i++)
                    {
                        var tc = Ref<M3gVertexArray>(objs, refd, r.ReadInt32());
                        float b0 = r.ReadFloat(), b1 = r.ReadFloat(), b2 = r.ReadFloat(), sc = r.ReadFloat();
                        if (i < vb.TexCoords.Length)
                        {
                            vb.TexCoords[i] = tc;
                            vb.TexBias[i][0] = b0; vb.TexBias[i][1] = b1; vb.TexBias[i][2] = b2;
                            vb.TexScale[i] = sc;
                        }
                    }
                    return vb;
                }
                case 22: // World
                {
                    var w = new M3gWorld();
                    ReadNode(w, r, objs, refd);
                    uint cc = r.ReadUInt32();
                    for (uint i = 0; i < cc; i++)
                    {
                        var child = Ref<M3gNode>(objs, refd, r.ReadInt32());
                        if (child != null && child.Parent == null) w.AddChild(child);
                    }
                    w.ActiveCamera = Ref<M3gCamera>(objs, refd, r.ReadInt32());
                    w.Background = Ref<M3gBackground>(objs, refd, r.ReadInt32());
                    return w;
                }
                default:
                    return new JM3GObject("javax/microedition/m3g/Object3D");
            }
        }

        private static void ReadObject3DRaw(Reader r, List<object> objs, HashSet<int> refd, out int uid, List<M3gAnimationTrack> tracks)
        {
            uid = r.ReadInt32();
            uint atc = r.ReadUInt32();
            for (uint i = 0; i < atc; i++)
            {
                var at = Ref<M3gAnimationTrack>(objs, refd, r.ReadInt32());
                if (at != null) tracks.Add(at);
            }
            uint upc = r.ReadUInt32();
            for (uint i = 0; i < upc; i++)
            {
                r.ReadUInt32(); // parameterID
                uint plen = r.ReadUInt32();
                r.Skip((int)plen);
            }
        }

        private static void ReadObject3D(M3gObject3D obj, Reader r, List<object> objs, HashSet<int> refd)
        {
            int uid;
            ReadObject3DRaw(r, objs, refd, out uid, obj.AnimationTracks);
            obj.UserId = uid;
        }

        private static void ReadTransformable(M3gTransformable t, Reader r, List<object> objs, HashSet<int> refd)
        {
            ReadObject3D(t, r, objs, refd);
            if (r.ReadBool())
            {
                t.Tx = r.ReadFloat(); t.Ty = r.ReadFloat(); t.Tz = r.ReadFloat();
                t.Sx = r.ReadFloat(); t.Sy = r.ReadFloat(); t.Sz = r.ReadFloat();
                float angle = r.ReadFloat(), ax = r.ReadFloat(), ay = r.ReadFloat(), az = r.ReadFloat();
                t.SetOrientation(angle, ax, ay, az);
            }
            if (r.ReadBool())
            {
                t.ExtraTransform = new M3gTransform();
                t.ExtraTransform.Set(r.ReadFloatArray(16));
            }
        }

        private static void ReadNode(M3gNode n, Reader r, List<object> objs, HashSet<int> refd)
        {
            ReadTransformable(n, r, objs, refd);
            n.RenderingEnabled = r.ReadBool();
            n.PickingEnabled = r.ReadBool();
            n.AlphaFactor = r.ReadByte() / 255f;
            n.Scope = r.ReadInt32();
            if (r.ReadBool())
            {
                n.ZTarget = r.ReadByte();
                n.YTarget = r.ReadByte();
                n.ZRef = Ref<M3gNode>(objs, refd, r.ReadInt32());
                n.YRef = Ref<M3gNode>(objs, refd, r.ReadInt32());
            }
        }

        private static void ReadMesh(M3gMesh m, Reader r, List<object> objs, HashSet<int> refd)
        {
            ReadNode(m, r, objs, refd);
            m.Vertices = Ref<M3gVertexBuffer>(objs, refd, r.ReadInt32());
            uint sc = r.ReadUInt32();
            m.Submeshes = new M3gIndexBuffer[sc];
            m.Appearances = new M3gAppearance[sc];
            for (uint i = 0; i < sc; i++)
            {
                m.Submeshes[i] = Ref<M3gIndexBuffer>(objs, refd, r.ReadInt32());
                m.Appearances[i] = Ref<M3gAppearance>(objs, refd, r.ReadInt32());
            }
        }
    }
}
