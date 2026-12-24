// Optional Win2D (Direct2D / Direct3D11) GPU backend scaffold for UWP / Windows 10 Mobile.
// Falls back cleanly to the CPU software Graphics renderer on desktop or if device creation fails.
using System;
using System.Runtime.CompilerServices;
#if NETFX_CORE || WINDOWS_UWP
using Microsoft.Graphics.Canvas;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;
#endif

namespace MicroEmu.Lcdui
{
    public sealed class GpuGraphics : IDisposable
    {
        public int Width { get; private set; }
        public int Height { get; private set; }
        public bool IsActive { get; private set; }
        public Graphics CpuFallback { get; private set; }

#if NETFX_CORE || WINDOWS_UWP
        private CanvasDevice _device;
        private CanvasRenderTarget _target;
        private CanvasDrawingSession _session;
        private readonly ConditionalWeakTable<Image, CachedTexture> _textureCache =
            new ConditionalWeakTable<Image, CachedTexture>();
        private int _translateX;
        private int _translateY;
        private int _clipX, _clipY, _clipW, _clipH;
        private int _color = unchecked((int)0xFF000000);
        private bool _hasActiveClip;

        private sealed class CachedTexture : IDisposable
        {
            public CanvasBitmap Bitmap;
            public int Width;
            public int Height;
            public int Version;

            public void Dispose()
            {
                if (Bitmap != null)
                {
                    Bitmap.Dispose();
                    Bitmap = null;
                }
            }
        }

        public static bool IsAvailable
        {
            get { return true; }
        }

        public static GpuGraphics TryCreate(int width, int height, Graphics cpuFallback)
        {
            var gpu = new GpuGraphics
            {
                Width = width,
                Height = height,
                CpuFallback = cpuFallback
            };
            if (gpu.TryInitDevice(width, height))
            {
                gpu.IsActive = true;
            }
            return gpu;
        }

        private bool TryInitDevice(int width, int height)
        {
            try
            {
                _device = CanvasDevice.GetSharedDevice();
                if (_device == null) return false;
                _target = new CanvasRenderTarget(_device, width, height, 96f,
                    DirectXPixelFormat.B8G8R8A8UIntNormalized, CanvasAlphaMode.Premultiplied);
                ResetClip();
                return true;
            }
            catch
            {
                Dispose();
                return false;
            }
        }

        public CanvasRenderTarget RenderTarget
        {
            get { return _target; }
        }

        public bool BeginFrame(int clearArgb)
        {
            if (!IsActive || _target == null) return false;
            try
            {
                _session = _target.CreateDrawingSession();
                _session.Clear(ToColor(clearArgb));
                _translateX = 0;
                _translateY = 0;
                ResetClip();
                return true;
            }
            catch
            {
                IsActive = false;
                EndFrame();
                return false;
            }
        }

        public void EndFrame()
        {
            if (_hasActiveClip && _session != null)
            {
                // Active clip layer is closed automatically when session disposes.
                _hasActiveClip = false;
            }
            if (_session != null)
            {
                _session.Dispose();
                _session = null;
            }
        }

        public void SetColor(int argb)
        {
            _color = argb;
        }

        public void Translate(int x, int y)
        {
            _translateX += x;
            _translateY += y;
        }

        public void ResetClip()
        {
            _clipX = 0;
            _clipY = 0;
            _clipW = Width;
            _clipH = Height;
        }

        public void SetClip(int x, int y, int width, int height)
        {
            int x0 = Math.Max(0, x + _translateX);
            int y0 = Math.Max(0, y + _translateY);
            int x1 = Math.Min(Width, x + _translateX + width);
            int y1 = Math.Min(Height, y + _translateY + height);
            _clipX = x0;
            _clipY = y0;
            _clipW = Math.Max(0, x1 - x0);
            _clipH = Math.Max(0, y1 - y0);
        }

        public void ClipRect(int x, int y, int width, int height)
        {
            int nx = x + _translateX;
            int ny = y + _translateY;
            int x0 = Math.Max(_clipX, nx);
            int y0 = Math.Max(_clipY, ny);
            int x1 = Math.Min(_clipX + _clipW, nx + width);
            int y1 = Math.Min(_clipY + _clipH, ny + height);
            _clipX = x0;
            _clipY = y0;
            _clipW = Math.Max(0, x1 - x0);
            _clipH = Math.Max(0, y1 - y0);
        }

        public void FillRect(int x, int y, int width, int height)
        {
            if (_session == null || width <= 0 || height <= 0) return;
            using (_session.CreateLayer(1.0f, new Rect(_clipX, _clipY, _clipW, _clipH)))
            {
                _session.FillRectangle(x + _translateX, y + _translateY, width, height, ToColor(_color));
            }
        }

        public void DrawRect(int x, int y, int width, int height)
        {
            if (_session == null || width < 0 || height < 0) return;
            using (_session.CreateLayer(1.0f, new Rect(_clipX, _clipY, _clipW, _clipH)))
            {
                _session.DrawRectangle(x + _translateX + 0.5f, y + _translateY + 0.5f, width, height, ToColor(_color), 1.0f);
            }
        }

        public void DrawLine(int x1, int y1, int x2, int y2)
        {
            if (_session == null) return;
            using (_session.CreateLayer(1.0f, new Rect(_clipX, _clipY, _clipW, _clipH)))
            {
                _session.DrawLine(x1 + _translateX + 0.5f, y1 + _translateY + 0.5f,
                    x2 + _translateX + 0.5f, y2 + _translateY + 0.5f, ToColor(_color), 1.0f);
            }
        }

