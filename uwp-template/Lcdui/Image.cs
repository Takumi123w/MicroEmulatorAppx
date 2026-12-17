// Port of javax.microedition.lcdui.Image: PNG decoding, immutable/mutable images and offscreen
// graphics. Pixels are ARGB (0xAARRGGBB); the PNG decoder lives in Png.cs.
using System;
using System.Collections.Generic;

namespace MicroEmu.Lcdui
{
    public sealed class Image
    {
        public readonly int Width;
        public readonly int Height;
        public readonly int[] Pixels;
        public bool IsMutable { get; private set; }
        private Graphics _graphics;
        // 0 = unknown, 1 = opaque (every pixel has alpha 255), -1 = has transparency.
        private int _opaqueState;

        internal bool IsOpaque
        {
            get
            {
                if (IsMutable) return false;
                int state = _opaqueState;
                if (state != 0) return state > 0;
                int[] px = Pixels;
                for (int i = 0; i < px.Length; i++)
                {
                    if ((px[i] & unchecked((int)0xFF000000)) != unchecked((int)0xFF000000))
                    {
                        _opaqueState = -1;
                        return false;
                    }
                }
                _opaqueState = 1;
                return true;
            }
        }

        // The host (MainPage) supplies resource bytes from the running jar.
        private static Func<string, byte[]> _resourceLoader;
        public static Func<string, byte[]> ResourceLoader
        {
            get { return _resourceLoader; }
            set
            {
                // A new jar means new resources: decoded images from the previous jar
                // must not be reused.
                if (!ReferenceEquals(_resourceLoader, value))
                {
                    lock (DecodedResources)
                    {
                        DecodedResources.Clear();
                        DecodedOrder.Clear();
                        _cachedImageBytes = 0;
                    }
                    _resourceLoader = value;
                }
            }
        }

        // MIDP images loaded from a named resource are immutable, so the decoded
        // pixels can be shared. Cap total cached pixel memory at 12 MB so 512 MB
        // devices (e.g. Nokia Lumia 520) don't hit out-of-memory errors.
        private const int MaxCachedImageBytes = 12 * 1024 * 1024;
        private static readonly Dictionary<string, Image> DecodedResources = new Dictionary<string, Image>(StringComparer.Ordinal);
        private static readonly List<string> DecodedOrder = new List<string>();
        private static int _cachedImageBytes;

        private Image(int width, int height, int[] pixels, bool mutable)
        {
            Width = width;
            Height = height;
            Pixels = pixels;
            IsMutable = mutable;
        }

        public static Image CreateImage(byte[] data) { return CreateImage(data, 0, data.Length); }

        public static Image CreateImage(byte[] data, int offset, int length)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (offset < 0 || length < 0 || offset + length > data.Length)
                throw new ArgumentOutOfRangeException("length");
            int w, h;
            if (IsPng(data, offset, length))
            {
                int[] pixels = Png.Decode(data, offset, length, out w, out h);
                return new Image(w, h, pixels, false);
            }
#if WINDOWS_UWP || NETFX_CORE
            return DecodeWithWinRt(data, offset, length);
#else
            int[] fallback = Png.Decode(data, offset, length, out w, out h);
            return new Image(w, h, fallback, false);
#endif
        }

        private static bool IsPng(byte[] data, int offset, int length)
        {
            return length >= 8
                && data[offset] == 0x89 && data[offset + 1] == 0x50
                && data[offset + 2] == 0x4E && data[offset + 3] == 0x47
                && data[offset + 4] == 0x0D && data[offset + 5] == 0x0A
                && data[offset + 6] == 0x1A && data[offset + 7] == 0x0A;
        }

#if WINDOWS_UWP || NETFX_CORE
        private static Image DecodeWithWinRt(byte[] data, int offset, int length)
        {
            byte[] slice;
            if (offset == 0 && length == data.Length)
            {
                slice = data;
            }
            else
            {
                slice = new byte[length];
                Buffer.BlockCopy(data, offset, slice, 0, length);
            }
            try
            {
                return System.Threading.Tasks.Task.Run(() =>
                {
                    using (var ras = new Windows.Storage.Streams.InMemoryRandomAccessStream())
                    {
                        using (var writer = new Windows.Storage.Streams.DataWriter(ras.GetOutputStreamAt(0)))
                        {
                            writer.WriteBytes(slice);
                            writer.StoreAsync().AsTask().GetAwaiter().GetResult();
                            writer.DetachStream();
                        }
                        ras.Seek(0);
                        var decoder = Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(ras).AsTask().GetAwaiter().GetResult();
                        var pixelData = decoder.GetPixelDataAsync(
                            Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
                            Windows.Graphics.Imaging.BitmapAlphaMode.Straight,
                            new Windows.Graphics.Imaging.BitmapTransform(),
                            Windows.Graphics.Imaging.ExifOrientationMode.RespectExifOrientation,
                            Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage
                        ).AsTask().GetAwaiter().GetResult();
                        byte[] bgra = pixelData.DetachPixelData();
                        int w = (int)decoder.PixelWidth;
                        int h = (int)decoder.PixelHeight;
                        int[] pixels = new int[w * h];
                        Buffer.BlockCopy(bgra, 0, pixels, 0, Math.Min(bgra.Length, pixels.Length * 4));
                        return new Image(w, h, pixels, false);
                    }
                }).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                // Include the size and first bytes so a log shows the real format (WebP, HTML error page, ...).
                string head = BitConverter.ToString(slice, 0, Math.Min(8, slice.Length));
                throw new ArgumentException("unsupported or invalid image data (" + slice.Length + " bytes, starts " + head + "): " + ex.Message, ex);
            }
        }
#endif

