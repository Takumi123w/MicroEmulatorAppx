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
            if (interlace != 0 && interlace != 1) throw new InvalidDataException("unsupported PNG interlace " + interlace);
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
            int bpp = Math.Max(1, (channels * bitDepth + 7) / 8);
            var pixels = new int[width * height];

            if (interlace == 0)
            {
                int stride = (width * channels * bitDepth + 7) / 8;
                if (raw.Length < (stride + 1) * height) throw new InvalidDataException("short PNG image data");
                byte[] rows = Unfilter(raw, 0, stride, height, bpp);
                if (bitDepth == 8 && colorType == 6)
                {
                    // 8-bit RGBA: the usual sprite sheet format. Inline the pixel
                    // conversion instead of calling DecodePixel with ten arguments
                    // for every pixel of a large sheet.
                    int rp = 0;
                    for (int y = 0; y < height; y++)
                    {
                        int sp2 = rp, dst = y * width;
                        for (int x = 0; x < width; x++)
                        {
                            pixels[dst + x] = (rows[sp2 + 3] << 24) | (rows[sp2] << 16) | (rows[sp2 + 1] << 8) | rows[sp2 + 2];
                            sp2 += 4;
                        }
                        rp += stride;
                    }
                }
                else if (bitDepth == 8 && colorType == 2 && transRgb == null)
                {
                    // 8-bit RGB with no transparent colour: fully opaque.
                    int rp = 0;
                    for (int y = 0; y < height; y++)
                    {
                        int sp2 = rp, dst = y * width;
                        for (int x = 0; x < width; x++)
                        {
                            pixels[dst + x] = unchecked((int)0xFF000000) | (rows[sp2] << 16) | (rows[sp2 + 1] << 8) | rows[sp2 + 2];
                            sp2 += 3;
                        }
                        rp += stride;
                    }
                }
                else
                {
                    int rp = 0;
                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            pixels[y * width + x] = DecodePixel(rows, rp, x, bitDepth, colorType, channels, palette, paletteAlpha, transGray, transRgb);
                        }
                        rp += stride;
                    }
                }
            }
            else
            {
                int[] startX = { 0, 4, 0, 2, 0, 1, 0 };
                int[] startY = { 0, 0, 4, 0, 2, 0, 1 };
                int[] stepX = { 8, 8, 4, 4, 2, 2, 1 };
                int[] stepY = { 8, 8, 8, 4, 4, 2, 2 };
                int rawOff = 0;
                for (int pass = 0; pass < 7; pass++)
                {
                    int sx = startX[pass], sy = startY[pass], dx = stepX[pass], dy = stepY[pass];
                    int pw = width <= sx ? 0 : (width - sx + dx - 1) / dx;
                    int ph = height <= sy ? 0 : (height - sy + dy - 1) / dy;
                    if (pw == 0 || ph == 0) continue;
                    int pStride = (pw * channels * bitDepth + 7) / 8;
                    int needed = (pStride + 1) * ph;
                    if (rawOff + needed > raw.Length) throw new InvalidDataException("short interlaced PNG image data");
                    byte[] passRows = Unfilter(raw, rawOff, pStride, ph, bpp);
                    rawOff += needed;
                    int rp = 0;
                    for (int py = 0; py < ph; py++)
                    {
                        int y = sy + py * dy;
                        for (int px = 0; px < pw; px++)
                        {
                            int x = sx + px * dx;
                            pixels[y * width + x] = DecodePixel(passRows, rp, px, bitDepth, colorType, channels, palette, paletteAlpha, transGray, transRgb);
                        }
                        rp += pStride;
                    }
                }
            }
            return pixels;
        }

        private static int DecodePixel(byte[] rows, int rp, int x, int bitDepth, int colorType, int channels,
            byte[] palette, byte[] paletteAlpha, int transGray, int[] transRgb)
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
                int step = bitDepth / 8;
                int sp = rp + x * channels * step;
                if (colorType == 3)
                {
                    int i = rows[sp] * 3;
                    r = palette[i]; g = palette[i + 1]; b = palette[i + 2];
                    if (paletteAlpha != null && rows[sp] < paletteAlpha.Length) alpha = paletteAlpha[rows[sp]];
                }
                else if (colorType == 0)
                {
                    r = g = b = rows[sp];
                    int grayVal = step == 2 ? Sample16(rows, sp) : rows[sp];
                    if (transGray >= 0 && grayVal == transGray) alpha = 0;
                }
                else
                {
                    r = rows[sp]; g = rows[sp + step]; b = rows[sp + 2 * step];
                    if (colorType == 4) alpha = rows[sp + step];
                    else if (colorType == 6) alpha = rows[sp + 3 * step];
                    if (transRgb != null)
                    {
                        int tr = step == 2 ? (transRgb[0] >> 8) : transRgb[0];
                        int tg = step == 2 ? (transRgb[1] >> 8) : transRgb[1];
                        int tb = step == 2 ? (transRgb[2] >> 8) : transRgb[2];
                        if (r == tr && g == tg && b == tb) alpha = 0;
                    }
                }
                a0 = alpha;
            }
            return (a0 << 24) | ((r & 0xFF) << 16) | ((g & 0xFF) << 8) | (b & 0xFF);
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
        // Hoist the filter switch out of the inner byte loop for faster decoding on ARM.
        private static byte[] Unfilter(byte[] raw, int srcOffset, int stride, int height, int bpp)
        {
            var rows = new byte[stride * height];
            int src = srcOffset, dst = 0;
            for (int y = 0; y < height; y++)
            {
                int filter = raw[src++];
                switch (filter)
                {
                    case 0:
                        Buffer.BlockCopy(raw, src, rows, dst, stride);
                        break;
                    case 1:
                        for (int i = 0; i < bpp && i < stride; i++)
                            rows[dst + i] = raw[src + i];
                        for (int i = bpp; i < stride; i++)
                            rows[dst + i] = unchecked((byte)(raw[src + i] + rows[dst + i - bpp]));
                        break;
                    case 2:
                        if (y == 0)
                        {
                            Buffer.BlockCopy(raw, src, rows, dst, stride);
                        }
                        else
                        {
                            int upRow = dst - stride;
                            for (int i = 0; i < stride; i++)
                                rows[dst + i] = unchecked((byte)(raw[src + i] + rows[upRow + i]));
                        }
                        break;
                    case 3:
                        if (y == 0)
                        {
                            for (int i = 0; i < bpp && i < stride; i++)
                                rows[dst + i] = raw[src + i];
                            for (int i = bpp; i < stride; i++)
                                rows[dst + i] = unchecked((byte)(raw[src + i] + (rows[dst + i - bpp] >> 1)));
                        }
                        else
                        {
                            int upRow = dst - stride;
                            for (int i = 0; i < bpp && i < stride; i++)
                                rows[dst + i] = unchecked((byte)(raw[src + i] + (rows[upRow + i] >> 1)));
                            for (int i = bpp; i < stride; i++)
                                rows[dst + i] = unchecked((byte)(raw[src + i] + ((rows[dst + i - bpp] + rows[upRow + i]) >> 1)));
                        }
                        break;
                    case 4:
                        if (y == 0)
                        {
                            for (int i = 0; i < bpp && i < stride; i++)
                                rows[dst + i] = raw[src + i];
                            for (int i = bpp; i < stride; i++)
                                rows[dst + i] = unchecked((byte)(raw[src + i] + rows[dst + i - bpp]));
                        }
                        else
                        {
                            int upRow = dst - stride;
                            for (int i = 0; i < bpp && i < stride; i++)
                                rows[dst + i] = unchecked((byte)(raw[src + i] + rows[upRow + i]));
                            for (int i = bpp; i < stride; i++)
                            {
                                int left = rows[dst + i - bpp];
                                int up = rows[upRow + i];
                                int ul = rows[upRow + i - bpp];
                                int p = left + up - ul;
                                int pa = p >= left ? p - left : left - p;
                                int pb = p >= up ? p - up : up - p;
                                int pc = p >= ul ? p - ul : ul - p;
                                int pred = (pa <= pb && pa <= pc) ? left : (pb <= pc ? up : ul);
                                rows[dst + i] = unchecked((byte)(raw[src + i] + pred));
                            }
                        }
                        break;
                    default:
                        throw new InvalidDataException("bad PNG filter " + filter);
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
