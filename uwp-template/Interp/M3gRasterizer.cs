// Software 3D rasterizer for JSR-184 (Graphics3D).
using System;
using System.Collections.Generic;
using System.Threading;
using MicroEmu.Lcdui;

namespace MicroEmu.Interp
{
    public static class M3gRasterizer
    {
        private static int _dbgWorldCalls;
        private static int _dbgNodeCalls;
        private static int _dbgMeshCalls;
        private static int _dbgDrawItems;
        private static int _dbgSprites;
        private static int _dbgTris;
        private static int _dbgDrawn;
        private static int _dbgCulled;
        private static int _dbgTexItems;
        private static int _dbgUntexItems;
        private static int _dbgSkipped;
        private static int _dbgClears;
        private static long _dbgPxTested;
        private static long _dbgPxWritten;
        private static long _dbgTriArea;
        private static int _dbgLastVx;
        private static int _dbgLastVy;
        private static int _dbgLastVw;
        private static int _dbgLastVh;
        private static int _dbgMinX = int.MaxValue;
        private static int _dbgMinY = int.MaxValue;
        private static int _dbgMaxX = int.MinValue;
        private static int _dbgMaxY = int.MinValue;
        private static long _dbgRenderTicks;
        private static long _dbgLastLogTicks;

        private static int _warnNoTarget;
        private static int _warnNoCamera;
        private static int _warnEmptyVp;
        private static int _warnNoPos;
        private static int _warnNoIdx;

        [ThreadStatic] private static Vert[] _clipIn;
        [ThreadStatic] private static Vert[] _clipOut;

        private static void WarnOnce(ref int flag, string msg)
        {
            if (Interlocked.CompareExchange(ref flag, 1, 0) == 0)
                Vm.Log("[M3G] warn: " + msg);
        }

        private static void UpdateBounds(int minX, int minY, int maxX, int maxY)
        {
            int cur;
            while (minX < (cur = Volatile.Read(ref _dbgMinX)))
                Interlocked.CompareExchange(ref _dbgMinX, minX, cur);
            while (minY < (cur = Volatile.Read(ref _dbgMinY)))
                Interlocked.CompareExchange(ref _dbgMinY, minY, cur);
            while (maxX > (cur = Volatile.Read(ref _dbgMaxX)))
                Interlocked.CompareExchange(ref _dbgMaxX, maxX, cur);
            while (maxY > (cur = Volatile.Read(ref _dbgMaxY)))
                Interlocked.CompareExchange(ref _dbgMaxY, maxY, cur);
        }

        private static void Log3DStats(M3gGraphics3D g3d)
        {
            long now = DateTime.UtcNow.Ticks;
            long prev = Interlocked.Read(ref _dbgLastLogTicks);
            if (prev == 0) { Interlocked.CompareExchange(ref _dbgLastLogTicks, now, 0); return; }
            if (now - prev < TimeSpan.TicksPerSecond) return;
            if (Interlocked.CompareExchange(ref _dbgLastLogTicks, now, prev) != prev) return;
            int worlds = Interlocked.Exchange(ref _dbgWorldCalls, 0);
            int nodes = Interlocked.Exchange(ref _dbgNodeCalls, 0);
            int meshes = Interlocked.Exchange(ref _dbgMeshCalls, 0);
            int items = Interlocked.Exchange(ref _dbgDrawItems, 0);
            int sprites = Interlocked.Exchange(ref _dbgSprites, 0);
            int tris = Interlocked.Exchange(ref _dbgTris, 0);
            int drawn = Interlocked.Exchange(ref _dbgDrawn, 0);
            int culled = Interlocked.Exchange(ref _dbgCulled, 0);
            int tex = Interlocked.Exchange(ref _dbgTexItems, 0);
            int untex = Interlocked.Exchange(ref _dbgUntexItems, 0);
            int skipped = Interlocked.Exchange(ref _dbgSkipped, 0);
            int clears = Interlocked.Exchange(ref _dbgClears, 0);
            long pxTested = Interlocked.Exchange(ref _dbgPxTested, 0);
            long pxWritten = Interlocked.Exchange(ref _dbgPxWritten, 0);
            long triArea = Interlocked.Exchange(ref _dbgTriArea, 0);
            int minX = Interlocked.Exchange(ref _dbgMinX, int.MaxValue);
            int minY = Interlocked.Exchange(ref _dbgMinY, int.MaxValue);
            int maxX = Interlocked.Exchange(ref _dbgMaxX, int.MinValue);
            int maxY = Interlocked.Exchange(ref _dbgMaxY, int.MinValue);
            long ticks = Interlocked.Exchange(ref _dbgRenderTicks, 0);
            int calls = worlds + nodes + meshes;
            if (calls == 0 && skipped == 0 && clears == 0) return;
            int totalMs = (int)(ticks / TimeSpan.TicksPerMillisecond);
            int avgMs = calls > 0 ? totalMs / calls : 0;
            int vx = Volatile.Read(ref _dbgLastVx);
            int vy = Volatile.Read(ref _dbgLastVy);
            int vw = g3d.HasViewport ? g3d.ViewportW : g3d.ZWidth;
            int vh = g3d.HasViewport ? g3d.ViewportH : g3d.ZHeight;
            if (vw == 0 && vh == 0)
            {
                vw = Volatile.Read(ref _dbgLastVw);
                vh = Volatile.Read(ref _dbgLastVh);
            }
            string areaStr = minX <= maxX && minY <= maxY
                ? ("[" + minX + "," + minY + "-" + maxX + "," + maxY + "]")
                : "none";
            string rendering =
                (clears > 0 ? "clear," : "") +
                (worlds > 0 ? "world," : "") +
                (nodes > 0 ? "node," : "") +
                (meshes > 0 ? "mesh," : "") +
                (sprites > 0 ? "sprite," : "");
            if (rendering.Length > 0) rendering = rendering.Substring(0, rendering.Length - 1);
            else rendering = "idle";
            Vm.Log("[Gameplay 3D] rendering=" + rendering +
                   " worlds=" + worlds +
                   " nodes=" + nodes +
                   " meshes=" + meshes +
                   " items=" + items +
                   " sprites=" + sprites +
                   " clears=" + clears +
                   " tris=" + tris +
                   " drawn=" + drawn +
                   " culled=" + culled +
                   " tex=" + tex +
                   " untex=" + untex +
                   " skipped=" + skipped +
                   " px=" + pxWritten + "/" + pxTested +
                   " triArea=" + triArea +
                   " area=" + areaStr +
                   " renderMs=" + totalMs + "/" + avgMs +
                   " lights=" + g3d.Lights.Count +
                   " vp=" + vx + "," + vy + "," + vw + "x" + vh);
        }
        private struct Vert
        {
            public float Cx, Cy, Cz, Cw; // clip-space
            public float Vx, Vy, Vz;     // view-space
            public float U, V;           // texcoord 0
            public float R, G, B, A;     // vertex/lit color [0..1]
        }

        private struct DrawItem
        {
            public M3gMesh Mesh;
            public M3gVertexBuffer Vb;
            public M3gIndexBuffer Ib;
            public M3gAppearance App;
            public M3gTransform Model;
            public float AlphaFactor;
            public int Layer;
            public bool Transparent;
            public int Scope;
        }

        private static void GetViewport(M3gGraphics3D g3d, Graphics g, out int vx, out int vy, out int vw, out int vh)
        {
            vx = g3d.HasViewport ? g3d.ViewportX : 0;
            vy = g3d.HasViewport ? g3d.ViewportY : 0;
            vw = g3d.HasViewport ? g3d.ViewportW : g.BufferWidth;
            vh = g3d.HasViewport ? g3d.ViewportH : g.BufferHeight;
            if (vw < 0) vw = 0;
            if (vh < 0) vh = 0;
        }

