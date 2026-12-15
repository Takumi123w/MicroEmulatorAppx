using System;
using System.IO;
using System.IO.Compression;
using MicroEmu.Interp;
using MicroEmu.Lcdui;

public static class M3gTest
{
    private static int fail;
    private static void Check(string name, bool cond)
    {
        if (cond) Console.WriteLine("PASS " + name);
        else { Console.WriteLine("FAIL " + name); fail++; }
    }

    private static byte[] BuildTestM3gFile()
    {
        // Build an uncompressed section 0 (HeaderObject) + zlib-compressed section 1 (World, Camera, Background)
        var ms = new MemoryStream();
        ms.Write(new byte[] { 0xAB, 0x4A, 0x53, 0x52, 0x31, 0x38, 0x34, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 12);

        // Section 0: HeaderObject (type 0, length 26)
        var sec0 = new MemoryStream();
        using (var bw = new BinaryWriter(sec0))
        {
            bw.Write((byte)0); // type 0
            bw.Write((uint)9); // length
            bw.Write((byte)1); bw.Write((byte)0); // version 1.0
            bw.Write((byte)0); // hasExternalReferences
            bw.Write((uint)0); // totalFileSize
            bw.Write((uint)0); // approxContentSize
            //Wait: length=11 for 2+1+4+4=11? Let's just use 0x0000000B and write 11 bytes + 1 null byte = 12
        }
        // Build clean section 0: 1 byte type + 4 byte len + 12 bytes payload
        byte[] s0obj = new byte[17];
        s0obj[0] = 0; // HeaderObject
        s0obj[1] = 12; // len = 12
        s0obj[5] = 1; s0obj[6] = 0; // ver 1.0
        WriteSection(ms, s0obj, false);

        // Section 1: Object 2 = Background (type 4), Object 3 = Camera (type 5), Object 4 = World (type 22)
        var s1 = new MemoryStream();
        using (var bw = new BinaryWriter(s1))
        {
            // Object 2: Background
            var bg = new MemoryStream();
            using (var b = new BinaryWriter(bg))
            {
                WriteObject3D(b, 100);
                b.Write((byte)0x10); b.Write((byte)0x20); b.Write((byte)0x30); b.Write((byte)0xFF); // RGBA
                b.Write((int)0); // image
                b.Write((byte)32); b.Write((byte)32); // BORDER
                b.Write(0); b.Write(0); b.Write(0); b.Write(0); // crop
                b.Write((byte)1); b.Write((byte)1); // depthClear, colorClear
            }
            WriteObj(bw, 4, bg.ToArray());

            // Object 3: Camera
            var cam = new MemoryStream();
            using (var b = new BinaryWriter(cam))
            {
                WriteNode(b, 101, 0f, 0f, 5f);
                b.Write((byte)50); // PERSPECTIVE
                b.Write(60f); b.Write(1f); b.Write(0.1f); b.Write(100f);
            }
            WriteObj(bw, 5, cam.ToArray());

            // Object 4: World
            var wld = new MemoryStream();
            using (var b = new BinaryWriter(wld))
            {
                WriteNode(b, 102, 0f, 0f, 0f);
                b.Write((uint)1); b.Write((int)3); // 1 child: Camera (index 3)
                b.Write((int)3); // activeCamera = 3
                b.Write((int)2); // background = 2
            }
            WriteObj(bw, 22, wld.ToArray());
        }
        WriteSection(ms, s1.ToArray(), true);
        return ms.ToArray();
    }

    private static void WriteObject3D(BinaryWriter b, int uid)
    {
        b.Write(uid);
        b.Write((uint)0); // animTrackCount
        b.Write((uint)0); // userParamCount
    }

    private static void WriteNode(BinaryWriter b, int uid, float tx, float ty, float tz)
    {
        WriteObject3D(b, uid);
        b.Write((byte)1); // hasComponentTransform
        b.Write(tx); b.Write(ty); b.Write(tz);
        b.Write(1f); b.Write(1f); b.Write(1f);
        b.Write(0f); b.Write(0f); b.Write(0f); b.Write(1f);
        b.Write((byte)0); // hasGeneralTransform
        b.Write((byte)1); // enableRendering
        b.Write((byte)1); // enablePicking
        b.Write((byte)255); // alphaFactor
        b.Write(-1); // scope
        b.Write((byte)0); // hasAlignment
    }

    private static void WriteObj(BinaryWriter bw, byte type, byte[] payload)
    {
        bw.Write(type);
        bw.Write((uint)payload.Length);
        bw.Write(payload);
    }

    private static void WriteSection(Stream dst, byte[] uncomp, bool compress)
    {
        byte[] payload;
        if (!compress)
        {
            payload = uncomp;
        }
        else
        {
            var cms = new MemoryStream();
            cms.WriteByte(0x78); cms.WriteByte(0x9C);
            using (var ds = new DeflateStream(cms, CompressionMode.Compress, true))
                ds.Write(uncomp, 0, uncomp.Length);
            cms.Write(new byte[4], 0, 4); // adler32 placeholder
            payload = cms.ToArray();
        }
        var bw = new BinaryWriter(dst);
        bw.Write((byte)(compress ? 1 : 0));
        bw.Write((uint)(13 + payload.Length));
        bw.Write((uint)uncomp.Length);
        bw.Write(payload);
        bw.Write((uint)0); // checksum
    }

    public static int Main()
    {
        // 1. Constants & type hierarchy
        Check("M3g Camera.PERSPECTIVE", (int)M3g.GetStatic("javax/microedition/m3g/Camera", "PERSPECTIVE") == 50);
        Check("M3g AnimationTrack.TRANSLATION", (int)M3g.GetStatic("javax/microedition/m3g/AnimationTrack", "TRANSLATION") == 275);
        var world = (M3gWorld)M3g.New("javax/microedition/m3g/World");
        Check("World is Group", M3g.IsInstance(world, "javax/microedition/m3g/Group"));
        Check("World is Node", M3g.IsInstance(world, "javax/microedition/m3g/Node"));
        Check("World is Object3D", M3g.IsInstance(world, "javax/microedition/m3g/Object3D"));
        Check("World is not Mesh", !M3g.IsInstance(world, "javax/microedition/m3g/Mesh"));

        // 2. Transform math
        var t = new M3gTransform();
        t.PostTranslate(3f, 4f, 5f);
        var inv = new M3gTransform(t);
        inv.Invert();
        t.PostMultiply(inv);
        var m = new float[16];
        t.Get(m);
        Check("Transform invert*orig = identity", Math.Abs(m[0] - 1f) < 1e-4f && Math.Abs(m[3]) < 1e-4f && Math.Abs(m[7]) < 1e-4f);

        // 3. Binary .m3g Loader (uncompressed + zlib compressed)
        byte[] m3gBytes = BuildTestM3gFile();
        object[] roots = M3gLoader.Load(m3gBytes, 0);
        Check("Loader.load returns 1 root", roots != null && roots.Length == 1);
        var loadedWorld = roots[0] as M3gWorld;
        Check("Loaded root is World", loadedWorld != null);
        Check("Loaded World has Background", loadedWorld != null && loadedWorld.Background != null && (loadedWorld.Background.Color & 0x00FFFFFF) == 0x102030);
        Check("Loaded World has ActiveCamera", loadedWorld != null && loadedWorld.ActiveCamera != null && loadedWorld.ActiveCamera.Tz == 5f);
        Check("World.find(101) finds Camera", loadedWorld != null && ReferenceEquals(loadedWorld.Find(101), loadedWorld.ActiveCamera));

        // 4. Software 3D Rasterization
        int[] fb = new int[64 * 64];
        var g = new Graphics(fb, 64, 64);
        var jg = new JGraphics(g);
        var g3d = (M3gGraphics3D)M3g.InvokeStatic(null, "javax/microedition/m3g/Graphics3D", "getInstance", "()Ljavax/microedition/m3g/Graphics3D;", null);

        var pos = new M3gVertexArray(3, 3, 2);
        pos.Set(0, 3, new short[] { -1, -1, 0,  1, -1, 0,  0, 1, 0 });
        var vb = new M3gVertexBuffer();
        vb.Positions = pos;
        vb.DefaultColor = unchecked((int)0xFFFF0000); // red
        var ib = new M3gTriangleStripArray(0, new int[] { 3 });
        var app = new M3gAppearance { UserId = 777 };
        var pm = new M3gPolygonMode { Culling = M3g.POLY_CULL_NONE };
        app.PolygonMode = pm;
        var mesh = new M3gMesh { Vertices = vb, Submeshes = new M3gIndexBuffer[] { ib }, Appearances = new M3gAppearance[] { app } };
        loadedWorld.AddChild(mesh);
        Check("World.find(777) finds Mesh Appearance", ReferenceEquals(loadedWorld.Find(777), app));
        var dupMesh = (M3gMesh)mesh.Duplicate();
        dupMesh.PostRotate(90f, 0f, 1f, 0f);
        Check("Duplicate mesh has independent OrientMat", !ReferenceEquals(dupMesh.OrientMat, mesh.OrientMat) && mesh.OrientMat[0] == 1f);

        M3g.InvokeVirtual(null, g3d, "bindTarget", "(Ljava/lang/Object;)V", new object[] { jg });
        M3g.InvokeVirtual(null, g3d, "setViewport", "(IIII)V", new object[] { 0, 0, 64, 64 });
        M3g.InvokeVirtual(null, g3d, "render", "(Ljavax/microedition/m3g/World;)V", new object[] { loadedWorld });
        M3g.InvokeVirtual(null, g3d, "releaseTarget", "()V", null);

        int centerPx = fb[32 * 64 + 32];
        int cornerPx = fb[0];
        Check("Rasterized triangle center is red", centerPx == unchecked((int)0xFFFF0000));
        Check("Rasterized background corner is 0x102030", cornerPx == unchecked((int)0xFF102030));

        // 5. RenderNode ignores node's own transform (uses passed Transform)
        mesh.Tx = 50f; // move far off-screen if erroneously applied
        M3g.InvokeVirtual(null, g3d, "bindTarget", "(Ljava/lang/Object;)V", new object[] { jg });
        M3g.InvokeVirtual(null, g3d, "setViewport", "(IIII)V", new object[] { 0, 0, 64, 64 });
        M3g.InvokeVirtual(null, g3d, "clear", "(Ljavax/microedition/m3g/Background;)V", new object[] { loadedWorld.Background });
        M3g.InvokeVirtual(null, g3d, "render", "(Ljavax/microedition/m3g/Node;Ljavax/microedition/m3g/Transform;)V", new object[] { mesh, new M3gTransform() });
        M3g.InvokeVirtual(null, g3d, "releaseTarget", "()V", null);
        Check("RenderNode uses passed transform, ignoring node Tx", fb[32 * 64 + 32] == unchecked((int)0xFFFF0000));

        // 6. Node.align aligns Z axis toward target ORIGIN
        var alignTarget = new M3gGroup { Tx = 10f, Ty = 0f, Tz = 0f };
        var alignNode = new M3gGroup { Tx = 0f, Ty = 0f, Tz = 0f };
        loadedWorld.AddChild(alignTarget);
        loadedWorld.AddChild(alignNode);
        alignNode.ZRef = alignTarget;
        alignNode.ZTarget = M3g.NODE_ORIGIN;
        alignNode.Align(loadedWorld);
        Check("Node.align points Z axis toward +X target", Math.Abs(alignNode.OrientMat[2] - 1f) < 1e-4f && Math.Abs(alignNode.OrientMat[10]) < 1e-4f);

        if (fail == 0) Console.WriteLine("ALL PASS");
        return fail == 0 ? 0 : 1;
    }
}