        // createImage(String) looks up a resource in the jar (names normally start with '/').
        public static Image CreateImage(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            var loader = ResourceLoader;
            if (loader == null) throw new InvalidOperationException("no jar resource loader is installed");

            // Named-resource images are immutable in MIDP, so decoded pixels can be
            // shared. Games often call createImage("/x.png") inside their paint loop.
            Image cached;
            lock (DecodedResources)
                if (DecodedResources.TryGetValue(name, out cached)) return cached;

            byte[] data = loader(name);
            if (data == null)
            {
                // MIDP: a missing resource is an IOException. Apps rely on it, e.g. they catch it
                // and draw their own fallback. Returning a blank image hid that fallback.
                System.Diagnostics.Debug.WriteLine("missing jar resource: " + name);
                MicroEmu.Interp.Vm.Log("[Image] Missing jar resource: " + name);
                throw new System.IO.IOException("resource not found: " + name);
            }
            Image img = CreateImage(data);
            int imgBytes = img.Pixels.Length * 4;
            if (imgBytes <= MaxCachedImageBytes)
            {
                lock (DecodedResources)
                {
                    Image existing;
                    if (DecodedResources.TryGetValue(name, out existing)) return existing;
                    while (_cachedImageBytes + imgBytes > MaxCachedImageBytes && DecodedOrder.Count > 0)
                    {
                        string oldest = DecodedOrder[0];
                        DecodedOrder.RemoveAt(0);
                        Image oldImg;
                        if (DecodedResources.TryGetValue(oldest, out oldImg))
                        {
                            DecodedResources.Remove(oldest);
                            _cachedImageBytes -= oldImg.Pixels.Length * 4;
                        }
                    }
                    DecodedResources[name] = img;
                    DecodedOrder.Add(name);
                    _cachedImageBytes += imgBytes;
                }
            }
            return img;
        }

        public static Image CreateImage(int width, int height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("image size must be positive");
            return new Image(width, height, new int[width * height], true);
        }

        // MIDP Image.createRGBImage: build an immutable image from an ARGB array.
        public static Image CreateRGBImage(int[] rgb, int width, int height, bool processAlpha)
        {
            if (rgb == null || width <= 0 || height <= 0) throw new ArgumentException("bad createRGBImage arguments");
            if (rgb.Length < width * height) throw new ArgumentException("rgb array too small");
            var pixels = new int[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                int p = rgb[i];
                pixels[i] = processAlpha ? p : unchecked((int)0xFF000000) | (p & 0x00FFFFFF);
            }
            return new Image(width, height, pixels, false);
        }

        // createImage(Image) produces a mutable copy, as MIDP requires.
        public static Image CreateImage(Image src)
        {
            if (src == null) throw new ArgumentNullException("src");
            var copy = new Image(src.Width, src.Height, (int[])src.Pixels.Clone(), true);
            return copy;
        }

        public static Image CreateImage(Image src, int x, int y, int width, int height, int transform)
        {
            if (src == null) throw new ArgumentNullException("src");
            if (width <= 0 || height <= 0 || x < 0 || y < 0 || x + width > src.Width || y + height > src.Height)
                throw new ArgumentOutOfRangeException("region");
            bool swap = (transform & 4) != 0;
            int dw = swap ? height : width;
            int dh = swap ? width : height;
            var tmp = new Image(dw, dh, new int[dw * dh], true);
            tmp.GetGraphics().DrawRegion(src, x, y, width, height, transform, 0, 0, Graphics.TOP | Graphics.LEFT);
            return new Image(dw, dh, tmp.Pixels, false);
        }

        public Graphics GetGraphics()
        {
            if (!IsMutable) throw new InvalidOperationException("image is immutable");
            if (_graphics == null) _graphics = new Graphics(Pixels, Width, Height);
            return _graphics;
        }
    }
}