        private static void EnsureZBuffer(M3gGraphics3D g3d, int w, int h)
        {
            int size = w * h;
            if (g3d.ZBuffer == null || g3d.ZBuffer.Length < size)
                g3d.ZBuffer = new float[size];
            g3d.ZWidth = w;
            g3d.ZHeight = h;
        }

        public static void Clear(M3gGraphics3D g3d, M3gBackground bg)
        {
            if (g3d.BoundTarget == null || g3d.BoundTarget.G == null) return;
            Graphics g = g3d.BoundTarget.G;
            int vx, vy, vw, vh;
            GetViewport(g3d, g, out vx, out vy, out vw, out vh);
            if (vw == 0 || vh == 0) return;
            Interlocked.Increment(ref _dbgClears);
            Volatile.Write(ref _dbgLastVx, vx);
            Volatile.Write(ref _dbgLastVy, vy);
            Volatile.Write(ref _dbgLastVw, vw);
            Volatile.Write(ref _dbgLastVh, vh);

            EnsureZBuffer(g3d, g.BufferWidth, g.BufferHeight);
            if (bg == null || bg.DepthClearEnable)
            {
                int x0 = Math.Max(0, vx), y0 = Math.Max(0, vy);
                int x1 = Math.Min(g.BufferWidth, vx + vw), y1 = Math.Min(g.BufferHeight, vy + vh);
                for (int y = y0; y < y1; y++)
                {
                    int row = y * g.BufferWidth;
                    for (int x = x0; x < x1; x++) g3d.ZBuffer[row + x] = float.PositiveInfinity;
                }
            }

            if (bg == null || bg.ColorClearEnable)
            {
                int rgb = bg != null ? (bg.Color & 0x00FFFFFF) : 0;
                int argb = unchecked((int)0xFF000000) | rgb;
                int x0 = Math.Max(0, vx), y0 = Math.Max(0, vy);
                int x1 = Math.Min(g.BufferWidth, vx + vw), y1 = Math.Min(g.BufferHeight, vy + vh);
                for (int y = y0; y < y1; y++)
                {
                    int row = y * g.BufferWidth;
                    for (int x = x0; x < x1; x++) g.BufferPixels[row + x] = argb;
                }
            }

            if (bg != null && bg.Image != null && bg.Image.Pixels != null)
            {
                DrawBackgroundImage(g, bg, vx, vy, vw, vh);
            }
        }

        private static void DrawBackgroundImage(Graphics g, M3gBackground bg, int vx, int vy, int vw, int vh)
        {
            var img = bg.Image;
            int cw = bg.CropW > 0 ? bg.CropW : img.Width;
            int ch = bg.CropH > 0 ? bg.CropH : img.Height;
            if (cw <= 0 || ch <= 0 || img.Width <= 0 || img.Height <= 0) return;

            int x0 = Math.Max(0, vx), y0 = Math.Max(0, vy);
            int x1 = Math.Min(g.BufferWidth, vx + vw), y1 = Math.Min(g.BufferHeight, vy + vh);
            for (int y = y0; y < y1; y++)
            {
                int sy = (y - vy) * ch / vh + bg.CropY;
                if (bg.ModeY == M3g.BG_REPEAT) sy = ((sy % img.Height) + img.Height) % img.Height;
                else if (sy < 0 || sy >= img.Height) continue;
                int row = y * g.BufferWidth;
                int srow = sy * img.Width;
                for (int x = x0; x < x1; x++)
                {
                    int sx = (x - vx) * cw / vw + bg.CropX;
                    if (bg.ModeX == M3g.BG_REPEAT) sx = ((sx % img.Width) + img.Width) % img.Width;
                    else if (sx < 0 || sx >= img.Width) continue;
                    g.BufferPixels[row + x] = unchecked((int)0xFF000000) | (img.Pixels[srow + sx] & 0x00FFFFFF);
                }
            }
        }

        public static void RenderWorld(M3gGraphics3D g3d, M3gWorld world)
        {
            if (world == null) { Interlocked.Increment(ref _dbgSkipped); Log3DStats(g3d); return; }
            if (g3d.BoundTarget == null || g3d.BoundTarget.G == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnNoTarget, "RenderWorld called with no bound target");
                Log3DStats(g3d);
                return;
            }
            long t0 = DateTime.UtcNow.Ticks;
            Clear(g3d, world.Background);
            if (world.ActiveCamera == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnNoCamera, "RenderWorld called with world.ActiveCamera == null");
                Log3DStats(g3d);
                return;
            }

            var camToWorld = new M3gTransform();
            if (!world.ActiveCamera.GetTransformTo(world, camToWorld))
                camToWorld.SetIdentity();

            g3d.ActiveCamera = world.ActiveCamera;
            g3d.ActiveCameraTransform.Set(camToWorld);
            int camScope = world.ActiveCamera.Scope;
            g3d.Lights.Clear();
            g3d.LightTransforms.Clear();
            var identity = new M3gTransform();
            for (int i = 0; i < world.Children.Count; i++)
                CollectLights(world.Children[i], identity, g3d, camScope);

