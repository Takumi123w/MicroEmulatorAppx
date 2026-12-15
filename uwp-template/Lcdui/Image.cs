// Port of javax.microedition.lcdui.Image: PNG decoding, immutable/mutable images and offscreen
// graphics. Pixels are ARGB (0xAARRGGBB); the PNG decoder lives in Png.cs.
using System;

namespace MicroEmu.Lcdui
{
    public sealed class Image
    {
        public readonly int Width;
        public readonly int Height;
        public readonly int[] Pixels;
        public bool IsMutable { get; private set; }
        private Graphics _graphics;

        // The host (MainPage) supplies resource bytes from the running jar.
        public static Func<string, byte[]> ResourceLoader;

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
            if (ResourceLoader == null) throw new InvalidOperationException("no jar resource loader is installed");
            byte[] data = ResourceLoader(name);
            if (data == null)
            {
                // Real jars sometimes ship without an optional resource. Instead of killing the
                // MIDlet, supply a blank screen-sized image so the app can keep running.
                System.Diagnostics.Debug.WriteLine("missing jar resource: " + name);
                MicroEmu.Interp.Vm.Log("[Image] Missing jar resource: " + name);
                Image blank = CreateImage(Displayable.ScreenWidth, Displayable.ScreenHeight);
                int white = unchecked((int)0xFFFFFFFF);
                for (int i = 0; i < blank.Pixels.Length; i++) blank.Pixels[i] = white;
                return blank;
            }
            return CreateImage(data);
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
