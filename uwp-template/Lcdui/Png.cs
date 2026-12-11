// Minimal PNG decoder for J2ME jar resources. Kept free of UWP types so it can be tested
// with the SDK compiler on any host. Supports non-interlaced 8-bit (and packed 1/2/4-bit)
// grayscale, RGB, palette and alpha images, which covers the PNGs MIDlets normally ship.
using System;
using System.IO;
using System.IO.Compression;

namespace MicroEmu.Lcdui
{
    internal static class Png
    {
        private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        // Returns ARGB (0xAARRGGBB) pixels, row major.
        public static int[] Decode(byte[] data, int offset, int length, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data == null || offset < 0 || length < 0 || offset + length > data.Length)
                throw new ArgumentException("bad PNG range");
            for (int i = 0; i < Signature.Length; i++)
                if (data[offset + i] != Signature[i]) throw new InvalidDataException("not a PNG");

            int p = offset + Signature.Length;
            int bitDepth = 0, colorType = 0, interlace = 0;
            byte[] palette = null;
            byte[] paletteAlpha = null;
            int transGray = -1;
            int[] transRgb = null;
            var idat = new MemoryStream();

            while (p + 8 <= offset + length)
            {
                int len = ReadU32(data, p);
                p += 4;
                if (len < 0 || p + len + 4 > offset + length) throw new InvalidDataException("bad PNG chunk");
                string type = System.Text.Encoding.ASCII.GetString(data, p, 4);
                int body = p + 4;
                switch (type)
                {
                    case "IHDR":
                        width = ReadU32(data, body);
                        height = ReadU32(data, body + 4);
                        bitDepth = data[body + 8];
                        colorType = data[body + 9];
                        if (data[body + 10] != 0 || data[body + 11] != 0)
                            throw new InvalidDataException("unsupported PNG compression/filter");
                        interlace = data[body + 12];
                        break;
                    case "PLTE":
                        palette = new byte[len];
                        Buffer.BlockCopy(data, body, palette, 0, len);
                        break;
                    case "tRNS":
                        if (colorType == 3)
                        {
                            paletteAlpha = new byte[len];
                            Buffer.BlockCopy(data, body, paletteAlpha, 0, len);
                        }
                        else if (colorType == 0)
                        {
                            transGray = ReadU2(data, body);
                        }
                        else if (colorType == 2)
                        {
                            transRgb = new int[] { ReadU2(data, body), ReadU2(data, body + 2), ReadU2(data, body + 4) };
                        }
                        break;
                    case "IDAT":
                        idat.Write(data, body, len);
                        break;
                    case "IEND":
                        p = offset + length;
                        continue;
                }
                p = body + len + 4; // skip CRC
            }

            if (width <= 0 || height <= 0) throw new InvalidDataException("bad PNG size");
            if (interlace != 0) throw new InvalidDataException("interlaced PNG is not supported");
            if (idat.Length == 0) throw new InvalidDataException("PNG has no image data");

            int channels;
            switch (colorType)
            {
                case 0: channels = 1; break;
                case 2: channels = 3; break;
                case 3: channels = 1; break;
                case 4: channels = 2; break;
                case 6: channels = 4; break;
                default: throw new InvalidDataException("unsupported PNG color type " + colorType);
            }
            if (bitDepth != 1 && bitDepth != 2 && bitDepth != 4 && bitDepth != 8 && bitDepth != 16)
                throw new InvalidDataException("unsupported PNG bit depth " + bitDepth);
            if (colorType != 3 && bitDepth < 8 && colorType != 0)
                throw new InvalidDataException("unsupported packed PNG color type");
            if (colorType == 3 && palette == null) throw new InvalidDataException("palette PNG has no PLTE");

            byte[] raw = Inflate(idat.ToArray());
            int stride = (width * channels * bitDepth + 7) / 8;
            int bpp = Math.Max(1, (channels * bitDepth + 7) / 8);
            if (raw.Length < (stride + 1) * height) throw new InvalidDataException("short PNG image data");

