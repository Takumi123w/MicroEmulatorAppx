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
            int w, h;
            int[] pixels = Png.Decode(data, offset, length, out w, out h);
            return new Image(w, h, pixels, false);
        }

        // createImage(String) looks up a resource in the jar (names normally start with '/').
        public static Image CreateImage(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (ResourceLoader == null) throw new InvalidOperationException("no jar resource loader is installed");
            byte[] data = ResourceLoader(name);
            if (data == null) throw new System.IO.FileNotFoundException(name);
            return CreateImage(data);
        }

        public static Image CreateImage(int width, int height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("image size must be positive");
            return new Image(width, height, new int[width * height], true);
        }

        // createImage(Image) produces a mutable copy, as MIDP requires.
        public static Image CreateImage(Image src)
        {
            if (src == null) throw new ArgumentNullException("src");
            var copy = new Image(src.Width, src.Height, (int[])src.Pixels.Clone(), true);
            return copy;
        }

        public Graphics GetGraphics()
        {
            if (!IsMutable) throw new InvalidOperationException("image is immutable");
            if (_graphics == null) _graphics = new Graphics(Pixels, Width, Height);
            return _graphics;
        }
    }
}