            var items = new List<DrawItem>();
            var sprites = new List<KeyValuePair<M3gSprite3D, M3gTransform>>();
            for (int i = 0; i < world.Children.Count; i++)
                CollectDrawItems(world.Children[i], identity, items, sprites, world.AlphaFactor, camScope);
            Interlocked.Increment(ref _dbgWorldCalls);
            Interlocked.Add(ref _dbgDrawItems, items.Count);
            Interlocked.Add(ref _dbgSprites, sprites.Count);
            RenderCollected(g3d, items, sprites);
            Interlocked.Add(ref _dbgRenderTicks, DateTime.UtcNow.Ticks - t0);
            Log3DStats(g3d);
        }

        public static void RenderNode(M3gGraphics3D g3d, M3gNode node, M3gTransform transform)
        {
            if (node == null || !node.RenderingEnabled) { Interlocked.Increment(ref _dbgSkipped); return; }
            if (g3d.BoundTarget == null || g3d.BoundTarget.G == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnNoTarget, "RenderNode called with no bound target");
                Log3DStats(g3d);
                return;
            }
            if (g3d.ActiveCamera == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnNoCamera, "RenderNode called with ActiveCamera == null");
                Log3DStats(g3d);
                return;
            }
            long t0 = DateTime.UtcNow.Ticks;
            Interlocked.Increment(ref _dbgNodeCalls);
            int camScope = g3d.ActiveCamera.Scope;
            var rootT = transform != null ? new M3gTransform(transform) : new M3gTransform();
            var items = new List<DrawItem>();
            var sprites = new List<KeyValuePair<M3gSprite3D, M3gTransform>>();
            // JSR-184: Graphics3D.render(Node, Transform) ignores node's own Transformable transform.
            float alpha = node.AlphaFactor;
            var mesh = node as M3gMesh;
            if (mesh != null && mesh.Vertices != null && (mesh.Scope & camScope) != 0)
            {
                for (int i = 0; i < mesh.Submeshes.Length; i++)
                {
                    var ib = mesh.Submeshes[i];
                    var app = i < mesh.Appearances.Length ? mesh.Appearances[i] : null;
                    if (ib == null || app == null) continue;
                    bool transp = app.CompositingMode != null && app.CompositingMode.Blending != M3g.COMP_REPLACE;
                    items.Add(new DrawItem
                    {
                        Mesh = mesh,
                        Vb = mesh.Vertices,
                        Ib = ib,
                        App = app,
                        Model = rootT,
                        AlphaFactor = alpha,
                        Layer = app.Layer,
                        Transparent = transp,
                        Scope = mesh.Scope
                    });
                }
            }
            var spr = node as M3gSprite3D;
            if (spr != null && spr.Image != null && (spr.Scope & camScope) != 0)
                sprites.Add(new KeyValuePair<M3gSprite3D, M3gTransform>(spr, rootT));
            var grp = node as M3gGroup;
            if (grp != null)
            {
                for (int i = 0; i < grp.Children.Count; i++)
                    CollectDrawItems(grp.Children[i], rootT, items, sprites, alpha, camScope);
            }
            Interlocked.Add(ref _dbgDrawItems, items.Count);
            Interlocked.Add(ref _dbgSprites, sprites.Count);
            RenderCollected(g3d, items, sprites);
            Interlocked.Add(ref _dbgRenderTicks, DateTime.UtcNow.Ticks - t0);
            Log3DStats(g3d);
        }

        private static void CollectLights(M3gNode node, M3gTransform parentT, M3gGraphics3D g3d, int camScope)
        {
            if (node == null) return;
            var local = new M3gTransform();
            node.GetCompositeTransform(local);
            var worldT = new M3gTransform(parentT);
            worldT.PostMultiply(local);

            var light = node as M3gLight;
            if (light != null && light.RenderingEnabled && (light.Scope & camScope) != 0)
            {
                g3d.Lights.Add(light);
                g3d.LightTransforms.Add(worldT);
            }
            var grp = node as M3gGroup;
            if (grp != null)
            {
                for (int i = 0; i < grp.Children.Count; i++)
                    CollectLights(grp.Children[i], worldT, g3d, camScope);
            }
        }

        private static void CollectDrawItems(M3gNode node, M3gTransform parentT, List<DrawItem> items,
            List<KeyValuePair<M3gSprite3D, M3gTransform>> sprites, float parentAlpha, int camScope)
        {
            if (node == null || !node.RenderingEnabled) return;
            var local = new M3gTransform();
            node.GetCompositeTransform(local);
            var worldT = new M3gTransform(parentT);
            worldT.PostMultiply(local);
            float alpha = parentAlpha * node.AlphaFactor;

            var mesh = node as M3gMesh;
            if (mesh != null && mesh.Vertices != null && (mesh.Scope & camScope) != 0)
            {
                for (int i = 0; i < mesh.Submeshes.Length; i++)
                {
                    var ib = mesh.Submeshes[i];
                    var app = i < mesh.Appearances.Length ? mesh.Appearances[i] : null;
                    if (ib == null || app == null) continue;
                    bool transp = app.CompositingMode != null && app.CompositingMode.Blending != M3g.COMP_REPLACE;
                    items.Add(new DrawItem
                    {
                        Mesh = mesh,
                        Vb = mesh.Vertices,
                        Ib = ib,
                        App = app,
                        Model = worldT,
                        AlphaFactor = alpha,
                        Layer = app.Layer,
                        Transparent = transp,
                        Scope = mesh.Scope
                    });
                }
            }
            var spr = node as M3gSprite3D;
            if (spr != null && spr.Image != null && (spr.Scope & camScope) != 0)
            {
                sprites.Add(new KeyValuePair<M3gSprite3D, M3gTransform>(spr, worldT));
            }

            var grp = node as M3gGroup;
            if (grp != null)
            {
                for (int i = 0; i < grp.Children.Count; i++)
                    CollectDrawItems(grp.Children[i], worldT, items, sprites, alpha, camScope);
            }
        }

        private static void RenderCollected(M3gGraphics3D g3d, List<DrawItem> items, List<KeyValuePair<M3gSprite3D, M3gTransform>> sprites)
        {
            items.Sort((a, b) =>
            {
                int c = a.Layer.CompareTo(b.Layer);
                if (c != 0) return c;
                return a.Transparent.CompareTo(b.Transparent);
            });
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                RenderMeshInternal(g3d, it.Mesh, it.Vb, it.Ib, it.App, it.Model, it.AlphaFactor, it.Scope);
            }
            for (int i = 0; i < sprites.Count; i++)
            {
                RenderSprite(g3d, sprites[i].Key, sprites[i].Value);
            }
        }

        public static void RenderMesh(M3gGraphics3D g3d, M3gVertexBuffer vb, M3gIndexBuffer ib, M3gAppearance app, M3gTransform model, int scope)
        {
            if (g3d.BoundTarget == null || g3d.BoundTarget.G == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnNoTarget, "RenderMesh called with no bound target");
                Log3DStats(g3d);
                return;
            }
            if (g3d.ActiveCamera == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnNoCamera, "RenderMesh called with ActiveCamera == null");
                Log3DStats(g3d);
                return;
            }
            if (vb == null || ib == null || app == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                Log3DStats(g3d);
                return;
            }
            if ((scope & g3d.ActiveCamera.Scope) == 0)
            {
                Interlocked.Increment(ref _dbgSkipped);
                Log3DStats(g3d);
                return;
            }
            long t0 = DateTime.UtcNow.Ticks;
            Interlocked.Increment(ref _dbgMeshCalls);
            RenderMeshInternal(g3d, null, vb, ib, app, model ?? new M3gTransform(), 1f, scope);
            Interlocked.Add(ref _dbgRenderTicks, DateTime.UtcNow.Ticks - t0);
            Log3DStats(g3d);
        }

        private static void RenderMeshInternal(M3gGraphics3D g3d, M3gMesh srcMesh, M3gVertexBuffer vb, M3gIndexBuffer ib, M3gAppearance app, M3gTransform model, float alphaFactor, int scope)
        {
            Graphics g = g3d.BoundTarget.G;
            int vx, vy, vw, vh;
            GetViewport(g3d, g, out vx, out vy, out vw, out vh);
            if (vw <= 0 || vh <= 0)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnEmptyVp, "RenderMeshInternal skipped due to empty viewport " + vw + "x" + vh);
                return;
            }
            if (vb.Positions == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnNoPos, "RenderMeshInternal skipped due to missing Positions");
                return;
            }
            EnsureZBuffer(g3d, g.BufferWidth, g.BufferHeight);

            var view = new M3gTransform(g3d.ActiveCameraTransform);
            try { view.Invert(); } catch { view.SetIdentity(); }
            var mv = new M3gTransform(view);
            mv.PostMultiply(model);
            var mvp = new M3gTransform(g3d.ActiveCamera.GenericMatrix);
            mvp.PostMultiply(mv);

            int vCount = vb.Positions.VertexCount;
            var verts = new Vert[vCount];
            var mat = app.Material;
            var tex = app.Textures[0];
            var uvMat = tex != null ? new M3gTransform() : null;
            if (tex != null) tex.GetCompositeTransform(uvMat);

            var morph = srcMesh as M3gMorphingMesh;
            var skin = srcMesh as M3gSkinnedMesh;
            float[] morphedPos = null;
            if (morph != null && morph.Targets != null && morph.Targets.Length > 0)
            {
                morphedPos = new float[vCount * 3];
                for (int i = 0; i < vCount; i++)
                {
                    float bx = vb.Positions.GetFloat(i, 0) * vb.PosScale + vb.PosBias[0];
                    float by = vb.Positions.GetFloat(i, 1) * vb.PosScale + vb.PosBias[1];
                    float bz = vb.Positions.GetFloat(i, 2) * vb.PosScale + vb.PosBias[2];
                    float rx = bx, ry = by, rz = bz;
                    int tc = Math.Min(morph.Targets.Length, morph.Weights.Length);
                    for (int t = 0; t < tc; t++)
                    {
                        float w = morph.Weights[t];
                        var tvb = morph.Targets[t];
                        if (w == 0f || tvb == null || tvb.Positions == null) continue;
                        float tx = tvb.Positions.GetFloat(i, 0) * tvb.PosScale + tvb.PosBias[0];
                        float ty = tvb.Positions.GetFloat(i, 1) * tvb.PosScale + tvb.PosBias[1];
                        float tz = tvb.Positions.GetFloat(i, 2) * tvb.PosScale + tvb.PosBias[2];
                        rx += w * (tx - bx);
                        ry += w * (ty - by);
                        rz += w * (tz - bz);
                    }
                    morphedPos[i * 3] = rx; morphedPos[i * 3 + 1] = ry; morphedPos[i * 3 + 2] = rz;
                }
            }
            float[] skinnedPos = null;
            if (skin != null && skin.Bones.Count > 0)
            {
                skin.EnsureBindPoses();
                skinnedPos = new float[vCount * 3];
                float[] wSum = new float[vCount];
                for (int b = 0; b < skin.Bones.Count; b++)
                {
                    var bw = skin.Bones[b];
                    if (bw.Bone == null || bw.Weight <= 0) continue;
                    var curToMesh = new M3gTransform();
                    if (!bw.Bone.GetTransformTo(skin, curToMesh)) continue;
                    if (bw.BindPoseInv != null) curToMesh.PostMultiply(bw.BindPoseInv);
                    float[] bm = curToMesh.M;
                    int end = Math.Min(vCount, bw.FirstVertex + bw.NumVertices);
                    for (int i = Math.Max(0, bw.FirstVertex); i < end; i++)
                    {
                        float px = morphedPos != null ? morphedPos[i * 3] : (vb.Positions.GetFloat(i, 0) * vb.PosScale + vb.PosBias[0]);
                        float py = morphedPos != null ? morphedPos[i * 3 + 1] : (vb.Positions.GetFloat(i, 1) * vb.PosScale + vb.PosBias[1]);
                        float pz = morphedPos != null ? morphedPos[i * 3 + 2] : (vb.Positions.GetFloat(i, 2) * vb.PosScale + vb.PosBias[2]);
                        float w = bw.Weight;
                        skinnedPos[i * 3] += w * (bm[0] * px + bm[1] * py + bm[2] * pz + bm[3]);
                        skinnedPos[i * 3 + 1] += w * (bm[4] * px + bm[5] * py + bm[6] * pz + bm[7]);
                        skinnedPos[i * 3 + 2] += w * (bm[8] * px + bm[9] * py + bm[10] * pz + bm[11]);
                        wSum[i] += w;
                    }
                }
                for (int i = 0; i < vCount; i++)
                {
                    if (wSum[i] > 0f)
                    {
                        skinnedPos[i * 3] /= wSum[i];
                        skinnedPos[i * 3 + 1] /= wSum[i];
                        skinnedPos[i * 3 + 2] /= wSum[i];
                    }
                    else
                    {
                        skinnedPos[i * 3] = morphedPos != null ? morphedPos[i * 3] : (vb.Positions.GetFloat(i, 0) * vb.PosScale + vb.PosBias[0]);
                        skinnedPos[i * 3 + 1] = morphedPos != null ? morphedPos[i * 3 + 1] : (vb.Positions.GetFloat(i, 1) * vb.PosScale + vb.PosBias[1]);
                        skinnedPos[i * 3 + 2] = morphedPos != null ? morphedPos[i * 3 + 2] : (vb.Positions.GetFloat(i, 2) * vb.PosScale + vb.PosBias[2]);
                    }
                }
            }

            for (int i = 0; i < vCount; i++)
            {
                float px, py, pz;
                if (skinnedPos != null) { px = skinnedPos[i * 3]; py = skinnedPos[i * 3 + 1]; pz = skinnedPos[i * 3 + 2]; }
                else if (morphedPos != null) { px = morphedPos[i * 3]; py = morphedPos[i * 3 + 1]; pz = morphedPos[i * 3 + 2]; }
                else
                {
                    px = vb.Positions.GetFloat(i, 0) * vb.PosScale + vb.PosBias[0];
                    py = vb.Positions.GetFloat(i, 1) * vb.PosScale + vb.PosBias[1];
                    pz = vb.Positions.GetFloat(i, 2) * vb.PosScale + vb.PosBias[2];
                }

                float[] mvm = mv.M;
                float vvx = mvm[0] * px + mvm[1] * py + mvm[2] * pz + mvm[3];
                float vvy = mvm[4] * px + mvm[5] * py + mvm[6] * pz + mvm[7];
                float vvz = mvm[8] * px + mvm[9] * py + mvm[10] * pz + mvm[11];

                float[] mm = mvp.M;
                verts[i].Cx = mm[0] * px + mm[1] * py + mm[2] * pz + mm[3];
                verts[i].Cy = mm[4] * px + mm[5] * py + mm[6] * pz + mm[7];
                verts[i].Cz = mm[8] * px + mm[9] * py + mm[10] * pz + mm[11];
                verts[i].Cw = mm[12] * px + mm[13] * py + mm[14] * pz + mm[15];
                verts[i].Vx = vvx; verts[i].Vy = vvy; verts[i].Vz = vvz;

                if (vb.TexCoords[0] != null)
                {
                    float u = vb.TexCoords[0].GetFloat(i, 0) * vb.TexScale[0] + vb.TexBias[0][0];
                    float v = vb.TexCoords[0].GetFloat(i, 1) * vb.TexScale[0] + vb.TexBias[0][1];
                    if (uvMat != null)
                    {
                        float[] um = uvMat.M;
                        verts[i].U = um[0] * u + um[1] * v + um[3];
                        verts[i].V = um[4] * u + um[5] * v + um[7];
                    }
                    else { verts[i].U = u; verts[i].V = v; }
                }

                // Base vertex color
                float cr, cg, cb, ca;
                if (vb.Colors != null)
                {
                    cr = vb.Colors.GetUnsignedByte(i, 0) / 255f;
                    cg = vb.Colors.GetUnsignedByte(i, 1) / 255f;
                    cb = vb.Colors.GetUnsignedByte(i, 2) / 255f;
                    ca = vb.Colors.ComponentCount >= 4 ? vb.Colors.GetUnsignedByte(i, 3) / 255f : 1f;
                }
                else
                {
                    int dc = vb.DefaultColor;
                    ca = ((dc >> 24) & 0xFF) / 255f;
                    cr = ((dc >> 16) & 0xFF) / 255f;
                    cg = ((dc >> 8) & 0xFF) / 255f;
                    cb = (dc & 0xFF) / 255f;
                }

                if (mat != null)
                {
                    bool twoSided = app.PolygonMode != null && app.PolygonMode.TwoSidedLighting;
                    ApplyLighting(g3d, mat, view.M, mvm, vb.Normals, i, vvx, vvy, vvz, cr, cg, cb, ca, scope, twoSided, out verts[i].R, out verts[i].G, out verts[i].B, out verts[i].A);
                }
                else
                {
                    verts[i].R = cr; verts[i].G = cg; verts[i].B = cb; verts[i].A = ca;
                }
                verts[i].A *= alphaFactor;
            }

            int[] indices = ib.Indices;
            int[] strips = ib.StripLengths;
            if (indices == null || strips == null)
            {
                Interlocked.Increment(ref _dbgSkipped);
                WarnOnce(ref _warnNoIdx, "RenderMeshInternal skipped due to missing Indices/StripLengths");
                return;
            }

            if (tex != null && tex.Image != null && tex.Image.Pixels != null)
                Interlocked.Increment(ref _dbgTexItems);
            else
                Interlocked.Increment(ref _dbgUntexItems);

            int localTris = 0, localDrawn = 0, localCulled = 0;
            long localPxTested = 0, localPxWritten = 0, localTriArea = 0;
            int localMinX = int.MaxValue, localMinY = int.MaxValue;
            int localMaxX = int.MinValue, localMaxY = int.MinValue;
            Volatile.Write(ref _dbgLastVx, vx);
            Volatile.Write(ref _dbgLastVy, vy);
            Volatile.Write(ref _dbgLastVw, vw);
            Volatile.Write(ref _dbgLastVh, vh);
            int offset = 0;
            for (int s = 0; s < strips.Length; s++)
            {
                int slen = strips[s];
                for (int k = 0; k + 2 < slen && offset + k + 2 < indices.Length; k++)
                {
                    int i0 = indices[offset + k];
                    int i1 = indices[offset + k + 1];
                    int i2 = indices[offset + k + 2];
                    if ((k & 1) != 0) { int tmp = i1; i1 = i2; i2 = tmp; }
                    if (i0 < 0 || i0 >= vCount || i1 < 0 || i1 >= vCount || i2 < 0 || i2 >= vCount) continue;
                    if (i0 == i1 || i1 == i2 || i0 == i2) continue;
                    localTris++;
                    ClipAndDrawTriangle(g3d, g, vx, vy, vw, vh, app, verts[i0], verts[i1], verts[i2],
                        ref localDrawn, ref localCulled, ref localPxTested, ref localPxWritten, ref localTriArea,
                        ref localMinX, ref localMinY, ref localMaxX, ref localMaxY);
                }
                offset += slen;
            }
            if (localTris > 0) Interlocked.Add(ref _dbgTris, localTris);
            if (localDrawn > 0) Interlocked.Add(ref _dbgDrawn, localDrawn);
            if (localCulled > 0) Interlocked.Add(ref _dbgCulled, localCulled);
            if (localPxTested > 0) Interlocked.Add(ref _dbgPxTested, localPxTested);
            if (localPxWritten > 0) Interlocked.Add(ref _dbgPxWritten, localPxWritten);
            if (localTriArea > 0) Interlocked.Add(ref _dbgTriArea, localTriArea);
            if (localMinX <= localMaxX && localMinY <= localMaxY)
                UpdateBounds(localMinX, localMinY, localMaxX, localMaxY);
        }

        private static void ApplyLighting(M3gGraphics3D g3d, M3gMaterial mat, float[] viewM, float[] mv, M3gVertexArray normals, int vIdx,
            float vx, float vy, float vz, float vr, float vg, float vb, float va, int scope, bool twoSided, out float oR, out float oG, out float oB, out float oA)
        {
            float ambR = ((mat.AmbientColor >> 16) & 0xFF) / 255f;
            float ambG = ((mat.AmbientColor >> 8) & 0xFF) / 255f;
            float ambB = (mat.AmbientColor & 0xFF) / 255f;
            float difA = ((mat.DiffuseColor >> 24) & 0xFF) / 255f;
            float difR = ((mat.DiffuseColor >> 16) & 0xFF) / 255f;
            float difG = ((mat.DiffuseColor >> 8) & 0xFF) / 255f;
            float difB = (mat.DiffuseColor & 0xFF) / 255f;
            float emiR = ((mat.EmissiveColor >> 16) & 0xFF) / 255f;
            float emiG = ((mat.EmissiveColor >> 8) & 0xFF) / 255f;
            float emiB = (mat.EmissiveColor & 0xFF) / 255f;
            float specR = ((mat.SpecularColor >> 16) & 0xFF) / 255f;
            float specG = ((mat.SpecularColor >> 8) & 0xFF) / 255f;
            float specB = (mat.SpecularColor & 0xFF) / 255f;
            bool hasSpec = (mat.SpecularColor & 0x00FFFFFF) != 0 && mat.Shininess > 0f;

            if (mat.VertexColorTracking)
            {
                ambR = difR = vr; ambG = difG = vg; ambB = difB = vb; difA = va;
            }

            oA = difA;
            if (g3d.Lights.Count == 0)
            {
                oR = Math.Min(1f, difR + emiR);
                oG = Math.Min(1f, difG + emiG);
                oB = Math.Min(1f, difB + emiB);
                return;
            }

            float nx = 0f, ny = 0f, nz = 1f;
            if (normals != null)
            {
                float lx = normals.GetFloat(vIdx, 0);
                float ly = normals.GetFloat(vIdx, 1);
                float lz = normals.GetFloat(vIdx, 2);
                nx = mv[0] * lx + mv[1] * ly + mv[2] * lz;
                ny = mv[4] * lx + mv[5] * ly + mv[6] * lz;
                nz = mv[8] * lx + mv[9] * ly + mv[10] * lz;
                float nlen = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (nlen > 1e-6f) { nx /= nlen; ny /= nlen; nz /= nlen; }
            }
            float vdx = -vx, vdy = -vy, vdz = -vz;
            float vlen = (float)Math.Sqrt(vdx * vdx + vdy * vdy + vdz * vdz);
            if (vlen > 1e-6f) { vdx /= vlen; vdy /= vlen; vdz /= vlen; }
            else { vdx = 0f; vdy = 0f; vdz = 1f; }
            if (twoSided && (nx * vdx + ny * vdy + nz * vdz) < 0f)
            {
                nx = -nx; ny = -ny; nz = -nz;
            }

            float r = emiR, g = emiG, b = emiB;
            for (int li = 0; li < g3d.Lights.Count; li++)
            {
                var l = g3d.Lights[li];
                if (l == null || (l.Scope & scope) == 0) continue;
                float inten = l.Intensity;
                float lr = ((l.Color >> 16) & 0xFF) / 255f * inten;
                float lg = ((l.Color >> 8) & 0xFF) / 255f * inten;
                float lb = (l.Color & 0xFF) / 255f * inten;
                if (l.Mode == M3g.LIGHT_AMBIENT)
                {
                    r += ambR * lr; g += ambG * lg; b += ambB * lb;
                }
                else
                {
                    float[] lm = g3d.LightTransforms[li].M;
                    // Transform light position & direction into view space using viewM
                    float atten = 1f;
                    float dx, dy, dz;
                    if (l.Mode == M3g.LIGHT_DIRECTIONAL)
                    {
                        float wx = lm[2], wy = lm[6], wz = lm[10];
                        dx = viewM[0] * wx + viewM[1] * wy + viewM[2] * wz;
                        dy = viewM[4] * wx + viewM[5] * wy + viewM[6] * wz;
                        dz = viewM[8] * wx + viewM[9] * wy + viewM[10] * wz;
                        float dlen = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        if (dlen > 1e-6f) { dx /= dlen; dy /= dlen; dz /= dlen; }
                    }
                    else
                    {
                        float lpx = viewM[0] * lm[3] + viewM[1] * lm[7] + viewM[2] * lm[11] + viewM[3];
                        float lpy = viewM[4] * lm[3] + viewM[5] * lm[7] + viewM[6] * lm[11] + viewM[7];
                        float lpz = viewM[8] * lm[3] + viewM[9] * lm[7] + viewM[10] * lm[11] + viewM[11];
                        dx = lpx - vx; dy = lpy - vy; dz = lpz - vz;
                        float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        if (dist > 1e-6f) { dx /= dist; dy /= dist; dz /= dist; }
                        float denom = l.ConstAtten + l.LinearAtten * dist + l.QuadAtten * dist * dist;
                        if (denom > 1e-6f) atten = Math.Min(1f, 1f / denom);
                        if (l.Mode == M3g.LIGHT_SPOT)
                        {
                            float swx = lm[2], swy = lm[6], swz = lm[10];
                            float sdx = viewM[0] * swx + viewM[1] * swy + viewM[2] * swz;
                            float sdy = viewM[4] * swx + viewM[5] * swy + viewM[6] * swz;
                            float sdz = viewM[8] * swx + viewM[9] * swy + viewM[10] * swz;
                            float slen = (float)Math.Sqrt(sdx * sdx + sdy * sdy + sdz * sdz);
                            if (slen > 1e-6f) { sdx /= slen; sdy /= slen; sdz /= slen; }
                            float cosSpot = Math.Max(0f, dx * sdx + dy * sdy + dz * sdz);
                            float cosCutoff = (float)Math.Cos(l.SpotAngle * Math.PI / 180.0);
                            if (cosSpot < cosCutoff) atten = 0f;
                            else if (l.SpotExponent > 0f) atten *= (float)Math.Pow(cosSpot, l.SpotExponent);
                        }
                    }
                    float ndotl = Math.Max(0f, nx * dx + ny * dy + nz * dz);
                    r += difR * lr * ndotl * atten;
                    g += difG * lg * ndotl * atten;
                    b += difB * lb * ndotl * atten;
                    if (hasSpec && ndotl > 0f && atten > 0f)
                    {
                        float hx = dx + vdx, hy = dy + vdy, hz = dz + vdz;
                        float hlen = (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                        if (hlen > 1e-6f)
                        {
                            float ndoth = Math.Max(0f, (nx * hx + ny * hy + nz * hz) / hlen);
                            float spec = (float)Math.Pow(ndoth, mat.Shininess) * atten;
                            r += specR * lr * spec;
                            g += specG * lg * spec;
                            b += specB * lb * spec;
                        }
                    }
                }
            }
            oR = Math.Min(1f, r);
            oG = Math.Min(1f, g);
            oB = Math.Min(1f, b);
        }

        private const float ClipWEps = 1e-3f;

        private static int ClipPolyPlane(Vert[] src, int count, Vert[] dst, int plane)
        {
            if (count == 0) return 0;
            int outCount = 0;
            for (int i = 0; i < count; i++)
            {
                int j = i + 1;
                if (j == count) j = 0;
                Vert a = src[i];
                Vert b = src[j];
                float d0, d1;
                switch (plane)
                {
                    case 0: d0 = a.Cw - ClipWEps; d1 = b.Cw - ClipWEps; break; // w >= ClipWEps
                    case 1: d0 = a.Cz + a.Cw;     d1 = b.Cz + b.Cw;     break; // near:   z >= -w
                    case 2: d0 = a.Cw - a.Cz;     d1 = b.Cw - b.Cz;     break; // far:    z <=  w
                    case 3: d0 = a.Cx + a.Cw;     d1 = b.Cx + b.Cw;     break; // left:   x >= -w
                    case 4: d0 = a.Cw - a.Cx;     d1 = b.Cw - b.Cx;     break; // right:  x <=  w
                    case 5: d0 = a.Cy + a.Cw;     d1 = b.Cy + b.Cw;     break; // bottom: y >= -w
                    default: d0 = a.Cw - a.Cy;    d1 = b.Cw - b.Cy;     break; // top:    y <=  w
                }
                bool in0 = d0 >= 0f;
                bool in1 = d1 >= 0f;
                if (in0) dst[outCount++] = a;
                if (in0 != in1)
                {
                    float denom = d0 - d1;
                    float t = Math.Abs(denom) > 1e-6f ? (d0 / denom) : 0.5f;
                    if (t < 0f) t = 0f;
                    else if (t > 1f) t = 1f;
                    dst[outCount++] = LerpVert(a, b, t);
                }
            }
            return outCount;
        }

        private static int OutCode(Vert v)
        {
            int c = 0;
            if (v.Cw < ClipWEps) c |= 1;
            if (v.Cz + v.Cw < 0f) c |= 2;
            if (v.Cw - v.Cz < 0f) c |= 4;
            if (v.Cx + v.Cw < 0f) c |= 8;
            if (v.Cw - v.Cx < 0f) c |= 16;
            if (v.Cy + v.Cw < 0f) c |= 32;
            if (v.Cw - v.Cy < 0f) c |= 64;
            return c;
        }

        private static void ClipAndDrawTriangle(M3gGraphics3D g3d, Graphics g, int vx, int vy, int vw, int vh,
            M3gAppearance app, Vert v0, Vert v1, Vert v2,
            ref int drawn, ref int culled, ref long pxTested, ref long pxWritten, ref long triArea,
            ref int bMinX, ref int bMinY, ref int bMaxX, ref int bMaxY)
        {
            int c0 = OutCode(v0);
            int c1 = OutCode(v1);
            int c2 = OutCode(v2);

            // Fast trivial reject: all vertices outside the same frustum plane
            if ((c0 & c1 & c2) != 0) { culled++; return; }

            int anyOut = c0 | c1 | c2;
            // Fast trivial accept: all vertices inside all 6 frustum planes + w plane
            if (anyOut == 0)
            {
                DrawScreenTriangle(g3d, g, vx, vy, vw, vh, app, v0, v1, v2,
                    ref drawn, ref culled, ref pxTested, ref pxWritten, ref triArea,
                    ref bMinX, ref bMinY, ref bMaxX, ref bMaxY);
                return;
            }

            // Full homogeneous Sutherland-Hodgman frustum clip (at most 3+7 = 10 vertices)
            Vert[] bufA = _clipIn ?? (_clipIn = new Vert[16]);
            Vert[] bufB = _clipOut ?? (_clipOut = new Vert[16]);
            bufA[0] = v0; bufA[1] = v1; bufA[2] = v2;
            int count = 3;
            for (int p = 0; p < 7; p++)
            {
                if ((anyOut & (1 << p)) == 0) continue;
                count = ClipPolyPlane(bufA, count, bufB, p);
                if (count < 3) { culled++; return; }
                var tmp = bufA; bufA = bufB; bufB = tmp;
            }

            for (int i = 1; i + 1 < count; i++)
            {
                DrawScreenTriangle(g3d, g, vx, vy, vw, vh, app, bufA[0], bufA[i], bufA[i + 1],
                    ref drawn, ref culled, ref pxTested, ref pxWritten, ref triArea,
                    ref bMinX, ref bMinY, ref bMaxX, ref bMaxY);
            }
        }

        private static Vert LerpVert(Vert a, Vert b, float t)
        {
            return new Vert
            {
                Cx = a.Cx + (b.Cx - a.Cx) * t,
                Cy = a.Cy + (b.Cy - a.Cy) * t,
                Cz = a.Cz + (b.Cz - a.Cz) * t,
                Cw = a.Cw + (b.Cw - a.Cw) * t,
                Vx = a.Vx + (b.Vx - a.Vx) * t,
                Vy = a.Vy + (b.Vy - a.Vy) * t,
                Vz = a.Vz + (b.Vz - a.Vz) * t,
                U = a.U + (b.U - a.U) * t,
                V = a.V + (b.V - a.V) * t,
                R = a.R + (b.R - a.R) * t,
                G = a.G + (b.G - a.G) * t,
                B = a.B + (b.B - a.B) * t,
                A = a.A + (b.A - a.A) * t,
            };
        }

        private static void DrawScreenTriangle(M3gGraphics3D g3d, Graphics g, int vx, int vy, int vw, int vh,
            M3gAppearance app, Vert v0, Vert v1, Vert v2,
            ref int drawn, ref int culled, ref long pxTested, ref long pxWritten, ref long triArea,
            ref int bMinX, ref int bMinY, ref int bMaxX, ref int bMaxY)
        {
            float iw0 = 1f / Math.Max(ClipWEps, v0.Cw);
            float iw1 = 1f / Math.Max(ClipWEps, v1.Cw);
            float iw2 = 1f / Math.Max(ClipWEps, v2.Cw);

            float sx0 = vx + (v0.Cx * iw0 * 0.5f + 0.5f) * vw;
            float sy0 = vy + (0.5f - v0.Cy * iw0 * 0.5f) * vh;
            float sz0 = v0.Cz * iw0 * 0.5f + 0.5f;

            float sx1 = vx + (v1.Cx * iw1 * 0.5f + 0.5f) * vw;
            float sy1 = vy + (0.5f - v1.Cy * iw1 * 0.5f) * vh;
            float sz1 = v1.Cz * iw1 * 0.5f + 0.5f;

            float sx2 = vx + (v2.Cx * iw2 * 0.5f + 0.5f) * vw;
            float sy2 = vy + (0.5f - v2.Cy * iw2 * 0.5f) * vh;
            float sz2 = v2.Cz * iw2 * 0.5f + 0.5f;

            float area = (sx1 - sx0) * (sy2 - sy0) - (sy1 - sy0) * (sx2 - sx0);
            if (float.IsNaN(area) || float.IsInfinity(area) || Math.Abs(area) < 1e-4f) { culled++; return; }

            var pm = app.PolygonMode;
            int culling = pm != null ? pm.Culling : M3g.POLY_CULL_BACK;
            int winding = pm != null ? pm.Winding : M3g.POLY_WINDING_CCW;
            // In Y-down screen space, CCW in NDC has negative signed area.
            bool isFront = winding == M3g.POLY_WINDING_CCW ? (area < 0f) : (area > 0f);
            if (culling == M3g.POLY_CULL_BACK && !isFront) { culled++; return; }
            if (culling == M3g.POLY_CULL_FRONT && isFront) { culled++; return; }

            int minX = Math.Max(Math.Max(0, vx), (int)Math.Floor(Math.Min(sx0, Math.Min(sx1, sx2))));
            int maxX = Math.Min(Math.Min(g.BufferWidth - 1, vx + vw - 1), (int)Math.Ceiling(Math.Max(sx0, Math.Max(sx1, sx2))));
            int minY = Math.Max(Math.Max(0, vy), (int)Math.Floor(Math.Min(sy0, Math.Min(sy1, sy2))));
            int maxY = Math.Min(Math.Min(g.BufferHeight - 1, vy + vh - 1), (int)Math.Ceiling(Math.Max(sy0, Math.Max(sy1, sy2))));
            if (minX > maxX || minY > maxY) { culled++; return; }
            drawn++;
            triArea += (long)(Math.Abs(area) * 0.5f);
            if (minX < bMinX) bMinX = minX;
            if (minY < bMinY) bMinY = minY;
            if (maxX > bMaxX) bMaxX = maxX;
            if (maxY > bMaxY) bMaxY = maxY;

            var cm = app.CompositingMode;
            bool depthTest = cm == null || cm.DepthTest;
            bool depthWrite = cm == null || cm.DepthWrite;
            bool colorWrite = cm == null || cm.ColorWrite;
            int blending = cm != null ? cm.Blending : M3g.COMP_REPLACE;
            float alphaThresh = cm != null ? cm.AlphaThreshold : 0f;

            var tex = app.Textures[0];
            var img = tex != null ? tex.Image : null;
            int[] texPix = img != null ? img.Pixels : null;
            int tw = img != null ? img.Width : 0, th = img != null ? img.Height : 0;
            int texBlend = tex != null ? tex.Blending : M3g.TEX_FUNC_MODULATE;
            bool wrapS = tex == null || tex.WrapS == M3g.TEX_WRAP_REPEAT;
            bool wrapT = tex == null || tex.WrapT == M3g.TEX_WRAP_REPEAT;

            var fog = app.Fog;
            float invArea = 1f / area;
            float depthOffset = 0f;
            if (cm != null && (cm.DepthOffsetFactor != 0f || cm.DepthOffsetUnits != 0f))
            {
                float dzdx = ((sz1 - sz0) * (sy2 - sy0) - (sy1 - sy0) * (sz2 - sz0)) * invArea;
                float dzdy = ((sx1 - sx0) * (sz2 - sz0) - (sz1 - sz0) * (sx2 - sx0)) * invArea;
                float maxSlope = Math.Max(Math.Abs(dzdx), Math.Abs(dzdy));
                depthOffset = cm.DepthOffsetFactor * maxSlope + cm.DepthOffsetUnits * (1f / 65536f);
            }

            float u0w = v0.U * iw0, v0w = v0.V * iw0;
            float u1w = v1.U * iw1, v1w = v1.V * iw1;
            float u2w = v2.U * iw2, v2w = v2.V * iw2;

            float dw0dx = (sy1 - sy2) * invArea;
            float dw0dy = (sx2 - sx1) * invArea;
            float dw1dx = (sy2 - sy0) * invArea;
            float dw1dy = (sx0 - sx2) * invArea;
            float startPx = minX + 0.5f, startPy = minY + 0.5f;
            float w0Row = ((sx1 - startPx) * (sy2 - startPy) - (sy1 - startPy) * (sx2 - startPx)) * invArea;
            float w1Row = ((sx2 - startPx) * (sy0 - startPy) - (sy2 - startPy) * (sx0 - startPx)) * invArea;

            for (int y = minY; y <= maxY; y++, w0Row += dw0dy, w1Row += dw1dy)
            {
                int row = y * g.BufferWidth;
                float w0 = w0Row, w1 = w1Row;
                for (int x = minX; x <= maxX; x++, w0 += dw0dx, w1 += dw1dx)
                {
                    pxTested++;
                    float w2 = 1f - w0 - w1;
                    if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;

                    float z = w0 * sz0 + w1 * sz1 + w2 * sz2 + depthOffset;
                    if (z < -1e-4f || z > 1f + 1e-4f) continue;
                    int idx = row + x;
                    if (depthTest && z >= g3d.ZBuffer[idx]) continue;

                    float cr = w0 * v0.R + w1 * v1.R + w2 * v2.R;
                    float cg = w0 * v0.G + w1 * v1.G + w2 * v2.G;
                    float cb = w0 * v0.B + w1 * v1.B + w2 * v2.B;
                    float ca = w0 * v0.A + w1 * v1.A + w2 * v2.A;

                    if (texPix != null && tw > 0 && th > 0)
                    {
                        float iw = w0 * iw0 + w1 * iw1 + w2 * iw2;
                        float u = (w0 * u0w + w1 * u1w + w2 * u2w) / Math.Max(1e-6f, iw);
                        float v = (w0 * v0w + w1 * v1w + w2 * v2w) / Math.Max(1e-6f, iw);
                        if (wrapS) u = u - (float)Math.Floor(u); else u = Math.Max(0f, Math.Min(0.9999f, u));
                        if (wrapT) v = v - (float)Math.Floor(v); else v = Math.Max(0f, Math.Min(0.9999f, v));
                        int tx = Math.Max(0, Math.Min(tw - 1, (int)(u * tw)));
                        int ty = Math.Max(0, Math.Min(th - 1, (int)(v * th)));
                        int tp = texPix[ty * tw + tx];
                        float ta = ((tp >> 24) & 0xFF) / 255f;
                        float tr = ((tp >> 16) & 0xFF) / 255f;
                        float tg = ((tp >> 8) & 0xFF) / 255f;
                        float tb = (tp & 0xFF) / 255f;

                        if (texBlend == M3g.TEX_FUNC_REPLACE) { cr = tr; cg = tg; cb = tb; ca = ta; }
                        else if (texBlend == M3g.TEX_FUNC_DECAL)
                        {
                            cr = cr * (1f - ta) + tr * ta;
                            cg = cg * (1f - ta) + tg * ta;
                            cb = cb * (1f - ta) + tb * ta;
                        }
                        else if (texBlend == M3g.TEX_FUNC_ADD)
                        {
                            cr = Math.Min(1f, cr + tr); cg = Math.Min(1f, cg + tg); cb = Math.Min(1f, cb + tb); ca *= ta;
                        }
                        else // MODULATE / BLEND
                        {
                            cr *= tr; cg *= tg; cb *= tb; ca *= ta;
                        }
                    }

                    if (ca < alphaThresh) continue;
                    if (depthWrite) g3d.ZBuffer[idx] = z;
                    if (!colorWrite) continue;

                    if (fog != null)
                    {
                        float dist = Math.Abs(w0 * v0.Vz + w1 * v1.Vz + w2 * v2.Vz);
                        float f = fog.Mode == M3g.FOG_EXPONENTIAL
                            ? (float)Math.Exp(-fog.Density * dist)
                            : (fog.Far != fog.Near ? Math.Max(0f, Math.Min(1f, (fog.Far - dist) / (fog.Far - fog.Near))) : 1f);
                        float fr = ((fog.Color >> 16) & 0xFF) / 255f;
                        float fg = ((fog.Color >> 8) & 0xFF) / 255f;
                        float fb = (fog.Color & 0xFF) / 255f;
                        cr = f * cr + (1f - f) * fr;
                        cg = f * cg + (1f - f) * fg;
                        cb = f * cb + (1f - f) * fb;
                    }

                    int sr = Clamp255(cr * 255f), sg = Clamp255(cg * 255f), sb = Clamp255(cb * 255f), sa = Clamp255(ca * 255f);
                    pxWritten++;
                    if (blending == M3g.COMP_REPLACE || (blending == M3g.COMP_ALPHA && sa == 255))
                    {
                        g.BufferPixels[idx] = unchecked((int)0xFF000000) | (sr << 16) | (sg << 8) | sb;
                    }
                    else
                    {
                        int dst = g.BufferPixels[idx];
                        int dr = (dst >> 16) & 0xFF, dg = (dst >> 8) & 0xFF, db = dst & 0xFF;
                        int nr = sr, ng = sg, nb = sb;
                        if (blending == M3g.COMP_ALPHA)
                        {
                            int inv = 255 - sa;
                            nr = (sr * sa + dr * inv) / 255;
                            ng = (sg * sa + dg * inv) / 255;
                            nb = (sb * sa + db * inv) / 255;
                        }
                        else if (blending == M3g.COMP_ALPHA_ADD)
                        {
                            nr = Math.Min(255, dr + (sr * sa) / 255);
                            ng = Math.Min(255, dg + (sg * sa) / 255);
                            nb = Math.Min(255, db + (sb * sa) / 255);
                        }
                        else if (blending == M3g.COMP_MODULATE)
                        {
                            nr = (sr * dr) / 255; ng = (sg * dg) / 255; nb = (sb * db) / 255;
                        }
                        else if (blending == M3g.COMP_MODULATE_X2)
                        {
                            nr = Math.Min(255, (sr * dr * 2) / 255);
                            ng = Math.Min(255, (sg * dg * 2) / 255);
                            nb = Math.Min(255, (sb * db * 2) / 255);
                        }
                        g.BufferPixels[idx] = unchecked((int)0xFF000000) | (nr << 16) | (ng << 8) | nb;
                    }
                }
            }
        }

        private static void RenderSprite(M3gGraphics3D g3d, M3gSprite3D spr, M3gTransform model)
        {
            if (spr.Image == null || spr.Image.Pixels == null || g3d.ActiveCamera == null) return;
            Graphics g = g3d.BoundTarget.G;
            int vx, vy, vw, vh;
            GetViewport(g3d, g, out vx, out vy, out vw, out vh);
            if (vw <= 0 || vh <= 0) return;

            var view = new M3gTransform(g3d.ActiveCameraTransform);
            try { view.Invert(); } catch { view.SetIdentity(); }
            var mvp = new M3gTransform(g3d.ActiveCamera.GenericMatrix);
            mvp.PostMultiply(view);
            mvp.PostMultiply(model);
            float[] mm = mvp.M;
            float cw = mm[15];
            if (cw <= 1e-5f) return;
            float cx = mm[3] / cw, cy = mm[7] / cw, cz = mm[11] / cw * 0.5f + 0.5f;
            if (cz < 0f || cz > 1f) return;

            int scx = (int)(vx + (cx * 0.5f + 0.5f) * vw);
            int scy = (int)(vy + (0.5f - cy * 0.5f) * vh);
            int cropW = spr.CropW != 0 ? spr.CropW : spr.Image.Width;
            int cropH = spr.CropH != 0 ? spr.CropH : spr.Image.Height;
            int srcW = Math.Abs(cropW);
            int srcH = Math.Abs(cropH);
            int sw = srcW, sh = srcH;
            if (spr.Scaled)
            {
                float projX = Math.Abs(g3d.ActiveCamera.GenericMatrix.M[0]);
                float projY = Math.Abs(g3d.ActiveCamera.GenericMatrix.M[5]);
                float sx = (float)Math.Sqrt(model.M[0] * model.M[0] + model.M[4] * model.M[4] + model.M[8] * model.M[8]);
                float sy = (float)Math.Sqrt(model.M[1] * model.M[1] + model.M[5] * model.M[5] + model.M[9] * model.M[9]);
                sw = Math.Max(1, (int)(sx * projX * vw * 0.5f / cw));
                sh = Math.Max(1, (int)(sy * projY * vh * 0.5f / cw));
            }
            var cm = spr.Appearance != null ? spr.Appearance.CompositingMode : null;
            bool depthTest = cm == null || cm.DepthTest;
            bool depthWrite = cm == null || cm.DepthWrite;
            int alphaThresh = cm != null ? (int)(cm.AlphaThreshold * 255f) : 16;
            int x0 = scx - sw / 2, y0 = scy - sh / 2;
            for (int y = 0; y < sh; y++)
            {
                int dy = y0 + y;
                if (dy < vy || dy >= vy + vh || dy < 0 || dy >= g.BufferHeight) continue;
                int ry = y * srcH / Math.Max(1, sh);
                if (cropH < 0) ry = srcH - 1 - ry;
                int sy = (spr.CropY + ry) % spr.Image.Height;
                if (sy < 0) sy += spr.Image.Height;
                for (int x = 0; x < sw; x++)
                {
                    int dx = x0 + x;
                    if (dx < vx || dx >= vx + vw || dx < 0 || dx >= g.BufferWidth) continue;
                    int idx = dy * g.BufferWidth + dx;
                    if (depthTest && cz >= g3d.ZBuffer[idx]) continue;
                    int rx = x * srcW / Math.Max(1, sw);
                    if (cropW < 0) rx = srcW - 1 - rx;
                    int sx = (spr.CropX + rx) % spr.Image.Width;
                    if (sx < 0) sx += spr.Image.Width;
                    int p = spr.Image.Pixels[sy * spr.Image.Width + sx];
                    int a = (p >> 24) & 0xFF;
                    if (a < alphaThresh || a == 0) continue;
                    if (depthWrite) g3d.ZBuffer[idx] = cz;
                    if (cm != null && cm.Blending == M3g.COMP_ALPHA && a < 255)
                    {
                        int dst = g.BufferPixels[idx];
                        int inv = 255 - a;
                        int nr = (((p >> 16) & 0xFF) * a + ((dst >> 16) & 0xFF) * inv) / 255;
                        int ng = (((p >> 8) & 0xFF) * a + ((dst >> 8) & 0xFF) * inv) / 255;
                        int nb = ((p & 0xFF) * a + (dst & 0xFF) * inv) / 255;
                        g.BufferPixels[idx] = unchecked((int)0xFF000000) | (nr << 16) | (ng << 8) | nb;
                    }
                    else
                    {
                        g.BufferPixels[idx] = unchecked((int)0xFF000000) | (p & 0x00FFFFFF);
                    }
                }
            }
        }

        private static int Clamp255(float v) { return v <= 0f ? 0 : (v >= 255f ? 255 : (int)v); }
    }
}
