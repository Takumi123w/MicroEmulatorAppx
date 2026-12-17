// Full JSR-184 (javax.microedition.m3g) implementation: scene graph, transforms,
// animation, constants, type hierarchy, and method dispatch. Binary .m3g loading is in
// M3gLoader.cs and software 3D rasterization is in M3gRasterizer.cs.
using System;
using System.Collections.Generic;
using MicroEmu.Lcdui;

namespace MicroEmu.Interp
{
    public class JM3GObject
    {
        public readonly string ClassName;
        public JM3GObject(string className) { ClassName = className; }
    }

    public class M3gObject3D : JM3GObject
    {
        public int UserId;
        public object UserObject;
        public List<M3gAnimationTrack> AnimationTracks = new List<M3gAnimationTrack>();

        public M3gObject3D(string className) : base(className) { }

        public virtual int Animate(int time)
        {
            int minValidity = int.MaxValue;
            if (AnimationTracks.Count == 0) return minValidity;

            var accum = new Dictionary<int, float[]>();
            for (int i = 0; i < AnimationTracks.Count; i++)
            {
                var track = AnimationTracks[i];
                if (track == null || track.Sequence == null) continue;
                var ctrl = track.Controller;
                var seq = track.Sequence;
                float speed = ctrl != null ? ctrl.Speed : 1f;
                float weight = ctrl != null ? ctrl.Weight : 1f;
                bool active = ctrl == null || ctrl.IsActive(time);

                int v;
                if (!active)
                {
                    v = (ctrl.HasActiveInterval && time < ctrl.ActiveStart) ? (ctrl.ActiveStart - time) : int.MaxValue;
                }
                else if (weight <= 0f || speed == 0f || seq.KeyframeCount <= 1 || seq.ValidFirst >= seq.ValidLast)
                {
                    v = (ctrl != null && ctrl.HasActiveInterval) ? Math.Max(0, ctrl.ActiveEnd - time) : int.MaxValue;
                }
                else
                {
                    float seqTime = ctrl != null ? ctrl.GetPosition(time) : (float)time;
                    int first = Math.Max(0, Math.Min(seq.ValidFirst, seq.KeyframeCount - 1));
                    int last = Math.Max(first, Math.Min(seq.ValidLast, seq.KeyframeCount - 1));
                    if (seq.RepeatMode == M3g.KF_CONSTANT && ((speed > 0f && seqTime >= seq.Times[last]) || (speed < 0f && seqTime <= seq.Times[first])))
                        v = (ctrl != null && ctrl.HasActiveInterval) ? Math.Max(0, ctrl.ActiveEnd - time) : int.MaxValue;
                    else
                        v = 0;
                }
                if (v < minValidity) minValidity = v;

                if (!active || weight <= 0f) continue;
                float sTime = ctrl != null ? ctrl.GetPosition(time) : (float)time;
                float[] val = seq.Sample(sTime);
                if (val == null || val.Length == 0) continue;

                float[] sum;
                if (!accum.TryGetValue(track.TargetProperty, out sum))
                {
                    sum = new float[val.Length];
                    for (int c = 0; c < val.Length; c++) sum[c] = val[c] * weight;
                    accum[track.TargetProperty] = sum;
                }
                else
                {
                    int len = Math.Min(sum.Length, val.Length);
                    float sign = 1f;
                    if (track.TargetProperty == M3g.ANIM_ORIENTATION && len >= 4)
                    {
                        float dot = sum[0] * val[0] + sum[1] * val[1] + sum[2] * val[2] + sum[3] * val[3];
                        if (dot < 0f) sign = -1f;
                    }
                    for (int c = 0; c < len; c++) sum[c] += val[c] * weight * sign;
                }
            }

            foreach (var kv in accum)
            {
                float[] val = kv.Value;
                if (kv.Key == M3g.ANIM_ORIENTATION && val.Length >= 4)
                {
                    float len = (float)Math.Sqrt(val[0] * val[0] + val[1] * val[1] + val[2] * val[2] + val[3] * val[3]);
                    if (len > 1e-6f) { val[0] /= len; val[1] /= len; val[2] /= len; val[3] /= len; }
                }
                ApplyAnimatedProperty(kv.Key, val, 1f);
            }
            return minValidity;
        }

        protected virtual void ApplyAnimatedProperty(int prop, float[] val, float weight) { }

        public virtual M3gObject3D Find(int userId)
        {
            if (UserId == userId) return this;
            for (int i = 0; i < AnimationTracks.Count; i++)
            {
                var r = AnimationTracks[i] != null ? AnimationTracks[i].Find(userId) : null;
                if (r != null) return r;
            }
            return null;
        }

        public virtual M3gObject3D Duplicate()
        {
            var copy = (M3gObject3D)MemberwiseClone();
            copy.AnimationTracks = new List<M3gAnimationTrack>(AnimationTracks);
            return copy;
        }

        protected virtual void CollectRefs(List<M3gObject3D> list)
        {
            for (int i = 0; i < AnimationTracks.Count; i++)
                if (AnimationTracks[i] != null) list.Add(AnimationTracks[i]);
        }

        public int GetReferences(object[] refs)
        {
            var list = new List<M3gObject3D>();
            CollectRefs(list);
            if (refs != null)
            {
                int n = Math.Min(refs.Length, list.Count);
                for (int i = 0; i < n; i++) refs[i] = list[i];
            }
            return list.Count;
        }
    }

    public sealed class M3gTransform : JM3GObject
    {
        // Row-major 4x4 matrix: M[row * 4 + col]. Translation is M[3], M[7], M[11].
        public readonly float[] M = new float[16];

        public M3gTransform() : base("javax/microedition/m3g/Transform") { SetIdentity(); }
        public M3gTransform(M3gTransform other) : base("javax/microedition/m3g/Transform")
        {
            if (other != null) Array.Copy(other.M, M, 16);
            else SetIdentity();
        }

        public void SetIdentity()
        {
            Array.Clear(M, 0, 16);
            M[0] = M[5] = M[10] = M[15] = 1f;
        }

        public void Set(float[] m)
        {
            if (m == null || m.Length < 16) throw new ArgumentException("matrix");
            Array.Copy(m, M, 16);
        }

        public void Set(M3gTransform t)
        {
            if (t == null) throw new NullReferenceException("transform");
            Array.Copy(t.M, M, 16);
        }

        public void Get(float[] m)
        {
            if (m == null || m.Length < 16) throw new ArgumentException("matrix");
            Array.Copy(M, m, 16);
        }

        public void PostMultiply(M3gTransform t)
        {
            if (t == null) throw new NullReferenceException("transform");
            Multiply(M, t.M, M);
        }

        public void PreMultiply(M3gTransform t)
        {
            if (t == null) throw new NullReferenceException("transform");
            Multiply(t.M, M, M);
        }

        public static void Multiply(float[] a, float[] b, float[] dst)
        {
            var r = new float[16];
            for (int row = 0; row < 4; row++)
            {
                int ro = row * 4;
                for (int col = 0; col < 4; col++)
                {
                    r[ro + col] = a[ro] * b[col]
                                + a[ro + 1] * b[4 + col]
                                + a[ro + 2] * b[8 + col]
                                + a[ro + 3] * b[12 + col];
                }
            }
            Array.Copy(r, dst, 16);
        }

        public void PostTranslate(float tx, float ty, float tz)
        {
            var t = new float[16];
            t[0] = t[5] = t[10] = t[15] = 1f;
            t[3] = tx; t[7] = ty; t[11] = tz;
            Multiply(M, t, M);
        }

        public void PostScale(float sx, float sy, float sz)
        {
            var s = new float[16];
            s[0] = sx; s[5] = sy; s[10] = sz; s[15] = 1f;
            Multiply(M, s, M);
        }

        public void PostRotate(float angleDeg, float ax, float ay, float az)
        {
            var r = RotationMatrix(angleDeg, ax, ay, az);
            Multiply(M, r, M);
        }

        public void PostRotateQuat(float qx, float qy, float qz, float qw)
        {
            var r = QuatMatrix(qx, qy, qz, qw);
            Multiply(M, r, M);
        }

        public static float[] RotationMatrix(float angleDeg, float ax, float ay, float az)
        {
            float len = (float)Math.Sqrt(ax * ax + ay * ay + az * az);
            var r = new float[16];
            r[0] = r[5] = r[10] = r[15] = 1f;
            if (len < 1e-8f) return r;
            ax /= len; ay /= len; az /= len;
            double rad = angleDeg * Math.PI / 180.0;
            float c = (float)Math.Cos(rad);
            float s = (float)Math.Sin(rad);
            float t = 1f - c;
            r[0] = t * ax * ax + c;
            r[1] = t * ax * ay - s * az;
            r[2] = t * ax * az + s * ay;
            r[4] = t * ax * ay + s * az;
            r[5] = t * ay * ay + c;
            r[6] = t * ay * az - s * ax;
            r[8] = t * ax * az - s * ay;
            r[9] = t * ay * az + s * ax;
            r[10] = t * az * az + c;
            return r;
        }

        public static float[] QuatMatrix(float x, float y, float z, float w)
        {
            float len = (float)Math.Sqrt(x * x + y * y + z * z + w * w);
            var r = new float[16];
            r[0] = r[5] = r[10] = r[15] = 1f;
            if (len < 1e-8f) return r;
            x /= len; y /= len; z /= len; w /= len;
            float xx = x * x, yy = y * y, zz = z * z;
            float xy = x * y, xz = x * z, yz = y * z;
            float wx = w * x, wy = w * y, wz = w * z;
            r[0] = 1f - 2f * (yy + zz);
            r[1] = 2f * (xy - wz);
            r[2] = 2f * (xz + wy);
            r[4] = 2f * (xy + wz);
            r[5] = 1f - 2f * (xx + zz);
            r[6] = 2f * (yz - wx);
            r[8] = 2f * (xz - wy);
            r[9] = 2f * (yz + wx);
            r[10] = 1f - 2f * (xx + yy);
            return r;
        }

        public void Transpose()
        {
            var r = new float[16];
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 4; col++)
                    r[row * 4 + col] = M[col * 4 + row];
            Array.Copy(r, M, 16);
        }

        public void Invert()
        {
            float[] m = M;
            var inv = new float[16];
            inv[0] = m[5] * m[10] * m[15] - m[5] * m[11] * m[14] - m[9] * m[6] * m[15] + m[9] * m[7] * m[14] + m[13] * m[6] * m[11] - m[13] * m[7] * m[10];
            inv[4] = -m[4] * m[10] * m[15] + m[4] * m[11] * m[14] + m[8] * m[6] * m[15] - m[8] * m[7] * m[14] - m[12] * m[6] * m[11] + m[12] * m[7] * m[10];
            inv[8] = m[4] * m[9] * m[15] - m[4] * m[11] * m[13] - m[8] * m[5] * m[15] + m[8] * m[7] * m[13] + m[12] * m[5] * m[11] - m[12] * m[7] * m[9];
            inv[12] = -m[4] * m[9] * m[14] + m[4] * m[10] * m[13] + m[8] * m[5] * m[14] - m[8] * m[6] * m[13] - m[12] * m[5] * m[10] + m[12] * m[6] * m[9];
            inv[1] = -m[1] * m[10] * m[15] + m[1] * m[11] * m[14] + m[9] * m[2] * m[15] - m[9] * m[3] * m[14] - m[13] * m[2] * m[11] + m[13] * m[3] * m[10];
            inv[5] = m[0] * m[10] * m[15] - m[0] * m[11] * m[14] - m[8] * m[2] * m[15] + m[8] * m[3] * m[14] + m[12] * m[2] * m[11] - m[12] * m[3] * m[10];
            inv[9] = -m[0] * m[9] * m[15] + m[0] * m[11] * m[13] + m[8] * m[1] * m[15] - m[8] * m[3] * m[13] - m[12] * m[1] * m[11] + m[12] * m[3] * m[9];
            inv[13] = m[0] * m[9] * m[14] - m[0] * m[10] * m[13] - m[8] * m[1] * m[14] + m[8] * m[2] * m[13] + m[12] * m[1] * m[10] - m[12] * m[2] * m[9];
            inv[2] = m[1] * m[6] * m[15] - m[1] * m[7] * m[14] - m[5] * m[2] * m[15] + m[5] * m[3] * m[14] + m[13] * m[2] * m[7] - m[13] * m[3] * m[6];
            inv[6] = -m[0] * m[6] * m[15] + m[0] * m[7] * m[14] + m[4] * m[2] * m[15] - m[4] * m[3] * m[14] - m[12] * m[2] * m[7] + m[12] * m[3] * m[6];
            inv[10] = m[0] * m[5] * m[15] - m[0] * m[7] * m[13] - m[4] * m[1] * m[15] + m[4] * m[3] * m[13] + m[12] * m[1] * m[7] - m[12] * m[3] * m[5];
            inv[14] = -m[0] * m[5] * m[14] + m[0] * m[6] * m[13] + m[4] * m[1] * m[14] - m[4] * m[2] * m[13] - m[12] * m[1] * m[6] + m[12] * m[2] * m[5];
            inv[3] = -m[1] * m[6] * m[11] + m[1] * m[7] * m[10] + m[5] * m[2] * m[11] - m[5] * m[3] * m[10] - m[9] * m[2] * m[7] + m[9] * m[3] * m[6];
            inv[7] = m[0] * m[6] * m[11] - m[0] * m[7] * m[10] - m[4] * m[2] * m[11] + m[4] * m[3] * m[10] + m[8] * m[2] * m[7] - m[8] * m[3] * m[6];
            inv[11] = -m[0] * m[5] * m[11] + m[0] * m[7] * m[9] + m[4] * m[1] * m[11] - m[4] * m[3] * m[9] - m[8] * m[1] * m[7] + m[8] * m[3] * m[5];
            inv[15] = m[0] * m[5] * m[10] - m[0] * m[6] * m[9] - m[4] * m[1] * m[10] + m[4] * m[2] * m[9] + m[8] * m[1] * m[6] - m[8] * m[2] * m[5];

            float det = m[0] * inv[0] + m[1] * inv[4] + m[2] * inv[8] + m[3] * inv[12];
            if (Math.Abs(det) < 1e-12f) throw new ArithmeticException("singular matrix");
            float invDet = 1f / det;
            for (int i = 0; i < 16; i++) m[i] = inv[i] * invDet;
        }

        public void TransformVectors(float[] v)
        {
            if (v == null) throw new NullReferenceException("vectors");
            for (int i = 0; i + 3 < v.Length; i += 4)
            {
                float x = v[i], y = v[i + 1], z = v[i + 2], w = v[i + 3];
                v[i]     = M[0] * x + M[1] * y + M[2] * z + M[3] * w;
                v[i + 1] = M[4] * x + M[5] * y + M[6] * z + M[7] * w;
                v[i + 2] = M[8] * x + M[9] * y + M[10] * z + M[11] * w;
                v[i + 3] = M[12] * x + M[13] * y + M[14] * z + M[15] * w;
            }
        }