        public bool DrawImage(Image img, int x, int y, int anchor)
        {
            if (_session == null || img == null) return false;
            var bmp = GetOrUploadBitmap(img);
            if (bmp == null) return false;

            int dx = x + _translateX;
            int dy = y + _translateY;
            if ((anchor & Graphics.HCENTER) != 0) dx -= img.Width / 2;
            else if ((anchor & Graphics.RIGHT) != 0) dx -= img.Width;
            if ((anchor & Graphics.VCENTER) != 0) dy -= img.Height / 2;
            else if ((anchor & Graphics.BOTTOM) != 0) dy -= img.Height;

            using (_session.CreateLayer(1.0f, new Rect(_clipX, _clipY, _clipW, _clipH)))
            {
                _session.DrawImage(bmp, new Rect(dx, dy, img.Width, img.Height));
            }
            return true;
        }

        public void InvalidateImage(Image img)
        {
            if (img == null) return;
            CachedTexture cached;
            if (_textureCache.TryGetValue(img, out cached))
            {
                _textureCache.Remove(img);
                cached.Dispose();
            }
        }

        public bool CopyToBuffer(int[] dst)
        {
            if (_target == null || dst == null || dst.Length < Width * Height) return false;
            byte[] bgra = _target.GetPixelBytes();
            int count = Width * Height;
            for (int i = 0; i < count; i++)
            {
                int o = i * 4;
                int b = bgra[o];
                int g = bgra[o + 1];
                int r = bgra[o + 2];
                int a = bgra[o + 3];
                dst[i] = (a << 24) | (r << 16) | (g << 8) | b;
            }
            return true;
        }

        private CanvasBitmap GetOrUploadBitmap(Image img)
        {
            CachedTexture cached;
            if (_textureCache.TryGetValue(img, out cached) &&
                cached.Bitmap != null && cached.Width == img.Width && cached.Height == img.Height)
            {
                // Mutable images can change between frames; invalidate explicitly via InvalidateImage(img).
                if (!img.IsMutable) return cached.Bitmap;
            }

            int[] pixels = img.Pixels;
            if (pixels == null || img.Width <= 0 || img.Height <= 0) return null;
            byte[] bgra = ArgbToPremultipliedBgra(pixels, img.Width * img.Height);
            var bmp = CanvasBitmap.CreateFromBytes(_device, bgra, img.Width, img.Height,
                DirectXPixelFormat.B8G8R8A8UIntNormalized, 96f, CanvasAlphaMode.Premultiplied);

            if (cached != null)
            {
                cached.Dispose();
                cached.Bitmap = bmp;
                cached.Width = img.Width;
                cached.Height = img.Height;
                cached.Version++;
            }
            else
            {
                _textureCache.Add(img, new CachedTexture
                {
                    Bitmap = bmp,
                    Width = img.Width,
                    Height = img.Height,
                    Version = 1
                });
            }
            return bmp;
        }

        private static byte[] ArgbToPremultipliedBgra(int[] src, int count)
        {
            byte[] dst = new byte[count * 4];
            for (int i = 0; i < count; i++)
            {
                int c = src[i];
                int a = (c >> 24) & 0xFF;
                int r = (c >> 16) & 0xFF;
                int g = (c >> 8) & 0xFF;
                int b = c & 0xFF;
                if (a != 255)
                {
                    r = (r * a + 127) / 255;
                    g = (g * a + 127) / 255;
                    b = (b * a + 127) / 255;
                }
                int o = i * 4;
                dst[o] = (byte)b;
                dst[o + 1] = (byte)g;
                dst[o + 2] = (byte)r;
                dst[o + 3] = (byte)a;
            }
            return dst;
        }

        private static Color ToColor(int argb)
        {
            return Color.FromArgb(
                (byte)((argb >> 24) & 0xFF),
                (byte)((argb >> 16) & 0xFF),
                (byte)((argb >> 8) & 0xFF),
                (byte)(argb & 0xFF));
        }

        public void Dispose()
        {
            EndFrame();
            IsActive = false;
            if (_target != null)
            {
                _target.Dispose();
                _target = null;
            }
            _device = null;
        }
#else
        public static bool IsAvailable
        {
            get { return false; }
        }

        public static GpuGraphics TryCreate(int width, int height, Graphics cpuFallback)
        {
            return new GpuGraphics
            {
                Width = width,
                Height = height,
                IsActive = false,
                CpuFallback = cpuFallback
            };
        }

        public bool BeginFrame(int clearArgb) { return false; }
        public void EndFrame() { }
        public void SetColor(int argb) { if (CpuFallback != null) CpuFallback.SetArgbColor(argb); }
        public void Translate(int x, int y) { if (CpuFallback != null) CpuFallback.Translate(x, y); }
        public void ResetClip() { if (CpuFallback != null) CpuFallback.ResetClip(); }
        public void SetClip(int x, int y, int width, int height) { if (CpuFallback != null) CpuFallback.SetClip(x, y, width, height); }
        public void ClipRect(int x, int y, int width, int height) { if (CpuFallback != null) CpuFallback.ClipRect(x, y, width, height); }
        public void FillRect(int x, int y, int width, int height) { if (CpuFallback != null) CpuFallback.FillRect(x, y, width, height); }
        public void DrawRect(int x, int y, int width, int height) { if (CpuFallback != null) CpuFallback.DrawRect(x, y, width, height); }
        public void DrawLine(int x1, int y1, int x2, int y2) { if (CpuFallback != null) CpuFallback.DrawLine(x1, y1, x2, y2); }
        public bool DrawImage(Image img, int x, int y, int anchor)
        {
            if (CpuFallback == null) return false;
            CpuFallback.DrawImage(img, x, y, anchor);
            return true;
        }
        public void InvalidateImage(Image img) { }
        public bool CopyToBuffer(int[] dst) { return false; }
        public void Dispose() { IsActive = false; }
#endif
    }
}