            byte[] rows = Unfilter(raw, stride, height, bpp);
            var pixels = new int[width * height];
            int rp = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int a0, r, g, b, alpha = 255;
                    if (bitDepth < 8)
                    {
                        int bitPos = x * bitDepth;
                        int sample = (rows[rp + (bitPos >> 3)] >> (8 - bitDepth - (bitPos & 7))) & ((1 << bitDepth) - 1);
                        if (colorType == 3)
                        {
                            int i = sample * 3;
                            r = palette[i]; g = palette[i + 1]; b = palette[i + 2];
                            if (paletteAlpha != null && sample < paletteAlpha.Length) alpha = paletteAlpha[sample];
                            a0 = alpha;
                        }
                        else
                        {
                            r = g = b = Scale(sample, bitDepth);
                            if (transGray >= 0 && sample == transGray) alpha = 0;
                            a0 = alpha;
                        }
                    }
                    else
                    {
                        int sp = rp + x * channels * (bitDepth / 8);
                        int step = bitDepth / 8;
                        if (colorType == 3)
                        {
                            int i = rows[sp] * 3;
                            r = palette[i]; g = palette[i + 1]; b = palette[i + 2];
                            if (paletteAlpha != null && rows[sp] < paletteAlpha.Length) alpha = paletteAlpha[rows[sp]];
                        }
                        else if (colorType == 0)
                        {
                            r = g = b = rows[sp];
                            if (step == 2) { r = g = b = rows[sp]; }
                            if (transGray >= 0 && Sample16(rows, sp) == transGray) alpha = 0;
                        }
                        else
                        {
                            r = rows[sp]; g = rows[sp + step]; b = rows[sp + 2 * step];
                            if (colorType == 4) alpha = rows[sp + step];
                            else if (colorType == 6) alpha = rows[sp + 3 * step];
                            if (transRgb != null && r == (transRgb[0] >> 8) && g == (transRgb[1] >> 8) && b == (transRgb[2] >> 8)) alpha = 0;
                        }
                        a0 = alpha;
                    }
                    pixels[y * width + x] = (a0 << 24) | ((r & 0xFF) << 16) | ((g & 0xFF) << 8) | (b & 0xFF);
                }
                rp += stride;
            }
            return pixels;
        }

        private static int Sample16(byte[] b, int i) { return (b[i] << 8) | b[i + 1]; }

        private static int Scale(int v, int bits)
        {
            int max = (1 << bits) - 1;
            return max == 0 ? 0 : (v * 255 + max / 2) / max;
        }

        // .NET's DeflateStream expects a raw deflate stream; PNG wraps it in a 2-byte zlib header.
        private static byte[] Inflate(byte[] z)
        {
            int skip = 0;
            if (z.Length >= 2 && (z[0] & 0x0F) == 8 && ((z[0] << 8) | z[1]) % 31 == 0) skip = 2;
            var src = new MemoryStream(z, skip, z.Length - skip, false);
            using (var ds = new DeflateStream(src, CompressionMode.Decompress))
            using (var dst = new MemoryStream())
            {
                var buf = new byte[8192];
                int n;
                while ((n = ds.Read(buf, 0, buf.Length)) > 0) dst.Write(buf, 0, n);
                return dst.ToArray();
            }
        }

        // Undo the five PNG scanline filters. `bpp` is the byte size of one complete pixel.
        private static byte[] Unfilter(byte[] raw, int stride, int height, int bpp)
        {
            var rows = new byte[stride * height];
            int src = 0, dst = 0;
            for (int y = 0; y < height; y++)
            {
                int filter = raw[src++];
                for (int i = 0; i < stride; i++)
                {
                    int x = raw[src + i];
                    int left = i >= bpp ? rows[dst + i - bpp] : 0;
                    int up = y > 0 ? rows[dst - stride + i] : 0;
                    int ul = (y > 0 && i >= bpp) ? rows[dst - stride + i - bpp] : 0;
                    switch (filter)
                    {
                        case 0: break;
                        case 1: x += left; break;
                        case 2: x += up; break;
                        case 3: x += (left + up) >> 1; break;
                        case 4:
                        {
                            int p = left + up - ul;
                            int pa = Math.Abs(p - left), pb = Math.Abs(p - up), pc = Math.Abs(p - ul);
                            x += (pa <= pb && pa <= pc) ? left : (pb <= pc ? up : ul);
                            break;
                        }
                        default: throw new InvalidDataException("bad PNG filter " + filter);
                    }
                    rows[dst + i] = unchecked((byte)x);
                }
                src += stride;
                dst += stride;
            }
            return rows;
        }

        private static int ReadU2(byte[] b, int i) { return ((b[i] & 0xFF) << 8) | (b[i + 1] & 0xFF); }

        private static int ReadU32(byte[] b, int i)
        {
            return (b[i] << 24) | ((b[i + 1] & 0xFF) << 16) | ((b[i + 2] & 0xFF) << 8) | (b[i + 3] & 0xFF);
        }
    }
}