        public void TransformVertexArray(M3gVertexArray va, float[] outArr, bool wOne)
        {
            if (va == null || outArr == null) throw new NullReferenceException();
            int n = va.VertexCount;
            int comps = va.ComponentCount;
            float wVal = wOne ? 1f : 0f;
            for (int i = 0; i < n; i++)
            {
                float x = va.GetFloat(i, 0);
                float y = comps > 1 ? va.GetFloat(i, 1) : 0f;
                float z = comps > 2 ? va.GetFloat(i, 2) : 0f;
                float w = comps > 3 ? va.GetFloat(i, 3) : wVal;
                int o = i * 4;
                if (o + 3 >= outArr.Length) break;
                outArr[o]     = M[0] * x + M[1] * y + M[2] * z + M[3] * w;
                outArr[o + 1] = M[4] * x + M[5] * y + M[6] * z + M[7] * w;
                outArr[o + 2] = M[8] * x + M[9] * y + M[10] * z + M[11] * w;
                outArr[o + 3] = M[12] * x + M[13] * y + M[14] * z + M[15] * w;
            }
        }
    }

    public class M3gTransformable : M3gObject3D
    {
        public float Tx, Ty, Tz;
        public float Sx = 1f, Sy = 1f, Sz = 1f;
        public float[] OrientMat = new float[16] { 1, 0, 0, 0,  0, 1, 0, 0,  0, 0, 1, 0,  0, 0, 0, 1 };
        public M3gTransform ExtraTransform;

        public M3gTransformable(string className) : base(className) { }

        public void SetOrientation(float angleDeg, float ax, float ay, float az)
        {
            OrientMat = M3gTransform.RotationMatrix(angleDeg, ax, ay, az);
        }

        public void SetOrientationQuat(float qx, float qy, float qz, float qw)
        {
            OrientMat = M3gTransform.QuatMatrix(qx, qy, qz, qw);
        }

        public void PostRotate(float angleDeg, float ax, float ay, float az)
        {
            var r = M3gTransform.RotationMatrix(angleDeg, ax, ay, az);
            M3gTransform.Multiply(OrientMat, r, OrientMat);
        }

        public void PreRotate(float angleDeg, float ax, float ay, float az)
        {
            var r = M3gTransform.RotationMatrix(angleDeg, ax, ay, az);
            M3gTransform.Multiply(r, OrientMat, OrientMat);
        }

        public void GetOrientation(float[] angleAxis)
        {
            if (angleAxis == null || angleAxis.Length < 4) return;
            float trace = OrientMat[0] + OrientMat[5] + OrientMat[10];
            float cosA = Math.Max(-1f, Math.Min(1f, (trace - 1f) * 0.5f));
            float angle = (float)(Math.Acos(cosA) * 180.0 / Math.PI);
            float rx = OrientMat[9] - OrientMat[6];
            float ry = OrientMat[2] - OrientMat[8];
            float rz = OrientMat[4] - OrientMat[1];
            float len = (float)Math.Sqrt(rx * rx + ry * ry + rz * rz);
            if (len < 1e-5f)
            {
                if (trace < 0f)
                {
                    float xx = (OrientMat[0] + 1f) * 0.5f;
                    float yy = (OrientMat[5] + 1f) * 0.5f;
                    float zz = (OrientMat[10] + 1f) * 0.5f;
                    if (xx >= yy && xx >= zz)
                    {
                        float x = (float)Math.Sqrt(Math.Max(0f, xx));
                        angleAxis[0] = 180f; angleAxis[1] = x; angleAxis[2] = x > 1e-6f ? OrientMat[1] / (2f * x) : 0f; angleAxis[3] = x > 1e-6f ? OrientMat[2] / (2f * x) : 0f;
                    }
                    else if (yy >= zz)
                    {
                        float y = (float)Math.Sqrt(Math.Max(0f, yy));
                        angleAxis[0] = 180f; angleAxis[1] = y > 1e-6f ? OrientMat[1] / (2f * y) : 0f; angleAxis[2] = y; angleAxis[3] = y > 1e-6f ? OrientMat[6] / (2f * y) : 0f;
                    }
                    else
                    {
                        float z = (float)Math.Sqrt(Math.Max(0f, zz));
                        angleAxis[0] = 180f; angleAxis[1] = z > 1e-6f ? OrientMat[2] / (2f * z) : 0f; angleAxis[2] = z > 1e-6f ? OrientMat[6] / (2f * z) : 0f; angleAxis[3] = z;
                    }
                    return;
                }
                angleAxis[0] = 0; angleAxis[1] = 0; angleAxis[2] = 0; angleAxis[3] = 1;
            }
            else { angleAxis[0] = angle; angleAxis[1] = rx / len; angleAxis[2] = ry / len; angleAxis[3] = rz / len; }
        }

        public override M3gObject3D Duplicate()
        {
            var copy = (M3gTransformable)base.Duplicate();
            copy.OrientMat = (float[])OrientMat.Clone();
            copy.ExtraTransform = ExtraTransform != null ? new M3gTransform(ExtraTransform) : null;
            return copy;
        }

        public void GetCompositeTransform(M3gTransform dst)
        {
            if (dst == null) return;
            // T * R * S * ExtraTransform
            var m = dst.M;
            m[0] = OrientMat[0] * Sx; m[1] = OrientMat[1] * Sy; m[2] = OrientMat[2] * Sz; m[3] = Tx;
            m[4] = OrientMat[4] * Sx; m[5] = OrientMat[5] * Sy; m[6] = OrientMat[6] * Sz; m[7] = Ty;
            m[8] = OrientMat[8] * Sx; m[9] = OrientMat[9] * Sy; m[10] = OrientMat[10] * Sz; m[11] = Tz;
            m[12] = 0f; m[13] = 0f; m[14] = 0f; m[15] = 1f;
            if (ExtraTransform != null) M3gTransform.Multiply(m, ExtraTransform.M, m);
        }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            switch (prop)
            {
                case M3g.ANIM_TRANSLATION:
                    if (val.Length >= 3) { Tx = val[0]; Ty = val[1]; Tz = val[2]; }
                    break;
                case M3g.ANIM_SCALE:
                    if (val.Length == 1) { Sx = Sy = Sz = val[0]; }
                    else if (val.Length >= 3) { Sx = val[0]; Sy = val[1]; Sz = val[2]; }
                    break;
                case M3g.ANIM_ORIENTATION:
                    if (val.Length >= 4) SetOrientationQuat(val[0], val[1], val[2], val[3]);
                    break;
            }
        }
    }

    public class M3gNode : M3gTransformable
    {
        public M3gNode Parent;
        public bool RenderingEnabled = true;
        public bool PickingEnabled = true;
        public float AlphaFactor = 1f;
        public int Scope = -1;
        public M3gNode ZRef, YRef;
        public int ZTarget = M3g.NODE_NONE, YTarget = M3g.NODE_NONE;

        public M3gNode(string className) : base(className) { }

        public bool GetTransformTo(M3gNode target, M3gTransform dst)
        {
            if (target == null || dst == null) return false;
            var thisChain = new List<M3gNode>();
            for (var n = this; n != null; n = n.Parent) thisChain.Add(n);
            var targetChain = new List<M3gNode>();
            for (var n = target; n != null; n = n.Parent) targetChain.Add(n);

            M3gNode lca = null;
            for (int i = 0; i < thisChain.Count && lca == null; i++)
                for (int j = 0; j < targetChain.Count; j++)
                    if (ReferenceEquals(thisChain[i], targetChain[j])) { lca = thisChain[i]; break; }
            if (lca == null) return false;

            var toLca = new M3gTransform();
            var tmp = new M3gTransform();
            for (var n = this; !ReferenceEquals(n, lca); n = n.Parent)
            {
                n.GetCompositeTransform(tmp);
                var next = new M3gTransform(tmp);
                next.PostMultiply(toLca);
                toLca.Set(next);
            }
            var targetToLca = new M3gTransform();
            for (var n = target; !ReferenceEquals(n, lca); n = n.Parent)
            {
                n.GetCompositeTransform(tmp);
                var next = new M3gTransform(tmp);
                next.PostMultiply(targetToLca);
                targetToLca.Set(next);
            }
            targetToLca.Invert();
            targetToLca.PostMultiply(toLca);
            dst.Set(targetToLca);
            return true;
        }

        public virtual void Align(M3gNode reference)
        {
            if (Parent == null) return;
            var zRef = ZRef ?? reference;
            var yRef = YRef ?? reference;
            bool hasZ = ZTarget != M3g.NODE_NONE && zRef != null && !ReferenceEquals(zRef, this);
            bool hasY = YTarget != M3g.NODE_NONE && yRef != null && !ReferenceEquals(yRef, this);
            if (!hasZ && !hasY) return;

            float zx = OrientMat[2], zy = OrientMat[6], zz = OrientMat[10];
            float yx = OrientMat[1], yy = OrientMat[5], yz = OrientMat[9];

            if (hasZ)
            {
                float dx, dy, dz;
                if (TryGetAlignmentVector(zRef, ZTarget, out dx, out dy, out dz))
                {
                    zx = dx; zy = dy; zz = dz;
                }
                else hasZ = false;
            }
            if (hasY)
            {
                float dx, dy, dz;
                if (TryGetAlignmentVector(yRef, YTarget, out dx, out dy, out dz))
                {
                    yx = dx; yy = dy; yz = dz;
                }
                else hasY = false;
            }
            if (!hasZ && !hasY) return;

            if (hasZ)
            {
                if (!Normalize3(ref zx, ref zy, ref zz)) return;
                float xx = yy * zz - yz * zy;
                float xy = yz * zx - yx * zz;
                float xz = yx * zy - yy * zx;
                if (!Normalize3(ref xx, ref xy, ref xz))
                {
                    // Collinear hint: pick a fallback perpendicular axis
                    float hx = Math.Abs(zx) < 0.9f ? 1f : 0f, hy = Math.Abs(zx) < 0.9f ? 0f : 1f, hz = 0f;
                    xx = hy * zz - hz * zy; xy = hz * zx - hx * zz; xz = hx * zy - hy * zx;
                    if (!Normalize3(ref xx, ref xy, ref xz)) return;
                }
                yx = zy * xz - zz * xy;
                yy = zz * xx - zx * xz;
                yz = zx * xy - zy * xx;
                SetBasis(xx, xy, xz, yx, yy, yz, zx, zy, zz);
            }
            else
            {
                if (!Normalize3(ref yx, ref yy, ref yz)) return;
                float xx = yy * zz - yz * zy;
                float xy = yz * zx - yx * zz;
                float xz = yx * zy - yy * zx;
                if (!Normalize3(ref xx, ref xy, ref xz))
                {
                    float hx = Math.Abs(yx) < 0.9f ? 1f : 0f, hy = Math.Abs(yx) < 0.9f ? 0f : 1f, hz = 0f;
                    xx = yy * hz - yz * hy; xy = yz * hx - yx * hz; xz = yx * hy - yy * hx;
                    if (!Normalize3(ref xx, ref xy, ref xz)) return;
                }
                zx = xy * yz - xz * yy;
                zy = xz * yx - xx * yz;
                zz = xx * yy - xy * yx;
                SetBasis(xx, xy, xz, yx, yy, yz, zx, zy, zz);
            }
        }

        private bool TryGetAlignmentVector(M3gNode target, int mode, out float dx, out float dy, out float dz)
        {
            dx = dy = dz = 0f;
            var t = new M3gTransform();
            if (!target.GetTransformTo(Parent, t)) return false;
            var m = t.M;
            switch (mode)
            {
                case M3g.NODE_ORIGIN: dx = m[3] - Tx; dy = m[7] - Ty; dz = m[11] - Tz; return true;
                case M3g.NODE_X_AXIS: dx = m[0]; dy = m[4]; dz = m[8]; return true;
                case M3g.NODE_Y_AXIS: dx = m[1]; dy = m[5]; dz = m[9]; return true;
                case M3g.NODE_Z_AXIS: dx = m[2]; dy = m[6]; dz = m[10]; return true;
                default: return false;
            }
        }

        private static bool Normalize3(ref float x, ref float y, ref float z)
        {
            float len = (float)Math.Sqrt(x * x + y * y + z * z);
            if (len < 1e-6f) return false;
            x /= len; y /= len; z /= len;
            return true;
        }

        private void SetBasis(float xx, float xy, float xz, float yx, float yy, float yz, float zx, float zy, float zz)
        {
            OrientMat[0] = xx; OrientMat[1] = yx; OrientMat[2] = zx; OrientMat[3] = 0f;
            OrientMat[4] = xy; OrientMat[5] = yy; OrientMat[6] = zy; OrientMat[7] = 0f;
            OrientMat[8] = xz; OrientMat[9] = yz; OrientMat[10] = zz; OrientMat[11] = 0f;
            OrientMat[12] = 0f; OrientMat[13] = 0f; OrientMat[14] = 0f; OrientMat[15] = 1f;
        }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            if (prop == M3g.ANIM_ALPHA && val.Length >= 1) { AlphaFactor = Math.Max(0f, Math.Min(1f, val[0])); return; }
            if (prop == M3g.ANIM_VISIBILITY && val.Length >= 1) { RenderingEnabled = val[0] >= 0.5f; return; }
            if (prop == M3g.ANIM_PICKABILITY && val.Length >= 1) { PickingEnabled = val[0] >= 0.5f; return; }
            base.ApplyAnimatedProperty(prop, val, weight);
        }
    }

    public class M3gGroup : M3gNode
    {
        public List<M3gNode> Children = new List<M3gNode>();
        // Original child objects as the game added them, keyed by their native peer.
        public readonly Dictionary<M3gNode, object> ChildRefs = new Dictionary<M3gNode, object>();

        public M3gGroup(string className = "javax/microedition/m3g/Group") : base(className) { }

        public void AddChild(M3gNode child)
        {
            if (child == null) throw new NullReferenceException("child");
            if (child.Parent != null) throw new ArgumentException("child already has parent");
            child.Parent = this;
            Children.Add(child);
        }

        public void RemoveChild(M3gNode child)
        {
            if (child == null) return;
            if (Children.Remove(child)) child.Parent = null;
        }

        public override int Animate(int time)
        {
            int v = base.Animate(time);
            for (int i = 0; i < Children.Count; i++)
                v = Math.Min(v, Children[i].Animate(time));
            return v;
        }

        public override void Align(M3gNode reference)
        {
            base.Align(reference);
            for (int i = 0; i < Children.Count; i++)
                Children[i].Align(reference);
        }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            for (int i = 0; i < Children.Count; i++)
            {
                r = Children[i].Find(userId);
                if (r != null) return r;
            }
            return null;
        }

        public override M3gObject3D Duplicate()
        {
            var copy = (M3gGroup)base.Duplicate();
            copy.Parent = null;
            copy.Children = new List<M3gNode>(Children.Count);
            for (int i = 0; i < Children.Count; i++)
            {
                var cc = (M3gNode)Children[i].Duplicate();
                cc.Parent = copy;
                copy.Children.Add(cc);
            }
            return copy;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            for (int i = 0; i < Children.Count; i++)
                if (Children[i] != null) list.Add(Children[i]);
        }
    }

    public sealed class M3gWorld : M3gGroup
    {
        public M3gCamera ActiveCamera;
        public M3gBackground Background;

        public M3gWorld() : base("javax/microedition/m3g/World") { }

        public override int Animate(int time)
        {
            int v = base.Animate(time);
            if (Background != null) v = Math.Min(v, Background.Animate(time));
            return v;
        }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            if (ActiveCamera != null) { r = ActiveCamera.Find(userId); if (r != null) return r; }
            if (Background != null) { r = Background.Find(userId); if (r != null) return r; }
            return null;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            if (ActiveCamera != null) list.Add(ActiveCamera);
            if (Background != null) list.Add(Background);
        }
    }

    public sealed class M3gCamera : M3gNode
    {
        public int ProjectionType = M3g.CAMERA_GENERIC;
        public float Fovy = 60f, AspectRatio = 1f, Near = 1f, Far = 1000f;
        public readonly M3gTransform GenericMatrix = new M3gTransform();

        public M3gCamera() : base("javax/microedition/m3g/Camera") { }

        public void SetPerspective(float fovy, float aspect, float near, float far)
        {
            ProjectionType = M3g.CAMERA_PERSPECTIVE;
            Fovy = fovy; AspectRatio = aspect; Near = near; Far = far;
            BuildPerspective();
        }

        public void SetParallel(float fovy, float aspect, float near, float far)
        {
            ProjectionType = M3g.CAMERA_PARALLEL;
            Fovy = fovy; AspectRatio = aspect; Near = near; Far = far;
            BuildParallel();
        }

        private void BuildPerspective()
        {
            float h = (float)Math.Tan(Fovy * Math.PI / 360.0);
            float w = h * AspectRatio;
            var m = GenericMatrix.M;
            Array.Clear(m, 0, 16);
            m[0] = w != 0f ? 1f / w : 1f;
            m[5] = h != 0f ? 1f / h : 1f;
            float d = Far - Near;
            m[10] = d != 0f ? -(Far + Near) / d : -1f;
            m[11] = d != 0f ? -2f * Near * Far / d : -1f;
            m[14] = -1f;
        }

        private void BuildParallel()
        {
            float h = Fovy * 0.5f;
            float w = h * AspectRatio;
            var m = GenericMatrix.M;
            Array.Clear(m, 0, 16);
            m[0] = w != 0f ? 1f / w : 1f;
            m[5] = h != 0f ? 1f / h : 1f;
            float d = Far - Near;
            m[10] = d != 0f ? -2f / d : -1f;
            m[11] = d != 0f ? -(Far + Near) / d : 0f;
            m[15] = 1f;
        }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            if (prop == M3g.ANIM_FIELD_OF_VIEW && val.Length >= 1) { Fovy = val[0]; if (ProjectionType == M3g.CAMERA_PERSPECTIVE) BuildPerspective(); else if (ProjectionType == M3g.CAMERA_PARALLEL) BuildParallel(); return; }
            if (prop == M3g.ANIM_NEAR_DISTANCE && val.Length >= 1) { Near = val[0]; if (ProjectionType == M3g.CAMERA_PERSPECTIVE) BuildPerspective(); else if (ProjectionType == M3g.CAMERA_PARALLEL) BuildParallel(); return; }
            if (prop == M3g.ANIM_FAR_DISTANCE && val.Length >= 1) { Far = val[0]; if (ProjectionType == M3g.CAMERA_PERSPECTIVE) BuildPerspective(); else if (ProjectionType == M3g.CAMERA_PARALLEL) BuildParallel(); return; }
            base.ApplyAnimatedProperty(prop, val, weight);
        }
    }

    public sealed class M3gLight : M3gNode
    {
        public int Mode = M3g.LIGHT_DIRECTIONAL;
        public int Color = unchecked((int)0x00FFFFFF);
        public float Intensity = 1f;
        public float ConstAtten = 1f, LinearAtten, QuadAtten;
        public float SpotAngle = 45f, SpotExponent;

        public M3gLight() : base("javax/microedition/m3g/Light") { }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            if (prop == M3g.ANIM_COLOR && val.Length >= 3)
            {
                int r = ClampByte(val[0] * 255f), g = ClampByte(val[1] * 255f), b = ClampByte(val[2] * 255f);
                Color = (r << 16) | (g << 8) | b;
                return;
            }
            if (prop == M3g.ANIM_INTENSITY && val.Length >= 1) { Intensity = val[0]; return; }
            if (prop == M3g.ANIM_SPOT_ANGLE && val.Length >= 1) { SpotAngle = val[0]; return; }
            if (prop == M3g.ANIM_SPOT_EXPONENT && val.Length >= 1) { SpotExponent = val[0]; return; }
            base.ApplyAnimatedProperty(prop, val, weight);
        }

        private static int ClampByte(float v) { return v <= 0f ? 0 : (v >= 255f ? 255 : (int)v); }
    }

    public sealed class M3gBackground : M3gObject3D
    {
        public int Color = 0;
        public bool ColorClearEnable = true;
        public bool DepthClearEnable = true;
        public M3gImage2D Image;
        public int ModeX = M3g.BG_BORDER, ModeY = M3g.BG_BORDER;
        public int CropX, CropY, CropW, CropH;

        public M3gBackground() : base("javax/microedition/m3g/Background") { }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            return Image != null ? Image.Find(userId) : null;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            if (Image != null) list.Add(Image);
        }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            if (prop == M3g.ANIM_COLOR && val.Length >= 3)
            {
                int r = (int)Math.Max(0, Math.Min(255, val[0] * 255f));
                int g = (int)Math.Max(0, Math.Min(255, val[1] * 255f));
                int b = (int)Math.Max(0, Math.Min(255, val[2] * 255f));
                int a = val.Length >= 4 ? (int)Math.Max(0, Math.Min(255, val[3] * 255f)) : (Color >> 24) & 0xFF;
                Color = (a << 24) | (r << 16) | (g << 8) | b;
            }
            else if (prop == M3g.ANIM_CROP && val.Length >= 2)
            {
                CropX = (int)Math.Round(val[0]);
                CropY = (int)Math.Round(val[1]);
                if (val.Length >= 4) { CropW = (int)Math.Round(val[2]); CropH = (int)Math.Round(val[3]); }
            }
        }
    }

    public sealed class M3gImage2D : M3gObject3D
    {
        public int Format;
        public int Width, Height;
        public bool Mutable;
        public int[] Pixels; // ARGB8888

        public M3gImage2D(int format, int width, int height) : base("javax/microedition/m3g/Image2D")
        {
            Format = format; Width = width; Height = height; Mutable = true;
            Pixels = new int[Math.Max(1, width * height)];
        }

        public M3gImage2D(int format, int width, int height, byte[] data, byte[] palette) : base("javax/microedition/m3g/Image2D")
        {
            Format = format; Width = width; Height = height; Mutable = false;
            Pixels = new int[Math.Max(1, width * height)];
            if (palette != null && data != null) SetPaletted(data, palette);
            else if (data != null) SetBytes(0, 0, width, height, data);
        }

        public M3gImage2D(int format, MicroEmu.Lcdui.Image img) : base("javax/microedition/m3g/Image2D")
        {
            Format = format;
            if (img != null)
            {
                Width = img.Width; Height = img.Height;
                Pixels = new int[img.Pixels.Length];
                Array.Copy(img.Pixels, Pixels, img.Pixels.Length);
            }
            else
            {
                Width = 1; Height = 1; Pixels = new int[1];
            }
        }

        private void SetPaletted(byte[] indices, byte[] palette)
        {
            int bpp = BppForFormat(Format);
            int n = Math.Min(indices.Length, Width * Height);
            for (int i = 0; i < n; i++)
            {
                int idx = (indices[i] & 0xFF) * bpp;
                Pixels[i] = DecodePixel(palette, idx, Format);
            }
        }

        public void SetBytes(int x, int y, int w, int h, byte[] data)
        {
            if (data == null) return;
            int bpp = BppForFormat(Format);
            int src = 0;
            for (int row = 0; row < h; row++)
            {
                int dy = y + row;
                if (dy < 0 || dy >= Height) { src += w * bpp; continue; }
                for (int col = 0; col < w; col++)
                {
                    int dx = x + col;
                    if (src + bpp <= data.Length && dx >= 0 && dx < Width)
                        Pixels[dy * Width + dx] = DecodePixel(data, src, Format);
                    src += bpp;
                }
            }
        }

        private static int BppForFormat(int fmt)
        {
            switch (fmt)
            {
                case M3g.IMG_ALPHA:
                case M3g.IMG_LUMINANCE: return 1;
                case M3g.IMG_LUMINANCE_ALPHA: return 2;
                case M3g.IMG_RGB: return 3;
                case M3g.IMG_RGBA: return 4;
                default: return 4;
            }
        }

        private static int DecodePixel(byte[] d, int o, int fmt)
        {
            if (o < 0 || o >= d.Length) return 0;
            switch (fmt)
            {
                case M3g.IMG_ALPHA: return ((d[o] & 0xFF) << 24) | 0x00FFFFFF;
                case M3g.IMG_LUMINANCE: { int l = d[o] & 0xFF; return unchecked((int)0xFF000000) | (l << 16) | (l << 8) | l; }
                case M3g.IMG_LUMINANCE_ALPHA: { int l = d[o] & 0xFF, a = o + 1 < d.Length ? d[o + 1] & 0xFF : 255; return (a << 24) | (l << 16) | (l << 8) | l; }
                case M3g.IMG_RGB: { int r = d[o] & 0xFF, g = o + 1 < d.Length ? d[o + 1] & 0xFF : 0, b = o + 2 < d.Length ? d[o + 2] & 0xFF : 0; return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b; }
                case M3g.IMG_RGBA: { int r = d[o] & 0xFF, g = o + 1 < d.Length ? d[o + 1] & 0xFF : 0, b = o + 2 < d.Length ? d[o + 2] & 0xFF : 0, a = o + 3 < d.Length ? d[o + 3] & 0xFF : 255; return (a << 24) | (r << 16) | (g << 8) | b; }
                default: return unchecked((int)0xFF000000);
            }
        }
    }

    public sealed class M3gTexture2D : M3gTransformable
    {
        public M3gImage2D Image;
        public int LevelFilter = M3g.TEX_FILTER_BASE_LEVEL;
        public int ImageFilter = M3g.TEX_FILTER_NEAREST;
        public int WrapS = M3g.TEX_WRAP_REPEAT;
        public int WrapT = M3g.TEX_WRAP_REPEAT;
        public int Blending = M3g.TEX_FUNC_MODULATE;
        public int BlendColor = 0;

        public M3gTexture2D(M3gImage2D image = null) : base("javax/microedition/m3g/Texture2D") { Image = image; }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            return Image != null ? Image.Find(userId) : null;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            if (Image != null) list.Add(Image);
        }
    }

    public sealed class M3gMaterial : M3gObject3D
    {
        public int AmbientColor = 0x00333333;
        public int DiffuseColor = unchecked((int)0xFFCCCCCC);
        public int EmissiveColor = 0;
        public int SpecularColor = 0;
        public float Shininess = 0f;
        public bool VertexColorTracking = false;

        public M3gMaterial() : base("javax/microedition/m3g/Material") { }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            if (prop == M3g.ANIM_SHININESS && val.Length >= 1) { Shininess = Math.Max(0f, Math.Min(128f, val[0])); return; }
            if (val.Length < 3) return;
            int r = (int)Math.Max(0, Math.Min(255, val[0] * 255f));
            int g = (int)Math.Max(0, Math.Min(255, val[1] * 255f));
            int b = (int)Math.Max(0, Math.Min(255, val[2] * 255f));
            int rgb = (r << 16) | (g << 8) | b;
            switch (prop)
            {
                case M3g.ANIM_AMBIENT_COLOR: AmbientColor = rgb; break;
                case M3g.ANIM_DIFFUSE_COLOR:
                {
                    int a = val.Length >= 4 ? (int)Math.Max(0, Math.Min(255, val[3] * 255f)) : (DiffuseColor >> 24) & 0xFF;
                    DiffuseColor = (a << 24) | rgb;
                    break;
                }
                case M3g.ANIM_EMISSIVE_COLOR: EmissiveColor = rgb; break;
                case M3g.ANIM_SPECULAR_COLOR: SpecularColor = rgb; break;
            }
        }
    }

    public sealed class M3gPolygonMode : M3gObject3D
    {
        public int Culling = M3g.POLY_CULL_BACK;
        public int Shading = M3g.POLY_SHADE_SMOOTH;
        public int Winding = M3g.POLY_WINDING_CCW;
        public bool TwoSidedLighting;
        public bool LocalCameraLighting;
        public bool PerspectiveCorrection;

        public M3gPolygonMode() : base("javax/microedition/m3g/PolygonMode") { }
    }

    public sealed class M3gCompositingMode : M3gObject3D
    {
        public int Blending = M3g.COMP_REPLACE;
        public float AlphaThreshold = 0f;
        public bool AlphaWrite = true;
        public bool ColorWrite = true;
        public bool DepthTest = true;
        public bool DepthWrite = true;
        public float DepthOffsetFactor, DepthOffsetUnits;

        public M3gCompositingMode() : base("javax/microedition/m3g/CompositingMode") { }
    }

    public sealed class M3gFog : M3gObject3D
    {
        public int Mode = M3g.FOG_LINEAR;
        public int Color = 0;
        public float Density = 1f, Near = 0f, Far = 1f;

        public M3gFog() : base("javax/microedition/m3g/Fog") { }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            if (prop == M3g.ANIM_DENSITY && val.Length >= 1) { Density = Math.Max(0f, val[0]); return; }
            if (prop == M3g.ANIM_NEAR_DISTANCE && val.Length >= 1) { Near = val[0]; return; }
            if (prop == M3g.ANIM_FAR_DISTANCE && val.Length >= 1) { Far = val[0]; return; }
            if (prop == M3g.ANIM_COLOR && val.Length >= 3)
            {
                int r = (int)Math.Max(0, Math.Min(255, val[0] * 255f));
                int g = (int)Math.Max(0, Math.Min(255, val[1] * 255f));
                int b = (int)Math.Max(0, Math.Min(255, val[2] * 255f));
                Color = (r << 16) | (g << 8) | b;
            }
        }
    }

    public sealed class M3gAppearance : M3gObject3D
    {
        public int Layer;
        public M3gPolygonMode PolygonMode;
        public M3gCompositingMode CompositingMode;
        public M3gMaterial Material;
        public M3gFog Fog;
        public M3gTexture2D[] Textures = new M3gTexture2D[4];

        public M3gAppearance() : base("javax/microedition/m3g/Appearance") { }

        public override int Animate(int time)
        {
            int v = base.Animate(time);
            if (Material != null) v = Math.Min(v, Material.Animate(time));
            if (Fog != null) v = Math.Min(v, Fog.Animate(time));
            for (int i = 0; i < Textures.Length; i++)
                if (Textures[i] != null) v = Math.Min(v, Textures[i].Animate(time));
            return v;
        }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            if (PolygonMode != null) { r = PolygonMode.Find(userId); if (r != null) return r; }
            if (CompositingMode != null) { r = CompositingMode.Find(userId); if (r != null) return r; }
            if (Material != null) { r = Material.Find(userId); if (r != null) return r; }
            if (Fog != null) { r = Fog.Find(userId); if (r != null) return r; }
            for (int i = 0; i < Textures.Length; i++)
                if (Textures[i] != null) { r = Textures[i].Find(userId); if (r != null) return r; }
            return null;
        }

        public override M3gObject3D Duplicate()
        {
            var copy = (M3gAppearance)base.Duplicate();
            copy.Textures = (M3gTexture2D[])Textures.Clone();
            return copy;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            if (PolygonMode != null) list.Add(PolygonMode);
            if (CompositingMode != null) list.Add(CompositingMode);
            if (Material != null) list.Add(Material);
            if (Fog != null) list.Add(Fog);
            for (int i = 0; i < Textures.Length; i++) if (Textures[i] != null) list.Add(Textures[i]);
        }
    }

    public sealed class M3gVertexArray : M3gObject3D
    {
        public readonly int VertexCount;
        public readonly int ComponentCount;
        public readonly int ComponentSize; // 1 = byte, 2 = short
        public readonly sbyte[] ByteData;
        public readonly short[] ShortData;

        public M3gVertexArray(int count, int comps, int size) : base("javax/microedition/m3g/VertexArray")
        {
            VertexCount = count; ComponentCount = comps; ComponentSize = size;
            if (size == 1) ByteData = new sbyte[count * comps];
            else ShortData = new short[count * comps];
        }

        public void Set(int first, int count, sbyte[] vals)
        {
            if (ByteData == null || vals == null) return;
            Array.Copy(vals, 0, ByteData, first * ComponentCount, Math.Min(vals.Length, count * ComponentCount));
        }

        public void Set(int first, int count, short[] vals)
        {
            if (ShortData == null || vals == null) return;
            Array.Copy(vals, 0, ShortData, first * ComponentCount, Math.Min(vals.Length, count * ComponentCount));
        }

        public float GetFloat(int vertex, int comp)
        {
            int idx = vertex * ComponentCount + comp;
            if (ByteData != null) return idx < ByteData.Length ? (float)ByteData[idx] : 0f;
            if (ShortData != null) return idx < ShortData.Length ? (float)ShortData[idx] : 0f;
            return 0f;
        }

        public int GetUnsignedByte(int vertex, int comp)
        {
            int idx = vertex * ComponentCount + comp;
            if (ByteData != null) return idx < ByteData.Length ? (ByteData[idx] & 0xFF) : 255;
            if (ShortData != null) return idx < ShortData.Length ? (ShortData[idx] & 0xFF) : 255;
            return 255;
        }
    }

    public sealed class M3gVertexBuffer : M3gObject3D
    {
        public M3gVertexArray Positions;
        public float PosScale = 1f;
        public readonly float[] PosBias = new float[3];
        public M3gVertexArray Normals;
        public M3gVertexArray Colors;
        public readonly M3gVertexArray[] TexCoords = new M3gVertexArray[4];
        // The original objects as the game passed them (may be interpreted subclasses such as cc).
        public object PositionsRef, NormalsRef, ColorsRef;
        public readonly object[] TexCoordRefs = new object[4];
        public readonly float[] TexScale = new float[] { 1f, 1f, 1f, 1f };
        public readonly float[][] TexBias = new float[][] { new float[3], new float[3], new float[3], new float[3] };
        public int DefaultColor = unchecked((int)0xFFFFFFFF);

        public M3gVertexBuffer() : base("javax/microedition/m3g/VertexBuffer") { }

        public int VertexCount
        {
            get
            {
                if (Positions != null) return Positions.VertexCount;
                if (Normals != null) return Normals.VertexCount;
                if (Colors != null) return Colors.VertexCount;
                for (int i = 0; i < TexCoords.Length; i++) if (TexCoords[i] != null) return TexCoords[i].VertexCount;
                return 0;
            }
        }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            if (Positions != null) { r = Positions.Find(userId); if (r != null) return r; }
            if (Normals != null) { r = Normals.Find(userId); if (r != null) return r; }
            if (Colors != null) { r = Colors.Find(userId); if (r != null) return r; }
            for (int i = 0; i < TexCoords.Length; i++)
                if (TexCoords[i] != null) { r = TexCoords[i].Find(userId); if (r != null) return r; }
            return null;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            if (Positions != null) list.Add(Positions);
            if (Normals != null) list.Add(Normals);
            if (Colors != null) list.Add(Colors);
            for (int i = 0; i < TexCoords.Length; i++) if (TexCoords[i] != null) list.Add(TexCoords[i]);
        }
    }

    public class M3gIndexBuffer : M3gObject3D
    {
        public int[] Indices = new int[0];
        public int[] StripLengths = new int[0];

        public M3gIndexBuffer(string className = "javax/microedition/m3g/IndexBuffer") : base(className) { }
    }

    public sealed class M3gTriangleStripArray : M3gIndexBuffer
    {
        public M3gTriangleStripArray() : base("javax/microedition/m3g/TriangleStripArray") { }

        public M3gTriangleStripArray(int firstIndex, int[] stripLengths) : base("javax/microedition/m3g/TriangleStripArray")
        {
            StripLengths = stripLengths != null ? (int[])stripLengths.Clone() : new int[0];
            int total = 0;
            for (int i = 0; i < StripLengths.Length; i++) total += StripLengths[i];
            Indices = new int[total];
            for (int i = 0; i < total; i++) Indices[i] = firstIndex + i;
        }

        public M3gTriangleStripArray(int[] indices, int[] stripLengths) : base("javax/microedition/m3g/TriangleStripArray")
        {
            Indices = indices != null ? (int[])indices.Clone() : new int[0];
            StripLengths = stripLengths != null ? (int[])stripLengths.Clone() : new int[0];
        }
    }

    public class M3gMesh : M3gNode
    {
        public M3gVertexBuffer Vertices;
        public M3gIndexBuffer[] Submeshes = new M3gIndexBuffer[0];
        // The original submesh objects as the game passed them (may be interpreted subclasses such as bx).
        public object[] SubmeshRefs;
        public M3gAppearance[] Appearances = new M3gAppearance[0];

        public M3gMesh(string className = "javax/microedition/m3g/Mesh") : base(className) { }

        public override int Animate(int time)
        {
            int v = base.Animate(time);
            for (int i = 0; i < Appearances.Length; i++)
                if (Appearances[i] != null) v = Math.Min(v, Appearances[i].Animate(time));
            return v;
        }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            if (Vertices != null) { r = Vertices.Find(userId); if (r != null) return r; }
            for (int i = 0; i < Submeshes.Length; i++)
                if (Submeshes[i] != null) { r = Submeshes[i].Find(userId); if (r != null) return r; }
            for (int i = 0; i < Appearances.Length; i++)
                if (Appearances[i] != null) { r = Appearances[i].Find(userId); if (r != null) return r; }
            return null;
        }

        public override M3gObject3D Duplicate()
        {
            var copy = (M3gMesh)base.Duplicate();
            copy.Parent = null;
            copy.Submeshes = (M3gIndexBuffer[])Submeshes.Clone();
            copy.Appearances = (M3gAppearance[])Appearances.Clone();
            return copy;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            if (Vertices != null) list.Add(Vertices);
            for (int i = 0; i < Submeshes.Length; i++) if (Submeshes[i] != null) list.Add(Submeshes[i]);
            for (int i = 0; i < Appearances.Length; i++) if (Appearances[i] != null) list.Add(Appearances[i]);
        }
    }

    public sealed class M3gSkinnedMesh : M3gMesh
    {
        public M3gGroup Skeleton;
        public sealed class BoneWeight
        {
            public M3gNode Bone;
            public int Weight;
            public int FirstVertex;
            public int NumVertices;
            public M3gTransform BindPoseInv;
        }
        public readonly List<BoneWeight> Bones = new List<BoneWeight>();

        public M3gSkinnedMesh() : base("javax/microedition/m3g/SkinnedMesh") { }

        public void EnsureBindPoses()
        {
            for (int i = 0; i < Bones.Count; i++)
            {
                var bw = Bones[i];
                if (bw.BindPoseInv == null && bw.Bone != null)
                {
                    var t = new M3gTransform();
                    if (bw.Bone.GetTransformTo(this, t))
                    {
                        try { t.Invert(); } catch { t.SetIdentity(); }
                        bw.BindPoseInv = t;
                    }
                }
            }
        }

        public int GetBoneVertices(M3gNode bone, int[] indices, float[] weights)
        {
            int count = 0;
            for (int i = 0; i < Bones.Count; i++)
            {
                var bw = Bones[i];
                if (!ReferenceEquals(bw.Bone, bone)) continue;
                for (int k = 0; k < bw.NumVertices; k++)
                {
                    if (indices != null && count < indices.Length) indices[count] = bw.FirstVertex + k;
                    if (weights != null && count < weights.Length) weights[count] = bw.Weight;
                    count++;
                }
            }
            return count;
        }
    }

    public sealed class M3gMorphingMesh : M3gMesh
    {
        public M3gVertexBuffer[] Targets = new M3gVertexBuffer[0];
        public float[] Weights = new float[0];

        public M3gMorphingMesh() : base("javax/microedition/m3g/MorphingMesh") { }

        public override M3gObject3D Duplicate()
        {
            var copy = (M3gMorphingMesh)base.Duplicate();
            copy.Targets = (M3gVertexBuffer[])Targets.Clone();
            copy.Weights = (float[])Weights.Clone();
            return copy;
        }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            if (prop == M3g.ANIM_MORPH_WEIGHTS && val != null && Weights != null)
            {
                int n = Math.Min(val.Length, Weights.Length);
                for (int i = 0; i < n; i++) Weights[i] = val[i];
                return;
            }
            base.ApplyAnimatedProperty(prop, val, weight);
        }
    }

    public sealed class M3gSprite3D : M3gNode
    {
        public bool Scaled;
        public M3gImage2D Image;
        public M3gAppearance Appearance;
        public int CropX, CropY, CropW, CropH;

        public M3gSprite3D() : base("javax/microedition/m3g/Sprite3D") { }

        public override int Animate(int time)
        {
            int v = base.Animate(time);
            if (Appearance != null) v = Math.Min(v, Appearance.Animate(time));
            return v;
        }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            if (Image != null) { r = Image.Find(userId); if (r != null) return r; }
            if (Appearance != null) { r = Appearance.Find(userId); if (r != null) return r; }
            return null;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            if (Image != null) list.Add(Image);
            if (Appearance != null) list.Add(Appearance);
        }

        protected override void ApplyAnimatedProperty(int prop, float[] val, float weight)
        {
            if (prop == M3g.ANIM_CROP && val != null && val.Length >= 2)
            {
                CropX = (int)Math.Round(val[0]);
                CropY = (int)Math.Round(val[1]);
                if (val.Length >= 4) { CropW = (int)Math.Round(val[2]); CropH = (int)Math.Round(val[3]); }
                return;
            }
            base.ApplyAnimatedProperty(prop, val, weight);
        }
    }

    public sealed class M3gAnimationController : M3gObject3D
    {
        public int ActiveStart, ActiveEnd;
        public bool HasActiveInterval;
        public float Speed = 1f;
        public float Weight = 1f;
        public float RefSeqTime;
        public int RefWorldTime;

        public M3gAnimationController() : base("javax/microedition/m3g/AnimationController") { }

        public bool IsActive(int worldTime)
        {
            if (!HasActiveInterval) return true;
            return worldTime >= ActiveStart && worldTime < ActiveEnd;
        }

        public float GetPosition(int worldTime)
        {
            return RefSeqTime + Speed * (worldTime - RefWorldTime);
        }

        public void SetPosition(float seqTime, int worldTime)
        {
            RefSeqTime = seqTime;
            RefWorldTime = worldTime;
        }

        public void SetSpeed(float speed, int worldTime)
        {
            RefSeqTime = GetPosition(worldTime);
            RefWorldTime = worldTime;
            Speed = speed;
        }
    }

    public sealed class M3gKeyframeSequence : M3gObject3D
    {
        public readonly int KeyframeCount;
        public readonly int ComponentCount;
        public readonly int Interpolation;
        public int RepeatMode = M3g.KF_CONSTANT;
        public int Duration;
        public int ValidFirst, ValidLast;
        public readonly int[] Times;
        public readonly float[] Values;

        public M3gKeyframeSequence(int count, int comps, int interp) : base("javax/microedition/m3g/KeyframeSequence")
        {
            KeyframeCount = count; ComponentCount = comps; Interpolation = interp;
            Times = new int[count];
            Values = new float[count * comps];
            ValidFirst = 0; ValidLast = Math.Max(0, count - 1);
        }

        public void SetKeyframe(int idx, int time, float[] val)
        {
            if (idx < 0 || idx >= KeyframeCount) return;
            Times[idx] = time;
            if (val != null) Array.Copy(val, 0, Values, idx * ComponentCount, Math.Min(val.Length, ComponentCount));
        }

        public float[] Sample(float seqTime)
        {
            if (KeyframeCount == 0) return null;
            float t = seqTime;
            if (RepeatMode == M3g.KF_LOOP && Duration > 0)
            {
                t = t % Duration;
                if (t < 0) t += Duration;
            }
            int first = Math.Max(0, Math.Min(ValidFirst, KeyframeCount - 1));
            int last = Math.Max(first, Math.Min(ValidLast, KeyframeCount - 1));
            var res = new float[ComponentCount];
            if (t <= Times[first] || first == last)
            {
                Array.Copy(Values, first * ComponentCount, res, 0, ComponentCount);
                return res;
            }
            if (t >= Times[last])
            {
                Array.Copy(Values, last * ComponentCount, res, 0, ComponentCount);
                return res;
            }
            int k0 = first;
            while (k0 < last - 1 && Times[k0 + 1] <= t) k0++;
            int k1 = Math.Min(last, k0 + 1);
            if (Interpolation == M3g.KF_STEP || Times[k1] == Times[k0])
            {
                Array.Copy(Values, k0 * ComponentCount, res, 0, ComponentCount);
                return res;
            }
            float alpha = (t - Times[k0]) / (Times[k1] - Times[k0]);
            int o0 = k0 * ComponentCount, o1 = k1 * ComponentCount;
            if ((Interpolation == M3g.KF_SLERP || Interpolation == M3g.KF_SQUAD) && ComponentCount == 4)
            {
                float x0 = Values[o0], y0 = Values[o0 + 1], z0 = Values[o0 + 2], w0 = Values[o0 + 3];
                float x1 = Values[o1], y1 = Values[o1 + 1], z1 = Values[o1 + 2], w1 = Values[o1 + 3];
                float dot = x0 * x1 + y0 * y1 + z0 * z1 + w0 * w1;
                if (dot < 0f) { x1 = -x1; y1 = -y1; z1 = -z1; w1 = -w1; }
                float rx = x0 + (x1 - x0) * alpha;
                float ry = y0 + (y1 - y0) * alpha;
                float rz = z0 + (z1 - z0) * alpha;
                float rw = w0 + (w1 - w0) * alpha;
                float len = (float)Math.Sqrt(rx * rx + ry * ry + rz * rz + rw * rw);
                if (len > 1e-6f) { rx /= len; ry /= len; rz /= len; rw /= len; }
                res[0] = rx; res[1] = ry; res[2] = rz; res[3] = rw;
                return res;
            }
            if (Interpolation == M3g.KF_SPLINE)
            {
                int km1 = Math.Max(first, k0 - 1);
                int k2 = Math.Min(last, k1 + 1);
                int om1 = km1 * ComponentCount, o2 = k2 * ComponentCount;
                float u = alpha, u2 = u * u, u3 = u2 * u;
                for (int c = 0; c < ComponentCount; c++)
                {
                    float p0 = Values[om1 + c], p1 = Values[o0 + c], p2 = Values[o1 + c], p3 = Values[o2 + c];
                    res[c] = 0.5f * ((2f * p1) + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
                }
                return res;
            }
            for (int c = 0; c < ComponentCount; c++)
                res[c] = Values[o0 + c] + (Values[o1 + c] - Values[o0 + c]) * alpha;
            return res;
        }
    }

    public sealed class M3gAnimationTrack : M3gObject3D
    {
        public readonly M3gKeyframeSequence Sequence;
        public readonly int TargetProperty;
        public M3gAnimationController Controller;

        public M3gAnimationTrack(M3gKeyframeSequence seq, int prop) : base("javax/microedition/m3g/AnimationTrack")
        {
            Sequence = seq; TargetProperty = prop;
        }

        public override M3gObject3D Find(int userId)
        {
            var r = base.Find(userId);
            if (r != null) return r;
            if (Sequence != null) { r = Sequence.Find(userId); if (r != null) return r; }
            if (Controller != null) { r = Controller.Find(userId); if (r != null) return r; }
            return null;
        }

        protected override void CollectRefs(List<M3gObject3D> list)
        {
            base.CollectRefs(list);
            if (Sequence != null) list.Add(Sequence);
            if (Controller != null) list.Add(Controller);
        }
    }

    public sealed class M3gRayIntersection : JM3GObject
    {
        public M3gNode Intersected;
        public float Distance;
        public int SubmeshIndex;
        public float NormalX, NormalY, NormalZ = 1f;
        public float[] Ray = new float[6];

        public M3gRayIntersection() : base("javax/microedition/m3g/RayIntersection") { }
    }

    public sealed class M3gGraphics3D : JM3GObject
    {
        // Shares the frame lock: rendering writes the back buffer that Graphics draws and flushes use.
        public readonly object SyncRoot = FrameLock.Sync;
        public JGraphics BoundTarget;
        public object RawTarget;
        public int ViewportX, ViewportY, ViewportW, ViewportH;
        public bool HasViewport;
        public float DepthNear = 0f, DepthFar = 1f;
        public M3gCamera ActiveCamera;
        public readonly M3gTransform ActiveCameraTransform = new M3gTransform();
        public readonly List<M3gLight> Lights = new List<M3gLight>();
        public readonly List<M3gTransform> LightTransforms = new List<M3gTransform>();
        public float[] ZBuffer;
        public int ZWidth, ZHeight;

        public M3gGraphics3D() : base("javax/microedition/m3g/Graphics3D") { }
    }

    public static class M3g
    {
        public const string Prefix = "javax/microedition/m3g/";
        private static readonly M3gGraphics3D _graphics3D = new M3gGraphics3D();

        // JSR-184 Constants
        public const int ANIM_ALPHA = 256, ANIM_AMBIENT_COLOR = 257, ANIM_COLOR = 258, ANIM_CROP = 259;
        public const int ANIM_DENSITY = 260, ANIM_DIFFUSE_COLOR = 261, ANIM_EMISSIVE_COLOR = 262;
        public const int ANIM_FAR_DISTANCE = 263, ANIM_FIELD_OF_VIEW = 264, ANIM_INTENSITY = 265;
        public const int ANIM_MORPH_WEIGHTS = 266, ANIM_NEAR_DISTANCE = 267, ANIM_ORIENTATION = 268;
        public const int ANIM_PICKABILITY = 269, ANIM_SCALE = 270, ANIM_SHININESS = 271;
        public const int ANIM_SPECULAR_COLOR = 272, ANIM_SPOT_ANGLE = 273, ANIM_SPOT_EXPONENT = 274;
        public const int ANIM_TRANSLATION = 275, ANIM_VISIBILITY = 276;

        public const int BG_BORDER = 32, BG_REPEAT = 33;
        public const int CAMERA_GENERIC = 48, CAMERA_PARALLEL = 49, CAMERA_PERSPECTIVE = 50;
        public const int COMP_ALPHA = 64, COMP_ALPHA_ADD = 65, COMP_MODULATE = 66, COMP_MODULATE_X2 = 67, COMP_REPLACE = 68;
        public const int FOG_EXPONENTIAL = 80, FOG_LINEAR = 81;
        public const int G3D_ANTIALIAS = 2, G3D_DITHER = 4, G3D_TRUE_COLOR = 8, G3D_OVERWRITE = 16;
        public const int IMG_ALPHA = 96, IMG_LUMINANCE = 97, IMG_LUMINANCE_ALPHA = 98, IMG_RGB = 99, IMG_RGBA = 100;
        public const int KF_LINEAR = 176, KF_SLERP = 177, KF_SPLINE = 178, KF_SQUAD = 179, KF_STEP = 180;
        public const int KF_CONSTANT = 192, KF_LOOP = 193;
        public const int LIGHT_AMBIENT = 128, LIGHT_DIRECTIONAL = 129, LIGHT_OMNI = 130, LIGHT_SPOT = 131;
        public const int MAT_AMBIENT = 1024, MAT_DIFFUSE = 2048, MAT_EMISSIVE = 4096, MAT_SPECULAR = 8192;
        public const int NODE_NONE = 144, NODE_ORIGIN = 145, NODE_X_AXIS = 146, NODE_Y_AXIS = 147, NODE_Z_AXIS = 148;
        public const int POLY_CULL_BACK = 160, POLY_CULL_FRONT = 161, POLY_CULL_NONE = 162;
        public const int POLY_SHADE_FLAT = 164, POLY_SHADE_SMOOTH = 165;
        public const int POLY_WINDING_CCW = 168, POLY_WINDING_CW = 169;
        public const int TEX_FILTER_BASE_LEVEL = 208, TEX_FILTER_LINEAR = 209, TEX_FILTER_NEAREST = 210;
        public const int TEX_FUNC_ADD = 224, TEX_FUNC_BLEND = 225, TEX_FUNC_DECAL = 226, TEX_FUNC_MODULATE = 227, TEX_FUNC_REPLACE = 228;
        public const int TEX_WRAP_CLAMP = 240, TEX_WRAP_REPEAT = 241;

        private static readonly Dictionary<string, int> Constants = new Dictionary<string, int>
        {
            { "AnimationTrack.ALPHA", 256 }, { "AnimationTrack.AMBIENT_COLOR", 257 }, { "AnimationTrack.COLOR", 258 },
            { "AnimationTrack.CROP", 259 }, { "AnimationTrack.DENSITY", 260 }, { "AnimationTrack.DIFFUSE_COLOR", 261 },
            { "AnimationTrack.EMISSIVE_COLOR", 262 }, { "AnimationTrack.FAR_DISTANCE", 263 }, { "AnimationTrack.FIELD_OF_VIEW", 264 },
            { "AnimationTrack.INTENSITY", 265 }, { "AnimationTrack.MORPH_WEIGHTS", 266 }, { "AnimationTrack.NEAR_DISTANCE", 267 },
            { "AnimationTrack.ORIENTATION", 268 }, { "AnimationTrack.PICKABILITY", 269 }, { "AnimationTrack.SCALE", 270 },
            { "AnimationTrack.SHININESS", 271 }, { "AnimationTrack.SPECULAR_COLOR", 272 }, { "AnimationTrack.SPOT_ANGLE", 273 },
            { "AnimationTrack.SPOT_EXPONENT", 274 }, { "AnimationTrack.TRANSLATION", 275 }, { "AnimationTrack.VISIBILITY", 276 },
            { "Background.BORDER", 32 }, { "Background.REPEAT", 33 },
            { "Camera.GENERIC", 48 }, { "Camera.PARALLEL", 49 }, { "Camera.PERSPECTIVE", 50 },
            { "CompositingMode.ALPHA", 64 }, { "CompositingMode.ALPHA_ADD", 65 }, { "CompositingMode.MODULATE", 66 },
            { "CompositingMode.MODULATE_X2", 67 }, { "CompositingMode.REPLACE", 68 },
            { "Fog.EXPONENTIAL", 80 }, { "Fog.LINEAR", 81 },
            { "Graphics3D.ANTIALIAS", 2 }, { "Graphics3D.DITHER", 4 }, { "Graphics3D.TRUE_COLOR", 8 }, { "Graphics3D.OVERWRITE", 16 },
            { "Image2D.ALPHA", 96 }, { "Image2D.LUMINANCE", 97 }, { "Image2D.LUMINANCE_ALPHA", 98 },
            { "Image2D.RGB", 99 }, { "Image2D.RGBA", 100 },
            { "KeyframeSequence.LINEAR", 176 }, { "KeyframeSequence.SLERP", 177 }, { "KeyframeSequence.SPLINE", 178 },
            { "KeyframeSequence.SQUAD", 179 }, { "KeyframeSequence.STEP", 180 },
            { "KeyframeSequence.CONSTANT", 192 }, { "KeyframeSequence.LOOP", 193 },
            { "Light.AMBIENT", 128 }, { "Light.DIRECTIONAL", 129 }, { "Light.OMNI", 130 }, { "Light.SPOT", 131 },
            { "Material.AMBIENT", 1024 }, { "Material.DIFFUSE", 2048 }, { "Material.EMISSIVE", 4096 }, { "Material.SPECULAR", 8192 },
            { "Node.NONE", 144 }, { "Node.ORIGIN", 145 }, { "Node.X_AXIS", 146 }, { "Node.Y_AXIS", 147 }, { "Node.Z_AXIS", 148 },
            { "PolygonMode.CULL_BACK", 160 }, { "PolygonMode.CULL_FRONT", 161 }, { "PolygonMode.CULL_NONE", 162 },
            { "PolygonMode.SHADE_FLAT", 164 }, { "PolygonMode.SHADE_SMOOTH", 165 },
            { "PolygonMode.WINDING_CCW", 168 }, { "PolygonMode.WINDING_CW", 169 },
            { "Texture2D.FILTER_BASE_LEVEL", 208 }, { "Texture2D.FILTER_LINEAR", 209 }, { "Texture2D.FILTER_NEAREST", 210 },
            { "Texture2D.FUNC_ADD", 224 }, { "Texture2D.FUNC_BLEND", 225 }, { "Texture2D.FUNC_DECAL", 226 },
            { "Texture2D.FUNC_MODULATE", 227 }, { "Texture2D.FUNC_REPLACE", 228 },
            { "Texture2D.WRAP_CLAMP", 240 }, { "Texture2D.WRAP_REPEAT", 241 },
        };

        private static readonly Dictionary<string, string> ParentMap = new Dictionary<string, string>
        {
            { "javax/microedition/m3g/Object3D", "java/lang/Object" },
            { "javax/microedition/m3g/Transform", "java/lang/Object" },
            { "javax/microedition/m3g/RayIntersection", "java/lang/Object" },
            { "javax/microedition/m3g/Graphics3D", "java/lang/Object" },
            { "javax/microedition/m3g/Loader", "java/lang/Object" },
            { "javax/microedition/m3g/Transformable", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/Node", "javax/microedition/m3g/Transformable" },
            { "javax/microedition/m3g/Group", "javax/microedition/m3g/Node" },
            { "javax/microedition/m3g/World", "javax/microedition/m3g/Group" },
            { "javax/microedition/m3g/Camera", "javax/microedition/m3g/Node" },
            { "javax/microedition/m3g/Light", "javax/microedition/m3g/Node" },
            { "javax/microedition/m3g/Sprite3D", "javax/microedition/m3g/Node" },
            { "javax/microedition/m3g/Mesh", "javax/microedition/m3g/Node" },
            { "javax/microedition/m3g/SkinnedMesh", "javax/microedition/m3g/Mesh" },
            { "javax/microedition/m3g/MorphingMesh", "javax/microedition/m3g/Mesh" },
            { "javax/microedition/m3g/Texture2D", "javax/microedition/m3g/Transformable" },
            { "javax/microedition/m3g/Background", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/Image2D", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/Material", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/PolygonMode", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/CompositingMode", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/Fog", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/Appearance", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/VertexArray", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/VertexBuffer", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/IndexBuffer", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/TriangleStripArray", "javax/microedition/m3g/IndexBuffer" },
            { "javax/microedition/m3g/AnimationController", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/KeyframeSequence", "javax/microedition/m3g/Object3D" },
            { "javax/microedition/m3g/AnimationTrack", "javax/microedition/m3g/Object3D" },
        };

        public static bool IsM3g(string className)
        {
            return className != null && className.StartsWith(Prefix, StringComparison.Ordinal);
        }

        // True when JSR-184 class `className` is `target` or one of its supertypes.
        public static bool ClassIsA(string className, string target)
        {
            string cur = className;
            while (cur != null)
            {
                if (cur == target) return true;
                string next;
                if (!ParentMap.TryGetValue(cur, out next)) break;
                cur = next;
            }
            return false;
        }

        public static bool IsInstance(JM3GObject o, string targetClass)
        {
            if (o == null) return false;
            string cur = o.ClassName;
            while (cur != null)
            {
                if (cur == targetClass) return true;
                string next;
                if (!ParentMap.TryGetValue(cur, out next)) break;
                cur = next;
            }
            // Compatibility shim (Tank Battle): the game casts plain Mesh objects to SkinnedMesh.
            if (targetClass == "javax/microedition/m3g/SkinnedMesh" && o is M3gMesh && !(o is M3gSkinnedMesh))
            {
                Libraries.LogLine("[Shim] Mesh accepted as SkinnedMesh");
                return true;
            }
            return false;
        }

        public static object GetStatic(string owner, string name)
        {
            if (!IsM3g(owner)) return 0;
            string shortOwner = owner.Substring(Prefix.Length);
            int val;
            if (Constants.TryGetValue(shortOwner + "." + name, out val)) return val;
            return 0;
        }

        public static object New(string className, string desc = null, object[] args = null)
        {
            lock (FrameLock.Sync)
            {
                return NewCore(className, desc, args);
            }
        }

        private static object NewCore(string className, string desc, object[] args)
        {
            switch (className)
            {
                case "javax/microedition/m3g/Graphics3D": return _graphics3D;
                case "javax/microedition/m3g/Transform":
                    return (args != null && args.Length == 1 && Unwrap(args[0]) is M3gTransform)
                        ? new M3gTransform((M3gTransform)Unwrap(args[0])) : new M3gTransform();
                case "javax/microedition/m3g/Group": return new M3gGroup();
                case "javax/microedition/m3g/World": return new M3gWorld();
                case "javax/microedition/m3g/Camera": return new M3gCamera();
                case "javax/microedition/m3g/Light": return new M3gLight();
                case "javax/microedition/m3g/Background": return new M3gBackground();
                case "javax/microedition/m3g/Material": return new M3gMaterial();
                case "javax/microedition/m3g/PolygonMode": return new M3gPolygonMode();
                case "javax/microedition/m3g/CompositingMode": return new M3gCompositingMode();
                case "javax/microedition/m3g/Fog": return new M3gFog();
                case "javax/microedition/m3g/Appearance": return new M3gAppearance();
                case "javax/microedition/m3g/VertexBuffer": return new M3gVertexBuffer();
                case "javax/microedition/m3g/AnimationController": return new M3gAnimationController();
                case "javax/microedition/m3g/RayIntersection": return new M3gRayIntersection();
                case "javax/microedition/m3g/VertexArray":
                    return new M3gVertexArray(Vm.AsInt(args[0]), Vm.AsInt(args[1]), Vm.AsInt(args[2]));
                case "javax/microedition/m3g/TriangleStripArray":
                    if (desc == "(I[I)V") return new M3gTriangleStripArray(Vm.AsInt(args[0]), (int[])args[1]);
                    if (desc == "([I[I)V") return new M3gTriangleStripArray((int[])args[0], (int[])args[1]);
                    return new M3gTriangleStripArray();
                case "javax/microedition/m3g/Image2D":
                    if (desc == "(III)V") return new M3gImage2D(Vm.AsInt(args[0]), Vm.AsInt(args[1]), Vm.AsInt(args[2]));
                    if (desc == "(III[B)V") return new M3gImage2D(Vm.AsInt(args[0]), Vm.AsInt(args[1]), Vm.AsInt(args[2]), (byte[])args[3], null);
                    if (desc == "(III[B[B)V") return new M3gImage2D(Vm.AsInt(args[0]), Vm.AsInt(args[1]), Vm.AsInt(args[2]), (byte[])args[3], (byte[])args[4]);
                    if (desc == "(ILjava/lang/Object;)V") return new M3gImage2D(Vm.AsInt(args[0]), args[1] as MicroEmu.Lcdui.Image);
                    return new M3gImage2D(IMG_RGBA, 1, 1);
                case "javax/microedition/m3g/Texture2D":
                    return new M3gTexture2D(args != null && args.Length > 0 ? Unwrap(args[0]) as M3gImage2D : null);
                case "javax/microedition/m3g/Sprite3D":
                    return new M3gSprite3D
                    {
                        Scaled = args != null && args.Length > 0 && Vm.AsInt(args[0]) != 0,
                        Image = args != null && args.Length > 1 ? Unwrap(args[1]) as M3gImage2D : null,
                        Appearance = args != null && args.Length > 2 ? Unwrap(args[2]) as M3gAppearance : null,
                    };
                case "javax/microedition/m3g/Mesh":
                    return InitMesh(new M3gMesh(), desc, args);
                case "javax/microedition/m3g/SkinnedMesh":
                {
                    var sm = new M3gSkinnedMesh();
                    InitMesh(sm, desc, args);
                    if (args != null && args.Length >= 4) sm.Skeleton = Unwrap(args[3]) as M3gGroup;
                    return sm;
                }
                case "javax/microedition/m3g/MorphingMesh":
                {
                    var mm = new M3gMorphingMesh();
                    if (args != null && args.Length >= 4)
                    {
                        mm.Vertices = Unwrap(args[0]) as M3gVertexBuffer;
                        mm.Targets = ToArray<M3gVertexBuffer>(args[1]);
                        mm.Weights = new float[mm.Targets.Length];
                        if (args[2] is object[]) mm.Submeshes = ToArray<M3gIndexBuffer>(args[2]);
                        else if (Unwrap(args[2]) is M3gIndexBuffer) mm.Submeshes = new[] { (M3gIndexBuffer)Unwrap(args[2]) };
                        if (args[3] is object[]) mm.Appearances = ToArray<M3gAppearance>(args[3]);
                        else if (Unwrap(args[3]) is M3gAppearance) mm.Appearances = new[] { (M3gAppearance)Unwrap(args[3]) };
                    }
                    return mm;
                }
                case "javax/microedition/m3g/KeyframeSequence":
                    return new M3gKeyframeSequence(Vm.AsInt(args[0]), Vm.AsInt(args[1]), Vm.AsInt(args[2]));
                case "javax/microedition/m3g/AnimationTrack":
                    return new M3gAnimationTrack(Unwrap(args[0]) as M3gKeyframeSequence, Vm.AsInt(args[1]));
                default:
                    return new JM3GObject(className);
            }
        }

        private static M3gMesh InitMesh(M3gMesh m, string desc, object[] args)
        {
            if (args != null && args.Length >= 3)
            {
                m.Vertices = Unwrap(args[0]) as M3gVertexBuffer;
                if (args[1] is object[])
                {
                    m.Submeshes = ToArray<M3gIndexBuffer>(args[1]);
                    m.SubmeshRefs = (object[])((object[])args[1]).Clone();
                }
                else if (Unwrap(args[1]) is M3gIndexBuffer) m.Submeshes = new[] { (M3gIndexBuffer)Unwrap(args[1]) };
                if (args[2] is object[]) m.Appearances = ToArray<M3gAppearance>(args[2]);
                else if (Unwrap(args[2]) is M3gAppearance) m.Appearances = new[] { (M3gAppearance)Unwrap(args[2]) };
            }
            return m;
        }

        // An interpreted subclass of a JSR-184 class (e.g. Tank's bx extends TriangleStripArray) is a JObject
        // whose native peer is the Host; use the peer so typed conversions succeed.
        private static object Unwrap(object o)
        {
            var jo = o as JObject;
            return jo != null && jo.Host != null ? jo.Host : o;
        }

        private static T[] ToArray<T>(object arr) where T : class
        {
            var oa = arr as object[];
            if (oa == null) return new T[0];
            var res = new T[oa.Length];
            for (int i = 0; i < oa.Length; i++) res[i] = Unwrap(oa[i]) as T;
            return res;
        }

        public static object InvokeStatic(Vm vm, string owner, string name, string desc, object[] args)
        {
            if (owner == "javax/microedition/m3g/Graphics3D")
            {
                if (name == "getInstance") return _graphics3D;
                if (name == "getProperties") return GetProperties();
            }
            if (owner == "javax/microedition/m3g/Loader" && name == "load")
            {
                if (desc == "(Ljava/lang/String;)[Ljavax/microedition/m3g/Object3D;")
                    return M3gLoader.Load((string)args[0]);
                if (desc == "([BI)[Ljavax/microedition/m3g/Object3D;")
                    return M3gLoader.Load((byte[])args[0], Vm.AsInt(args[1]));
            }
            return DefaultReturn(desc);
        }

        private static JHashtable GetProperties()
        {
            var ht = new JHashtable();
            ht.Entries["supportAntialiasing"] = new JBoxed("Boolean", 0);
            ht.Entries["supportTrueColor"] = new JBoxed("Boolean", 1);
            ht.Entries["supportDithering"] = new JBoxed("Boolean", 0);
            ht.Entries["supportMipmapping"] = new JBoxed("Boolean", 0);
            ht.Entries["supportPerspectiveCorrection"] = new JBoxed("Boolean", 1);
            ht.Entries["supportLocalCameraLighting"] = new JBoxed("Boolean", 1);
            ht.Entries["maxLights"] = new JInteger(8);
            ht.Entries["maxViewportWidth"] = new JInteger(1024);
            ht.Entries["maxViewportHeight"] = new JInteger(1024);
            ht.Entries["maxViewportDimension"] = new JInteger(1024);
            ht.Entries["maxTextureDimension"] = new JInteger(1024);
            ht.Entries["maxSpriteCropDimension"] = new JInteger(1024);
            ht.Entries["numTextureUnits"] = new JInteger(4);
            return ht;
        }

        // Dual-core: the game thread edits the scene graph while the UI thread or another interpreted
        // thread may render it. Every M3G call runs under the one frame lock, so scene edits and
        // rendering never overlap. Re-entrant on the same thread (Graphics3D calls lock SyncRoot too).
        public static object InvokeVirtual(Vm vm, JM3GObject recv, string name, string desc, object[] args)
        {
            lock (FrameLock.Sync)
            {
                return InvokeVirtualCore(vm, recv, name, desc, args);
            }
        }

        private static object InvokeVirtualCore(Vm vm, JM3GObject recv, string name, string desc, object[] args)
        {
            if (recv == null) return DefaultReturn(desc);
            // java.lang.Object methods
            if (name == "toString" && desc == "()Ljava/lang/String;")
                return recv.ClassName.Replace('/', '.') + "@" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv).ToString("x");
            if (name == "hashCode" && desc == "()I")
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv);
            if (name == "equals" && desc == "(Ljava/lang/Object;)Z")
                return ReferenceEquals(recv, args[0]) ? 1 : 0;

            if (recv is M3gGraphics3D) return Graphics3DCall((M3gGraphics3D)recv, name, desc, args);
            if (recv is M3gTransform) return TransformCall((M3gTransform)recv, name, desc, args);
            if (recv is M3gRayIntersection) return RayCall((M3gRayIntersection)recv, name, desc, args);

            var obj3d = recv as M3gObject3D;
            if (obj3d == null) return DefaultReturn(desc);

            // Specific subclass dispatch first, falling back to base classes
            object r;
            if (recv is M3gWorld && TryWorldCall((M3gWorld)recv, name, desc, args, out r)) return r;
            if (recv is M3gGroup && TryGroupCall((M3gGroup)recv, name, desc, args, out r)) return r;
            if (recv is M3gCamera && TryCameraCall((M3gCamera)recv, name, desc, args, out r)) return r;
            if (recv is M3gLight && TryLightCall((M3gLight)recv, name, desc, args, out r)) return r;
            if (recv is M3gSkinnedMesh && TrySkinnedMeshCall((M3gSkinnedMesh)recv, name, desc, args, out r)) return r;
            if (recv is M3gMorphingMesh && TryMorphingMeshCall((M3gMorphingMesh)recv, name, desc, args, out r)) return r;
            if (recv is M3gMesh && TryMeshCall((M3gMesh)recv, name, desc, args, out r)) return r;
            if (recv is M3gSprite3D && TrySprite3DCall((M3gSprite3D)recv, name, desc, args, out r)) return r;
            if (recv is M3gNode && TryNodeCall((M3gNode)recv, name, desc, args, out r)) return r;
            if (recv is M3gTexture2D && TryTexture2DCall((M3gTexture2D)recv, name, desc, args, out r)) return r;
            if (recv is M3gTransformable && TryTransformableCall((M3gTransformable)recv, name, desc, args, out r)) return r;
            if (recv is M3gBackground && TryBackgroundCall((M3gBackground)recv, name, desc, args, out r)) return r;
            if (recv is M3gImage2D && TryImage2DCall((M3gImage2D)recv, name, desc, args, out r)) return r;
            if (recv is M3gMaterial && TryMaterialCall((M3gMaterial)recv, name, desc, args, out r)) return r;
            if (recv is M3gPolygonMode && TryPolygonModeCall((M3gPolygonMode)recv, name, desc, args, out r)) return r;
            if (recv is M3gCompositingMode && TryCompositingModeCall((M3gCompositingMode)recv, name, desc, args, out r)) return r;
            if (recv is M3gFog && TryFogCall((M3gFog)recv, name, desc, args, out r)) return r;
            if (recv is M3gAppearance && TryAppearanceCall((M3gAppearance)recv, name, desc, args, out r)) return r;
            if (recv is M3gVertexArray && TryVertexArrayCall((M3gVertexArray)recv, name, desc, args, out r)) return r;
            if (recv is M3gVertexBuffer && TryVertexBufferCall((M3gVertexBuffer)recv, name, desc, args, out r)) return r;
            if (recv is M3gIndexBuffer && TryIndexBufferCall((M3gIndexBuffer)recv, name, desc, args, out r)) return r;
            if (recv is M3gAnimationController && TryAnimControllerCall((M3gAnimationController)recv, name, desc, args, out r)) return r;
            if (recv is M3gKeyframeSequence && TryKeyframeSeqCall((M3gKeyframeSequence)recv, name, desc, args, out r)) return r;
            if (recv is M3gAnimationTrack && TryAnimTrackCall((M3gAnimationTrack)recv, name, desc, args, out r)) return r;

            if (TryObject3DCall(obj3d, name, desc, args, out r)) return r;
            LogUnhandled(recv.ClassName, name, desc);
            return DefaultReturn(desc);
        }

        private static readonly HashSet<string> _loggedUnhandled = new HashSet<string>();
        private static readonly object _unhandledLock = new object();
        private static int _loggedBindTarget;
        private static int _loggedSetViewport;
        private static int _loggedDepthRange;

        private static void LogUnhandled(string owner, string name, string desc)
        {
            string key = owner + "." + name + desc;
            lock (_unhandledLock)
            {
                if (_loggedUnhandled.Count < 128 && _loggedUnhandled.Add(key))
                    Vm.Log("[M3G] unimpl: " + key);
            }
        }

        private static object Graphics3DCall(M3gGraphics3D g3d, string name, string desc, object[] args)
        {
            lock (g3d.SyncRoot)
            {
                switch (name)
                {
                    case "bindTarget":
                        if (args != null && args.Length > 0)
                        {
                            g3d.RawTarget = args[0];
                            g3d.BoundTarget = args[0] as JGraphics;
                            if (System.Threading.Interlocked.CompareExchange(ref _loggedBindTarget, 1, 0) == 0)
                                Vm.Log("[M3G] bindTarget: type=" + (args[0] != null ? args[0].GetType().Name : "null") + " ok=" + (g3d.BoundTarget != null));
                        }
                        return null;
                    case "releaseTarget":
                        g3d.BoundTarget = null;
                        g3d.RawTarget = null;
                        return null;
                    case "getTarget": return g3d.RawTarget;
                    case "setViewport":
                        g3d.ViewportX = Vm.AsInt(args[0]);
                        g3d.ViewportY = Vm.AsInt(args[1]);
                        g3d.ViewportW = Vm.AsInt(args[2]);
                        g3d.ViewportH = Vm.AsInt(args[3]);
                        g3d.HasViewport = true;
                        if (System.Threading.Interlocked.CompareExchange(ref _loggedSetViewport, 1, 0) == 0)
                            Vm.Log("[M3G] setViewport: " + g3d.ViewportX + "," + g3d.ViewportY + "," + g3d.ViewportW + "x" + g3d.ViewportH);
                        return null;
                    case "getViewportX": return g3d.HasViewport ? g3d.ViewportX : 0;
                    case "getViewportY": return g3d.HasViewport ? g3d.ViewportY : 0;
                    case "getViewportWidth": return g3d.HasViewport ? g3d.ViewportW : Displayable.ScreenWidth;
                    case "getViewportHeight": return g3d.HasViewport ? g3d.ViewportH : Displayable.ScreenHeight;
                    case "setDepthRange":
                        g3d.DepthNear = Vm.AsFloat(args[0]);
                        g3d.DepthFar = Vm.AsFloat(args[1]);
                        if (System.Threading.Interlocked.CompareExchange(ref _loggedDepthRange, 1, 0) == 0)
                            Vm.Log("[M3G] setDepthRange: " + g3d.DepthNear + ".." + g3d.DepthFar);
                        return null;
                    case "getDepthRangeNear": return g3d.DepthNear;
                    case "getDepthRangeFar": return g3d.DepthFar;
                    case "isDepthBufferEnabled": return 1;
                    case "getHints": return 0;
                    case "setCamera":
                        g3d.ActiveCamera = Unwrap(args[0]) as M3gCamera;
                        if (Unwrap(args[1]) is M3gTransform) g3d.ActiveCameraTransform.Set((M3gTransform)Unwrap(args[1]));
                        else g3d.ActiveCameraTransform.SetIdentity();
                        return null;
                    case "getCamera":
                        if (args != null && args.Length > 0 && Unwrap(args[0]) is M3gTransform)
                            ((M3gTransform)Unwrap(args[0])).Set(g3d.ActiveCameraTransform);
                        return g3d.ActiveCamera;
                    case "resetLights":
                        g3d.Lights.Clear(); g3d.LightTransforms.Clear();
                        return null;
                    case "addLight":
                    {
                        int idx = g3d.Lights.Count;
                        g3d.Lights.Add(Unwrap(args[0]) as M3gLight);
                        g3d.LightTransforms.Add(Unwrap(args[1]) is M3gTransform ? new M3gTransform((M3gTransform)Unwrap(args[1])) : new M3gTransform());
                        return idx;
                    }
                    case "setLight":
                    {
                        int idx = Vm.AsInt(args[0]);
                        if (idx >= 0 && idx < g3d.Lights.Count)
                        {
                            g3d.Lights[idx] = Unwrap(args[1]) as M3gLight;
                            g3d.LightTransforms[idx] = Unwrap(args[2]) is M3gTransform ? new M3gTransform((M3gTransform)Unwrap(args[2])) : new M3gTransform();
                        }
                        return null;
                    }
                    case "getLightCount": return g3d.Lights.Count;
                    case "getLight":
                    {
                        int idx = Vm.AsInt(args[0]);
                        if (idx < 0 || idx >= g3d.Lights.Count) return null;
                        if (args.Length > 1 && Unwrap(args[1]) is M3gTransform) ((M3gTransform)Unwrap(args[1])).Set(g3d.LightTransforms[idx]);
                        return g3d.Lights[idx];
                    }
                    case "clear":
                        M3gRasterizer.Clear(g3d, args != null && args.Length > 0 ? Unwrap(args[0]) as M3gBackground : null);
                        return null;
                    case "render":
                        if (desc == "(Ljavax/microedition/m3g/World;)V")
                            M3gRasterizer.RenderWorld(g3d, Unwrap(args[0]) as M3gWorld);
                        else if (desc == "(Ljavax/microedition/m3g/Node;Ljavax/microedition/m3g/Transform;)V")
                            M3gRasterizer.RenderNode(g3d, Unwrap(args[0]) as M3gNode, Unwrap(args[1]) as M3gTransform);
                        else if (desc == "(Ljavax/microedition/m3g/VertexBuffer;Ljavax/microedition/m3g/IndexBuffer;Ljavax/microedition/m3g/Appearance;Ljavax/microedition/m3g/Transform;)V")
                            M3gRasterizer.RenderMesh(g3d, Unwrap(args[0]) as M3gVertexBuffer, Unwrap(args[1]) as M3gIndexBuffer, Unwrap(args[2]) as M3gAppearance, Unwrap(args[3]) as M3gTransform, -1);
                        else if (desc == "(Ljavax/microedition/m3g/VertexBuffer;Ljavax/microedition/m3g/IndexBuffer;Ljavax/microedition/m3g/Appearance;Ljavax/microedition/m3g/Transform;I)V")
                            M3gRasterizer.RenderMesh(g3d, Unwrap(args[0]) as M3gVertexBuffer, Unwrap(args[1]) as M3gIndexBuffer, Unwrap(args[2]) as M3gAppearance, Unwrap(args[3]) as M3gTransform, Vm.AsInt(args[4]));
                        else
                            LogUnhandled("Graphics3D", name, desc);
                        return null;
                }
                LogUnhandled("Graphics3D", name, desc);
                return DefaultReturn(desc);
            }
        }

        private static object TransformCall(M3gTransform t, string name, string desc, object[] args)
        {
            switch (name)
            {
                case "setIdentity": t.SetIdentity(); return null;
                case "set":
                    if (args[0] is float[]) t.Set((float[])args[0]);
                    else if (Unwrap(args[0]) is M3gTransform) t.Set((M3gTransform)Unwrap(args[0]));
                    return null;
                case "get": t.Get((float[])args[0]); return null;
                case "invert": t.Invert(); return null;
                case "transpose": t.Transpose(); return null;
                case "postMultiply": t.PostMultiply((M3gTransform)Unwrap(args[0])); return null;
                case "postTranslate": t.PostTranslate(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2])); return null;
                case "postScale": t.PostScale(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2])); return null;
                case "postRotate": t.PostRotate(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]), Vm.AsFloat(args[3])); return null;
                case "postRotateQuat": t.PostRotateQuat(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]), Vm.AsFloat(args[3])); return null;
                case "transform":
                    if (desc == "([F)V") t.TransformVectors((float[])args[0]);
                    else if (desc == "(Ljavax/microedition/m3g/VertexArray;[FZ)V")
                        t.TransformVertexArray(Unwrap(args[0]) as M3gVertexArray, (float[])args[1], Vm.AsInt(args[2]) != 0);
                    else
                        LogUnhandled("Transform", name, desc);
                    return null;
            }
            LogUnhandled("Transform", name, desc);
            return DefaultReturn(desc);
        }

        private static object RayCall(M3gRayIntersection ri, string name, string desc, object[] args)
        {
            switch (name)
            {
                case "getIntersected": return ri.Intersected;
                case "getDistance": return ri.Distance;
                case "getSubmeshIndex": return ri.SubmeshIndex;
                case "getNormalX": return ri.NormalX;
                case "getNormalY": return ri.NormalY;
                case "getNormalZ": return ri.NormalZ;
                case "getRay": Array.Copy(ri.Ray, (float[])args[0], 6); return null;
            }
            LogUnhandled("RayIntersection", name, desc);
            return DefaultReturn(desc);
        }

        private static bool TryObject3DCall(M3gObject3D o, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "animate": res = o.Animate(Vm.AsInt(args[0])); return true;
                case "find": res = o.Find(Vm.AsInt(args[0])); return true;
                case "duplicate": res = o.Duplicate(); return true;
                case "getReferences": res = o.GetReferences(args[0] as object[]); return true;
                case "setUserID": o.UserId = Vm.AsInt(args[0]); return true;
                case "getUserID": res = o.UserId; return true;
                case "setUserObject": o.UserObject = args[0]; return true;
                case "getUserObject": res = o.UserObject; return true;
                case "addAnimationTrack": if (Unwrap(args[0]) is M3gAnimationTrack) o.AnimationTracks.Add((M3gAnimationTrack)Unwrap(args[0])); return true;
                case "removeAnimationTrack": o.AnimationTracks.Remove(Unwrap(args[0]) as M3gAnimationTrack); return true;
                case "getAnimationTrackCount": res = o.AnimationTracks.Count; return true;
                case "getAnimationTrack": res = o.AnimationTracks[Vm.AsInt(args[0])]; return true;
            }
            return false;
        }

        private static bool TryTransformableCall(M3gTransformable t, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setTranslation": t.Tx = Vm.AsFloat(args[0]); t.Ty = Vm.AsFloat(args[1]); t.Tz = Vm.AsFloat(args[2]); return true;
                case "translate": t.Tx += Vm.AsFloat(args[0]); t.Ty += Vm.AsFloat(args[1]); t.Tz += Vm.AsFloat(args[2]); return true;
                case "getTranslation": { var a = (float[])args[0]; a[0] = t.Tx; a[1] = t.Ty; a[2] = t.Tz; return true; }
                case "setScale": t.Sx = Vm.AsFloat(args[0]); t.Sy = Vm.AsFloat(args[1]); t.Sz = Vm.AsFloat(args[2]); return true;
                case "scale": t.Sx *= Vm.AsFloat(args[0]); t.Sy *= Vm.AsFloat(args[1]); t.Sz *= Vm.AsFloat(args[2]); return true;
                case "getScale": { var a = (float[])args[0]; a[0] = t.Sx; a[1] = t.Sy; a[2] = t.Sz; return true; }
                case "setOrientation": t.SetOrientation(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]), Vm.AsFloat(args[3])); return true;
                case "postRotate": t.PostRotate(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]), Vm.AsFloat(args[3])); return true;
                case "preRotate": t.PreRotate(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]), Vm.AsFloat(args[3])); return true;
                case "getOrientation": t.GetOrientation((float[])args[0]); return true;
                case "setTransform": t.ExtraTransform = Unwrap(args[0]) is M3gTransform ? new M3gTransform((M3gTransform)Unwrap(args[0])) : null; return true;
                case "getTransform":
                    if (t.ExtraTransform != null) ((M3gTransform)Unwrap(args[0])).Set(t.ExtraTransform);
                    else ((M3gTransform)Unwrap(args[0])).SetIdentity();
                    return true;
                case "getCompositeTransform": t.GetCompositeTransform((M3gTransform)Unwrap(args[0])); return true;
            }
            return false;
        }

        private static bool TryNodeCall(M3gNode n, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "getParent": res = n.Parent; return true;
                case "setRenderingEnable": n.RenderingEnabled = Vm.AsInt(args[0]) != 0; return true;
                case "isRenderingEnabled": res = n.RenderingEnabled ? 1 : 0; return true;
                case "setPickingEnable": n.PickingEnabled = Vm.AsInt(args[0]) != 0; return true;
                case "isPickingEnabled": res = n.PickingEnabled ? 1 : 0; return true;
                case "setAlphaFactor": n.AlphaFactor = Vm.AsFloat(args[0]); return true;
                case "getAlphaFactor": res = n.AlphaFactor; return true;
                case "setScope": n.Scope = Vm.AsInt(args[0]); return true;
                case "getScope": res = n.Scope; return true;
                case "getTransformTo": res = n.GetTransformTo(Unwrap(args[0]) as M3gNode, Unwrap(args[1]) as M3gTransform) ? 1 : 0; return true;
                case "setAlignment":
                    n.ZRef = Unwrap(args[0]) as M3gNode; n.ZTarget = Vm.AsInt(args[1]);
                    n.YRef = Unwrap(args[2]) as M3gNode; n.YTarget = Vm.AsInt(args[3]);
                    return true;
                case "align":
                    n.Align(args != null && args.Length > 0 ? Unwrap(args[0]) as M3gNode : null);
                    return true;
                case "getAlignmentReference": res = Vm.AsInt(args[0]) == NODE_Z_AXIS ? n.ZRef : n.YRef; return true;
                case "getAlignmentTarget": res = Vm.AsInt(args[0]) == NODE_Z_AXIS ? n.ZTarget : n.YTarget; return true;
            }
            return false;
        }

        private static bool TryGroupCall(M3gGroup g, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "addChild":
                {
                    // Keep the object the game passed (may be an interpreted subclass) for getChild.
                    var childPeer = Unwrap(args[0]) as M3gNode;
                    if (childPeer != null) g.ChildRefs[childPeer] = args[0];
                    g.AddChild(childPeer);
                    return true;
                }
                case "removeChild": g.RemoveChild(Unwrap(args[0]) as M3gNode); return true;
                case "getChildCount": res = g.Children.Count; return true;
                case "getChild":
                {
                    var childAt = g.Children[Vm.AsInt(args[0])];
                    object originalChild;
                    res = g.ChildRefs.TryGetValue(childAt, out originalChild) ? originalChild : childAt;
                    return true;
                }
                case "pick":
                    if (args != null && args.Length == 5)
                    {
                        res = PickCamera(g, Vm.AsInt(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]),
                            Unwrap(args[3]) as M3gCamera, Unwrap(args[4]) as M3gRayIntersection) ? 1 : 0;
                    }
                    else if (args != null && args.Length == 8)
                    {
                        res = PickRay(g, Vm.AsInt(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]), Vm.AsFloat(args[3]),
                            Vm.AsFloat(args[4]), Vm.AsFloat(args[5]), Vm.AsFloat(args[6]), Unwrap(args[7]) as M3gRayIntersection) ? 1 : 0;
                    }
                    else res = 0;
                    return true;
            }
            return false;
        }

        private static bool PickCamera(M3gGroup root, int scope, float x, float y, M3gCamera cam, M3gRayIntersection ri)
        {
            if (cam == null) return false;
            var camToGroup = new M3gTransform();
            if (!cam.GetTransformTo(root, camToGroup)) return false;
            var invProj = new M3gTransform(cam.GenericMatrix);
            try { invProj.Invert(); } catch { return false; }
            float ndcX = x * 2f - 1f;
            float ndcY = 1f - y * 2f;
            var pNear = new float[] { ndcX, ndcY, -1f, 1f };
            var pFar = new float[] { ndcX, ndcY, 1f, 1f };
            invProj.TransformVectors(pNear);
            invProj.TransformVectors(pFar);
            if (Math.Abs(pNear[3]) > 1e-6f) { pNear[0] /= pNear[3]; pNear[1] /= pNear[3]; pNear[2] /= pNear[3]; pNear[3] = 1f; }
            if (Math.Abs(pFar[3]) > 1e-6f) { pFar[0] /= pFar[3]; pFar[1] /= pFar[3]; pFar[2] /= pFar[3]; pFar[3] = 1f; }
            camToGroup.TransformVectors(pNear);
            camToGroup.TransformVectors(pFar);
            return PickRay(root, scope, pNear[0], pNear[1], pNear[2],
                pFar[0] - pNear[0], pFar[1] - pNear[1], pFar[2] - pNear[2], ri);
        }

        private static bool PickRay(M3gGroup root, int scope, float ox, float oy, float oz, float dx, float dy, float dz, M3gRayIntersection ri)
        {
            float dlen = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (dlen < 1e-8f) return false;
            float bestT = float.PositiveInfinity;
            M3gNode bestNode = null;
            int bestSub = 0;
            float bestNx = 0f, bestNy = 0f, bestNz = 1f;

            var identity = new M3gTransform();
            for (int i = 0; i < root.Children.Count; i++)
                PickTraverse(root.Children[i], identity, scope, ox, oy, oz, dx, dy, dz,
                    ref bestT, ref bestNode, ref bestSub, ref bestNx, ref bestNy, ref bestNz);

            if (bestNode == null) return false;
            if (ri != null)
            {
                ri.Intersected = bestNode;
                ri.Distance = bestT;
                ri.SubmeshIndex = bestSub;
                ri.NormalX = bestNx; ri.NormalY = bestNy; ri.NormalZ = bestNz;
                ri.Ray[0] = ox; ri.Ray[1] = oy; ri.Ray[2] = oz;
                ri.Ray[3] = dx; ri.Ray[4] = dy; ri.Ray[5] = dz;
            }
            return true;
        }

        private static void PickTraverse(M3gNode node, M3gTransform parentT, int scope,
            float ox, float oy, float oz, float dx, float dy, float dz,
            ref float bestT, ref M3gNode bestNode, ref int bestSub, ref float bestNx, ref float bestNy, ref float bestNz)
        {
            if (node == null || !node.PickingEnabled) return;
            var local = new M3gTransform();
            node.GetCompositeTransform(local);
            var worldT = new M3gTransform(parentT);
            worldT.PostMultiply(local);

            var mesh = node as M3gMesh;
            if (mesh != null && (node.Scope & scope) != 0 && mesh.Vertices != null && mesh.Vertices.Positions != null)
            {
                var invT = new M3gTransform(worldT);
                bool ok = true;
                try { invT.Invert(); } catch { ok = false; }
                if (ok)
                {
                    float[] ro = new float[] { ox, oy, oz, 1f };
                    float[] rd = new float[] { dx, dy, dz, 0f };
                    invT.TransformVectors(ro);
                    invT.TransformVectors(rd);
                    var pos = mesh.Vertices.Positions;
                    float ps = mesh.Vertices.PosScale;
                    float[] pb = mesh.Vertices.PosBias;
                    for (int s = 0; s < mesh.Submeshes.Length; s++)
                    {
                        var ib = mesh.Submeshes[s];
                        if (ib == null || ib.Indices == null || ib.StripLengths == null) continue;
                        int off = 0;
                        for (int st = 0; st < ib.StripLengths.Length; st++)
                        {
                            int slen = ib.StripLengths[st];
                            for (int k = 0; k + 2 < slen && off + k + 2 < ib.Indices.Length; k++)
                            {
                                int i0 = ib.Indices[off + k];
                                int i1 = ib.Indices[off + k + 1];
                                int i2 = ib.Indices[off + k + 2];
                                if ((k & 1) != 0) { int tmp = i1; i1 = i2; i2 = tmp; }
                                if (i0 == i1 || i1 == i2 || i0 == i2) continue;
                                float ax = pos.GetFloat(i0, 0) * ps + pb[0], ay = pos.GetFloat(i0, 1) * ps + pb[1], az = pos.GetFloat(i0, 2) * ps + pb[2];
                                float bx = pos.GetFloat(i1, 0) * ps + pb[0], by = pos.GetFloat(i1, 1) * ps + pb[1], bz = pos.GetFloat(i1, 2) * ps + pb[2];
                                float cx = pos.GetFloat(i2, 0) * ps + pb[0], cy = pos.GetFloat(i2, 1) * ps + pb[1], cz = pos.GetFloat(i2, 2) * ps + pb[2];
                                float t, nx, ny, nz;
                                if (RayTri(ro[0], ro[1], ro[2], rd[0], rd[1], rd[2], ax, ay, az, bx, by, bz, cx, cy, cz, out t, out nx, out ny, out nz) && t < bestT)
                                {
                                    bestT = t;
                                    bestNode = mesh;
                                    bestSub = s;
                                    float[] wn = new float[] { nx, ny, nz, 0f };
                                    worldT.TransformVectors(wn);
                                    float nlen = (float)Math.Sqrt(wn[0] * wn[0] + wn[1] * wn[1] + wn[2] * wn[2]);
                                    if (nlen > 1e-6f) { bestNx = wn[0] / nlen; bestNy = wn[1] / nlen; bestNz = wn[2] / nlen; }
                                }
                            }
                            off += slen;
                        }
                    }
                }
            }

            var grp = node as M3gGroup;
            if (grp != null)
            {
                for (int i = 0; i < grp.Children.Count; i++)
                    PickTraverse(grp.Children[i], worldT, scope, ox, oy, oz, dx, dy, dz,
                        ref bestT, ref bestNode, ref bestSub, ref bestNx, ref bestNy, ref bestNz);
            }
        }

        private static bool RayTri(float ox, float oy, float oz, float dx, float dy, float dz,
            float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz,
            out float t, out float nx, out float ny, out float nz)
        {
            t = 0f; nx = 0f; ny = 0f; nz = 1f;
            float e1x = bx - ax, e1y = by - ay, e1z = bz - az;
            float e2x = cx - ax, e2y = cy - ay, e2z = cz - az;
            float px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x;
            float det = e1x * px + e1y * py + e1z * pz;
            if (Math.Abs(det) < 1e-7f) return false;
            float invDet = 1f / det;
            float tx = ox - ax, ty = oy - ay, tz = oz - az;
            float u = (tx * px + ty * py + tz * pz) * invDet;
            if (u < 0f || u > 1f) return false;
            float qx = ty * e1z - tz * e1y, qy = tz * e1x - tx * e1z, qz = tx * e1y - ty * e1x;
            float v = (dx * qx + dy * qy + dz * qz) * invDet;
            if (v < 0f || u + v > 1f) return false;
            float dist = (e2x * qx + e2y * qy + e2z * qz) * invDet;
            if (dist < 0f) return false;
            t = dist;
            nx = e1y * e2z - e1z * e2y;
            ny = e1z * e2x - e1x * e2z;
            nz = e1x * e2y - e1y * e2x;
            return true;
        }

        private static bool TryWorldCall(M3gWorld w, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setActiveCamera": w.ActiveCamera = Unwrap(args[0]) as M3gCamera; return true;
                case "getActiveCamera": res = w.ActiveCamera; return true;
                case "setBackground": w.Background = Unwrap(args[0]) as M3gBackground; return true;
                case "getBackground": res = w.Background; return true;
            }
            return false;
        }

        private static bool TryCameraCall(M3gCamera c, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setPerspective": c.SetPerspective(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]), Vm.AsFloat(args[3])); return true;
                case "setParallel": c.SetParallel(Vm.AsFloat(args[0]), Vm.AsFloat(args[1]), Vm.AsFloat(args[2]), Vm.AsFloat(args[3])); return true;
                case "setGeneric": c.ProjectionType = CAMERA_GENERIC; c.GenericMatrix.Set(Unwrap(args[0]) as M3gTransform); return true;
                case "getProjection":
                    if (Unwrap(args[0]) is M3gTransform) ((M3gTransform)Unwrap(args[0])).Set(c.GenericMatrix);
                    else if (args[0] is float[])
                    {
                        var p = (float[])args[0];
                        if (p.Length >= 4) { p[0] = c.Fovy; p[1] = c.AspectRatio; p[2] = c.Near; p[3] = c.Far; }
                    }
                    res = c.ProjectionType;
                    return true;
            }
            return false;
        }

        private static bool TryLightCall(M3gLight l, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setMode": l.Mode = Vm.AsInt(args[0]); return true;
                case "getMode": res = l.Mode; return true;
                case "setColor": l.Color = Vm.AsInt(args[0]); return true;
                case "getColor": res = l.Color; return true;
                case "setIntensity": l.Intensity = Vm.AsFloat(args[0]); return true;
                case "getIntensity": res = l.Intensity; return true;
                case "setAttenuation": l.ConstAtten = Vm.AsFloat(args[0]); l.LinearAtten = Vm.AsFloat(args[1]); l.QuadAtten = Vm.AsFloat(args[2]); return true;
                case "getConstantAttenuation": res = l.ConstAtten; return true;
                case "getLinearAttenuation": res = l.LinearAtten; return true;
                case "getQuadraticAttenuation": res = l.QuadAtten; return true;
                case "setSpotAngle": l.SpotAngle = Vm.AsFloat(args[0]); return true;
                case "getSpotAngle": res = l.SpotAngle; return true;
                case "setSpotExponent": l.SpotExponent = Vm.AsFloat(args[0]); return true;
                case "getSpotExponent": res = l.SpotExponent; return true;
            }
            return false;
        }

        private static bool TryMeshCall(M3gMesh m, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "getVertexBuffer": res = m.Vertices; return true;
                // Compatibility shim (Tank Battle): a plain Mesh has no skeleton, so return an empty one (no bones).
                case "getSkeleton": res = new M3gGroup(); Libraries.LogLine("[Shim] Mesh.getSkeleton -> empty Group"); return true;
                case "getSubmeshCount": res = m.Submeshes.Length; return true;
                case "getIndexBuffer":
                {
                    int si = Vm.AsInt(args[0]);
                    res = m.SubmeshRefs != null && m.SubmeshRefs[si] != null ? m.SubmeshRefs[si] : m.Submeshes[si];
                    return true;
                }
                case "getAppearance": res = m.Appearances[Vm.AsInt(args[0])]; return true;
                case "setAppearance": m.Appearances[Vm.AsInt(args[0])] = Unwrap(args[1]) as M3gAppearance; return true;
            }
            return false;
        }

        private static bool TrySkinnedMeshCall(M3gSkinnedMesh sm, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "getSkeleton": res = sm.Skeleton; return true;
                case "addTransform":
                {
                    var bone = Unwrap(args[0]) as M3gNode;
                    M3gTransform bindInv = null;
                    if (bone != null)
                    {
                        var bt = new M3gTransform();
                        if (bone.GetTransformTo(sm, bt))
                        {
                            try { bt.Invert(); bindInv = bt; } catch { }
                        }
                    }
                    sm.Bones.Add(new M3gSkinnedMesh.BoneWeight
                    {
                        Bone = bone,
                        Weight = Vm.AsInt(args[1]),
                        FirstVertex = Vm.AsInt(args[2]),
                        NumVertices = Vm.AsInt(args[3]),
                        BindPoseInv = bindInv,
                    });
                    return true;
                }
                case "getBoneTransform":
                    if (Unwrap(args[0]) is M3gNode && Unwrap(args[1]) is M3gTransform)
                        ((M3gNode)Unwrap(args[0])).GetTransformTo(sm, (M3gTransform)Unwrap(args[1]));
                    return true;
                case "getBoneVertices":
                    res = sm.GetBoneVertices(Unwrap(args[0]) as M3gNode, args[1] as int[], args[2] as float[]);
                    return true;
            }
            return false;
        }

        private static bool TryMorphingMeshCall(M3gMorphingMesh mm, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "getMorphTargetCount": res = mm.Targets.Length; return true;
                case "getMorphTarget": res = mm.Targets[Vm.AsInt(args[0])]; return true;
                case "setWeights": { var w = (float[])args[0]; Array.Copy(w, mm.Weights, Math.Min(w.Length, mm.Weights.Length)); return true; }
                case "getWeights": { var w = (float[])args[0]; Array.Copy(mm.Weights, w, Math.Min(w.Length, mm.Weights.Length)); return true; }
            }
            return false;
        }

        private static bool TrySprite3DCall(M3gSprite3D s, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "isScaled": res = s.Scaled ? 1 : 0; return true;
                case "setImage": s.Image = Unwrap(args[0]) as M3gImage2D; return true;
                case "getImage": res = s.Image; return true;
                case "setAppearance": s.Appearance = Unwrap(args[0]) as M3gAppearance; return true;
                case "getAppearance": res = s.Appearance; return true;
                case "setCrop": s.CropX = Vm.AsInt(args[0]); s.CropY = Vm.AsInt(args[1]); s.CropW = Vm.AsInt(args[2]); s.CropH = Vm.AsInt(args[3]); return true;
                case "getCropX": res = s.CropX; return true;
                case "getCropY": res = s.CropY; return true;
                case "getCropWidth": res = s.CropW; return true;
                case "getCropHeight": res = s.CropH; return true;
            }
            return false;
        }

        private static bool TryTexture2DCall(M3gTexture2D t, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setImage": t.Image = Unwrap(args[0]) as M3gImage2D; return true;
                case "getImage": res = t.Image; return true;
                case "setFiltering": t.LevelFilter = Vm.AsInt(args[0]); t.ImageFilter = Vm.AsInt(args[1]); return true;
                case "getLevelFilter": res = t.LevelFilter; return true;
                case "getImageFilter": res = t.ImageFilter; return true;
                case "setWrapping": t.WrapS = Vm.AsInt(args[0]); t.WrapT = Vm.AsInt(args[1]); return true;
                case "getWrappingS": res = t.WrapS; return true;
                case "getWrappingT": res = t.WrapT; return true;
                case "setBlending": t.Blending = Vm.AsInt(args[0]); return true;
                case "getBlending": res = t.Blending; return true;
                case "setBlendColor": t.BlendColor = Vm.AsInt(args[0]); return true;
                case "getBlendColor": res = t.BlendColor; return true;
            }
            return false;
        }

        private static bool TryBackgroundCall(M3gBackground b, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setColor": b.Color = Vm.AsInt(args[0]); return true;
                case "getColor": res = b.Color; return true;
                case "setColorClearEnable": b.ColorClearEnable = Vm.AsInt(args[0]) != 0; return true;
                case "isColorClearEnabled": res = b.ColorClearEnable ? 1 : 0; return true;
                case "setDepthClearEnable": b.DepthClearEnable = Vm.AsInt(args[0]) != 0; return true;
                case "isDepthClearEnabled": res = b.DepthClearEnable ? 1 : 0; return true;
                case "setImage": b.Image = Unwrap(args[0]) as M3gImage2D; return true;
                case "getImage": res = b.Image; return true;
                case "setImageMode": b.ModeX = Vm.AsInt(args[0]); b.ModeY = Vm.AsInt(args[1]); return true;
                case "getImageModeX": res = b.ModeX; return true;
                case "getImageModeY": res = b.ModeY; return true;
                case "setCrop": b.CropX = Vm.AsInt(args[0]); b.CropY = Vm.AsInt(args[1]); b.CropW = Vm.AsInt(args[2]); b.CropH = Vm.AsInt(args[3]); return true;
                case "getCropX": res = b.CropX; return true;
                case "getCropY": res = b.CropY; return true;
                case "getCropWidth": res = b.CropW; return true;
                case "getCropHeight": res = b.CropH; return true;
            }
            return false;
        }

        private static bool TryImage2DCall(M3gImage2D img, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "set": img.SetBytes(Vm.AsInt(args[0]), Vm.AsInt(args[1]), Vm.AsInt(args[2]), Vm.AsInt(args[3]), (byte[])args[4]); return true;
                case "getFormat": res = img.Format; return true;
                case "getWidth": res = img.Width; return true;
                case "getHeight": res = img.Height; return true;
                case "isMutable": res = img.Mutable ? 1 : 0; return true;
            }
            return false;
        }

        private static bool TryMaterialCall(M3gMaterial m, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setColor":
                {
                    int targets = Vm.AsInt(args[0]), c = Vm.AsInt(args[1]);
                    if ((targets & MAT_AMBIENT) != 0) m.AmbientColor = c;
                    if ((targets & MAT_DIFFUSE) != 0) m.DiffuseColor = c;
                    if ((targets & MAT_EMISSIVE) != 0) m.EmissiveColor = c;
                    if ((targets & MAT_SPECULAR) != 0) m.SpecularColor = c;
                    return true;
                }
                case "getColor":
                {
                    int t = Vm.AsInt(args[0]);
                    if (t == MAT_AMBIENT) res = m.AmbientColor;
                    else if (t == MAT_DIFFUSE) res = m.DiffuseColor;
                    else if (t == MAT_EMISSIVE) res = m.EmissiveColor;
                    else res = m.SpecularColor;
                    return true;
                }
                case "setShininess": m.Shininess = Vm.AsFloat(args[0]); return true;
                case "getShininess": res = m.Shininess; return true;
                case "setVertexColorTrackingEnable": m.VertexColorTracking = Vm.AsInt(args[0]) != 0; return true;
                case "isVertexColorTrackingEnabled": res = m.VertexColorTracking ? 1 : 0; return true;
            }
            return false;
        }

        private static bool TryPolygonModeCall(M3gPolygonMode p, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setCulling": p.Culling = Vm.AsInt(args[0]); return true;
                case "getCulling": res = p.Culling; return true;
                case "setShading": p.Shading = Vm.AsInt(args[0]); return true;
                case "getShading": res = p.Shading; return true;
                case "setWinding": p.Winding = Vm.AsInt(args[0]); return true;
                case "getWinding": res = p.Winding; return true;
                case "setTwoSidedLightingEnable": p.TwoSidedLighting = Vm.AsInt(args[0]) != 0; return true;
                case "isTwoSidedLightingEnabled": res = p.TwoSidedLighting ? 1 : 0; return true;
                case "setLocalCameraLightingEnable": p.LocalCameraLighting = Vm.AsInt(args[0]) != 0; return true;
                case "isLocalCameraLightingEnabled": res = p.LocalCameraLighting ? 1 : 0; return true;
                case "setPerspectiveCorrectionEnable": p.PerspectiveCorrection = Vm.AsInt(args[0]) != 0; return true;
                case "isPerspectiveCorrectionEnabled": res = p.PerspectiveCorrection ? 1 : 0; return true;
            }
            return false;
        }

        private static bool TryCompositingModeCall(M3gCompositingMode cm, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setBlending": cm.Blending = Vm.AsInt(args[0]); return true;
                case "getBlending": res = cm.Blending; return true;
                case "setAlphaThreshold": cm.AlphaThreshold = Vm.AsFloat(args[0]); return true;
                case "getAlphaThreshold": res = cm.AlphaThreshold; return true;
                case "setAlphaWriteEnable": cm.AlphaWrite = Vm.AsInt(args[0]) != 0; return true;
                case "isAlphaWriteEnabled": res = cm.AlphaWrite ? 1 : 0; return true;
                case "setColorWriteEnable": cm.ColorWrite = Vm.AsInt(args[0]) != 0; return true;
                case "isColorWriteEnabled": res = cm.ColorWrite ? 1 : 0; return true;
                case "setDepthTestEnable": cm.DepthTest = Vm.AsInt(args[0]) != 0; return true;
                case "isDepthTestEnabled": res = cm.DepthTest ? 1 : 0; return true;
                case "setDepthWriteEnable": cm.DepthWrite = Vm.AsInt(args[0]) != 0; return true;
                case "isDepthWriteEnabled": res = cm.DepthWrite ? 1 : 0; return true;
                case "setDepthOffset": cm.DepthOffsetFactor = Vm.AsFloat(args[0]); cm.DepthOffsetUnits = Vm.AsFloat(args[1]); return true;
                case "getDepthOffsetFactor": res = cm.DepthOffsetFactor; return true;
                case "getDepthOffsetUnits": res = cm.DepthOffsetUnits; return true;
            }
            return false;
        }

        private static bool TryFogCall(M3gFog f, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setMode": f.Mode = Vm.AsInt(args[0]); return true;
                case "getMode": res = f.Mode; return true;
                case "setColor": f.Color = Vm.AsInt(args[0]); return true;
                case "getColor": res = f.Color; return true;
                case "setDensity": f.Density = Vm.AsFloat(args[0]); return true;
                case "getDensity": res = f.Density; return true;
                case "setLinear": f.Near = Vm.AsFloat(args[0]); f.Far = Vm.AsFloat(args[1]); return true;
                case "getNearDistance": res = f.Near; return true;
                case "getFarDistance": res = f.Far; return true;
            }
            return false;
        }

        private static bool TryAppearanceCall(M3gAppearance a, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setLayer": a.Layer = Vm.AsInt(args[0]); return true;
                case "getLayer": res = a.Layer; return true;
                case "setPolygonMode": a.PolygonMode = Unwrap(args[0]) as M3gPolygonMode; return true;
                case "getPolygonMode": res = a.PolygonMode; return true;
                case "setCompositingMode": a.CompositingMode = Unwrap(args[0]) as M3gCompositingMode; return true;
                case "getCompositingMode": res = a.CompositingMode; return true;
                case "setMaterial": a.Material = Unwrap(args[0]) as M3gMaterial; return true;
                case "getMaterial": res = a.Material; return true;
                case "setFog": a.Fog = Unwrap(args[0]) as M3gFog; return true;
                case "getFog": res = a.Fog; return true;
                case "setTexture": a.Textures[Vm.AsInt(args[0])] = Unwrap(args[1]) as M3gTexture2D; return true;
                case "getTexture": res = a.Textures[Vm.AsInt(args[0])]; return true;
            }
            return false;
        }

        private static bool TryVertexArrayCall(M3gVertexArray va, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "set":
                    if (args[2] is byte[])
                    {
                        var b = (byte[])args[2];
                        var sb = new sbyte[b.Length];
                        Buffer.BlockCopy(b, 0, sb, 0, b.Length);
                        va.Set(Vm.AsInt(args[0]), Vm.AsInt(args[1]), sb);
                    }
                    else if (args[2] is short[])
                    {
                        va.Set(Vm.AsInt(args[0]), Vm.AsInt(args[1]), (short[])args[2]);
                    }
                    return true;
                case "getVertexCount": res = va.VertexCount; return true;
                case "getComponentCount": res = va.ComponentCount; return true;
                case "getComponentType": res = va.ComponentSize; return true;
            }
            return false;
        }

        private static bool TryVertexBufferCall(M3gVertexBuffer vb, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setPositions":
                    vb.PositionsRef = args[0];
                    vb.Positions = Unwrap(args[0]) as M3gVertexArray;
                    vb.PosScale = Vm.AsFloat(args[1]);
                    if (args[2] is float[]) Array.Copy((float[])args[2], vb.PosBias, 3);
                    else Array.Clear(vb.PosBias, 0, 3);
                    return true;
                case "getPositions":
                    if (args != null && args.Length > 0 && args[0] is float[])
                    {
                        var sb = (float[])args[0];
                        if (sb.Length >= 4) { sb[0] = vb.PosScale; sb[1] = vb.PosBias[0]; sb[2] = vb.PosBias[1]; sb[3] = vb.PosBias[2]; }
                    }
                    res = vb.PositionsRef ?? vb.Positions; return true;
                case "setNormals": vb.NormalsRef = args[0]; vb.Normals = Unwrap(args[0]) as M3gVertexArray; return true;
                case "getNormals": res = vb.NormalsRef ?? vb.Normals; return true;
                case "setColors": vb.ColorsRef = args[0]; vb.Colors = Unwrap(args[0]) as M3gVertexArray; return true;
                case "getColors": res = vb.ColorsRef ?? vb.Colors; return true;
                case "setTexCoords":
                {
                    int idx = Vm.AsInt(args[0]);
                    vb.TexCoordRefs[idx] = args[1];
                    vb.TexCoords[idx] = Unwrap(args[1]) as M3gVertexArray;
                    vb.TexScale[idx] = Vm.AsFloat(args[2]);
                    if (args[3] is float[]) Array.Copy((float[])args[3], vb.TexBias[idx], Math.Min(3, ((float[])args[3]).Length));
                    else Array.Clear(vb.TexBias[idx], 0, 3);
                    return true;
                }
                case "getTexCoords":
                {
                    int idx = Vm.AsInt(args[0]);
                    if (args.Length > 1 && args[1] is float[])
                    {
                        var sb = (float[])args[1];
                        if (sb.Length >= 4) { sb[0] = vb.TexScale[idx]; sb[1] = vb.TexBias[idx][0]; sb[2] = vb.TexBias[idx][1]; sb[3] = vb.TexBias[idx][2]; }
                    }
                    res = vb.TexCoordRefs[idx] ?? vb.TexCoords[idx]; return true;
                }
                case "setDefaultColor": vb.DefaultColor = Vm.AsInt(args[0]); return true;
                case "getDefaultColor": res = vb.DefaultColor; return true;
                case "getVertexCount": res = vb.VertexCount; return true;
            }
            return false;
        }

        private static bool TryIndexBufferCall(M3gIndexBuffer ib, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "getIndexCount": res = ib.Indices.Length; return true;
                case "getIndices":
                    if (args[0] is int[]) Array.Copy(ib.Indices, (int[])args[0], Math.Min(ib.Indices.Length, ((int[])args[0]).Length));
                    return true;
            }
            return false;
        }

        private static bool TryAnimControllerCall(M3gAnimationController ac, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setActiveInterval": ac.ActiveStart = Vm.AsInt(args[0]); ac.ActiveEnd = Vm.AsInt(args[1]); ac.HasActiveInterval = true; return true;
                case "getActiveIntervalStart": res = ac.ActiveStart; return true;
                case "getActiveIntervalEnd": res = ac.ActiveEnd; return true;
                case "setPosition": ac.SetPosition(Vm.AsFloat(args[0]), Vm.AsInt(args[1])); return true;
                case "getPosition": res = ac.GetPosition(Vm.AsInt(args[0])); return true;
                case "setSpeed": ac.SetSpeed(Vm.AsFloat(args[0]), Vm.AsInt(args[1])); return true;
                case "getSpeed": res = ac.Speed; return true;
                case "setWeight": ac.Weight = Vm.AsFloat(args[0]); return true;
                case "getWeight": res = ac.Weight; return true;
                case "getRefWorldTime": res = ac.RefWorldTime; return true;
            }
            return false;
        }

        private static bool TryKeyframeSeqCall(M3gKeyframeSequence ks, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "setKeyframe": ks.SetKeyframe(Vm.AsInt(args[0]), Vm.AsInt(args[1]), (float[])args[2]); return true;
                case "getKeyframe":
                {
                    int i = Vm.AsInt(args[0]);
                    if (args[1] is float[]) Array.Copy(ks.Values, i * ks.ComponentCount, (float[])args[1], 0, ks.ComponentCount);
                    res = ks.Times[i]; return true;
                }
                case "setValidRange": ks.ValidFirst = Vm.AsInt(args[0]); ks.ValidLast = Vm.AsInt(args[1]); return true;
                case "getValidRangeFirst": res = ks.ValidFirst; return true;
                case "getValidRangeLast": res = ks.ValidLast; return true;
                case "setDuration": ks.Duration = Vm.AsInt(args[0]); return true;
                case "getDuration": res = ks.Duration; return true;
                case "setRepeatMode": ks.RepeatMode = Vm.AsInt(args[0]); return true;
                case "getRepeatMode": res = ks.RepeatMode; return true;
                case "getComponentCount": res = ks.ComponentCount; return true;
                case "getInterpolationType": res = ks.Interpolation; return true;
                case "getKeyframeCount": res = ks.KeyframeCount; return true;
            }
            return false;
        }

        private static bool TryAnimTrackCall(M3gAnimationTrack at, string name, string desc, object[] args, out object res)
        {
            res = null;
            switch (name)
            {
                case "getKeyframeSequence": res = at.Sequence; return true;
                case "getTargetProperty": res = at.TargetProperty; return true;
                case "setController": at.Controller = Unwrap(args[0]) as M3gAnimationController; return true;
                case "getController": res = at.Controller; return true;
            }
            return false;
        }

        public static object DefaultReturn(string desc)
        {
            int close = desc.IndexOf(')');
            if (close < 0 || close + 1 >= desc.Length) return null;
            switch (desc[close + 1])
            {
                case 'I': case 'Z': case 'B': case 'C': case 'S': return 0;
                case 'J': return 0L;
                case 'F': return 0f;
                case 'D': return 0.0;
                default: return null;
            }
        }
    }
}
