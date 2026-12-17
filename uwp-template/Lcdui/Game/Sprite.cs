// Port of javax.microedition.lcdui.game.Sprite: an animated frame from a sheet image, with a
// transform, a reference pixel, a collision rectangle, and rectangle or pixel collision tests.
using System;

namespace MicroEmu.Lcdui.Game
{
    public class Sprite : Layer
    {
        public const int TRANS_NONE = 0;
        public const int TRANS_ROT90 = 5;
        public const int TRANS_ROT180 = 3;
        public const int TRANS_ROT270 = 6;
        public const int TRANS_MIRROR = 2;
        public const int TRANS_MIRROR_ROT90 = 7;
        public const int TRANS_MIRROR_ROT180 = 1;
        public const int TRANS_MIRROR_ROT270 = 4;

        private int _frame;
        private int[] _sequence;
        private int _refX;
        private int _refY;
        private int _cols;
        private int _rows;
        private int _transform;
        private Image _img;
        private int _collX;
        private int _collY;
        private int _collWidth;
        private int _collHeight;

        // Cached opacity mask for pixel-level collisions. A game can test the same
        // sprite against dozens of others every frame; rebuilding the mask and going
        // through per-pixel delegates each time was far too expensive on W10M.
        private bool[] _mask;
        private int _maskFrame = -1;
        private int _maskTransform = -1;
        private Image _maskImage;
        private int _maskW, _maskH;

        public Sprite(Image img) : this(img, img == null ? 0 : img.Width, img == null ? 0 : img.Height) { }

        public Sprite(Image img, int frameWidth, int frameHeight) : base(0, 0, frameWidth, frameHeight, true)
        {
            if (img == null) throw new ArgumentNullException("img");
            if (img.Width % frameWidth != 0 || img.Height % frameHeight != 0)
                throw new ArgumentException("image is not a whole number of frames");
            _img = img;
            _cols = img.Width / frameWidth;
            _rows = img.Height / frameHeight;
            _collWidth = frameWidth;
            _collHeight = frameHeight;
        }

        public Sprite(Sprite other) : base(other.GetX(), other.GetY(), other.GetWidth(), other.GetHeight(), other.IsVisible())
        {
            _frame = other._frame;
            _sequence = other._sequence;
            _refX = other._refX;
            _refY = other._refY;
            _cols = other._cols;
            _rows = other._rows;
            _transform = other._transform;
            _img = other._img;
            _collX = other._collX;
            _collY = other._collY;
            _collWidth = other._collWidth;
            _collHeight = other._collHeight;
        }

        // Maps a point of the untransformed frame of size w x h into the transformed frame.
        // Corners are passed as edges (w, h); pixels as (w - 1, h - 1). The mapping matches MIDP.
        internal static void MapPoint(int transform, int x, int y, int w, int h, out int ox, out int oy)
        {
            switch (transform)
            {
                case TRANS_MIRROR_ROT180: ox = w - x; oy = h - y; break;
                case TRANS_MIRROR: ox = w - x; oy = y; break;
                case TRANS_ROT180: ox = x; oy = h - y; break;
                case TRANS_MIRROR_ROT270: ox = h - y; oy = x; break;
                case TRANS_ROT90: ox = h - y; oy = w - x; break;
                case TRANS_ROT270: ox = y; oy = x; break;
                case TRANS_MIRROR_ROT90: ox = y; oy = w - x; break;
                default: ox = x; oy = y; break;
            }
        }

        // True for the transforms that turn the frame on its side.
        private static bool Swaps(int transform)
        {
            return transform == TRANS_MIRROR_ROT270 || transform == TRANS_ROT90 ||
                   transform == TRANS_ROT270 || transform == TRANS_MIRROR_ROT90;
        }

        // Rectangle collision: the collision rectangle, transformed and moved with the sprite.
        private void Bounds(out int x0, out int y0, out int x1, out int y1)
        {
            int w = GetWidth(), h = GetHeight();
            int ax, ay, bx, by;
            MapPoint(_transform, _collX, _collY, w, h, out ax, out ay);
            MapPoint(_transform, _collX + _collWidth, _collY + _collHeight, w, h, out bx, out by);
            x0 = GetX() + Math.Min(ax, bx);
            x1 = GetX() + Math.Max(ax, bx);
            y0 = GetY() + Math.Min(ay, by);
            y1 = GetY() + Math.Max(ay, by);
        }

        // Pixel mask of the current frame after the transform: true where the pixel is opaque.
        // Cached until the frame, transform or image changes.
        private bool[] Mask(out int mw, out int mh)
        {
            int f = CurrentFrame();
            if (_mask != null && _maskFrame == f && _maskTransform == _transform && ReferenceEquals(_maskImage, _img))
            {
                mw = _maskW;
                mh = _maskH;
                return _mask;
            }
            int w = GetWidth(), h = GetHeight();
            int fx = w * (f % _cols), fy = h * (f / _cols);
            mw = Swaps(_transform) ? h : w;
            mh = Swaps(_transform) ? w : h;
            var mask = new bool[mw * mh];
            for (int sy = 0; sy < h; sy++)
            {
                for (int sx = 0; sx < w; sx++)
                {
                    if ((_img.Pixels[(fy + sy) * _img.Width + fx + sx] >> 24) == 0) continue;
                    int ox, oy;
                    MapPoint(_transform, sx, sy, w - 1, h - 1, out ox, out oy);
                    mask[oy * mw + ox] = true;
                }
            }
            _mask = mask;
            _maskFrame = f;
            _maskTransform = _transform;
            _maskImage = _img;
            _maskW = mw;
            _maskH = mh;
            return mask;
        }

        private int CurrentFrame()
        {
            return _sequence == null ? _frame : _sequence[_frame];
        }

        // Direct loops instead of Func<int,int,bool> callbacks: the old version invoked two
        // closures (with GetX()/GetY() calls) for every overlapping pixel, every test.
        private static bool MaskMaskOverlap(int ax0, int ay0, int aw, int ah, bool[] a,
                                            int bx0, int by0, int bw, int bh, bool[] b)
        {
            int x0 = Math.Max(ax0, bx0), x1 = Math.Min(ax0 + aw, bx0 + bw);
            int y0 = Math.Max(ay0, by0), y1 = Math.Min(ay0 + ah, by0 + bh);
            for (int y = y0; y < y1; y++)
            {
                int ai = (y - ay0) * aw, bi = (y - by0) * bw;
                for (int x = x0; x < x1; x++)
                    if (a[ai + (x - ax0)] && b[bi + (x - bx0)]) return true;
            }
            return false;
        }

        private static bool MaskImageOverlap(int ax0, int ay0, int aw, int ah, bool[] a,
                                             Image image, int ix, int iy)
        {
            int x0 = Math.Max(ax0, ix), x1 = Math.Min(ax0 + aw, ix + image.Width);
            int y0 = Math.Max(ay0, iy), y1 = Math.Min(ay0 + ah, iy + image.Height);
            int stride = image.Width;
            int[] pixels = image.Pixels;
            for (int y = y0; y < y1; y++)
            {
                int ai = (y - ay0) * aw, bi = (y - iy) * stride;
                for (int x = x0; x < x1; x++)
                    if (a[ai + (x - ax0)] && (pixels[bi + (x - ix)] >> 24) != 0) return true;
            }
            return false;
        }

        private static bool MaskLayerOverlap(int ax0, int ay0, int aw, int ah, bool[] a,
                                             TiledLayer layer, int lx, int ly)
        {
            int x0 = Math.Max(ax0, lx), x1 = Math.Min(ax0 + aw, lx + layer.GetColumns() * layer.GetCellWidth());
            int y0 = Math.Max(ay0, ly), y1 = Math.Min(ay0 + ah, ly + layer.GetRows() * layer.GetCellHeight());
            for (int y = y0; y < y1; y++)
            {
                int ai = (y - ay0) * aw;
                for (int x = x0; x < x1; x++)
                    if (a[ai + (x - ax0)] && layer.OpaqueAt(x - lx, y - ly)) return true;
            }
            return false;
        }

        public bool CollidesWith(Image image, int iX, int iY, bool pixelLevel)
        {
            if (image == null) throw new ArgumentNullException("image");
            if (!IsVisible()) return false;
            if (!pixelLevel)
            {
                int x0, y0, x1, y1;
                Bounds(out x0, out y0, out x1, out y1);
                return x0 < iX + image.Width && iX < x1 && y0 < iY + image.Height && iY < y1;
            }
            int mw, mh;
            bool[] mask = Mask(out mw, out mh);
            return MaskImageOverlap(GetX(), GetY(), mw, mh, mask, image, iX, iY);
        }

        public bool CollidesWith(TiledLayer layer, bool pixelLevel)
        {
            if (layer == null) throw new ArgumentNullException("layer");
            if (!IsVisible() || !layer.IsVisible()) return false;
            int lx = layer.GetX(), ly = layer.GetY();
            int lw = layer.GetColumns() * layer.GetCellWidth();
            int lh = layer.GetRows() * layer.GetCellHeight();
            if (!pixelLevel)
            {
                int x0, y0, x1, y1;
                Bounds(out x0, out y0, out x1, out y1);
                if (!(x0 < lx + lw && lx < x1 && y0 < ly + lh && ly < y1)) return false;
                int c0 = Math.Max(0, (Math.Max(x0, lx) - lx) / layer.GetCellWidth());
                int c1 = Math.Min(layer.GetColumns() - 1, (Math.Min(x1, lx + lw) - 1 - lx) / layer.GetCellWidth());
                int r0 = Math.Max(0, (Math.Max(y0, ly) - ly) / layer.GetCellHeight());
                int r1 = Math.Min(layer.GetRows() - 1, (Math.Min(y1, ly + lh) - 1 - ly) / layer.GetCellHeight());
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                        if (layer.GetCell(c, r) != 0) return true;
                return false;
            }
            int mw, mh;
            bool[] mask = Mask(out mw, out mh);
            return MaskLayerOverlap(GetX(), GetY(), mw, mh, mask, layer, lx, ly);
        }

        public bool CollidesWith(Sprite other, bool pixelLevel)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (!other.IsVisible() || !IsVisible()) return false;
            int ax0, ay0, ax1, ay1, bx0, by0, bx1, by1;
            Bounds(out ax0, out ay0, out ax1, out ay1);
            other.Bounds(out bx0, out by0, out bx1, out by1);
            if (!(ax0 < bx1 && bx0 < ax1 && ay0 < by1 && by0 < ay1)) return false;
            if (!pixelLevel) return true;
            int mw, mh, nw, nh;
            bool[] mask = Mask(out mw, out mh);
            bool[] omask = other.Mask(out nw, out nh);
            return MaskMaskOverlap(GetX(), GetY(), mw, mh, mask,
                                   other.GetX(), other.GetY(), nw, nh, omask);
        }

        public void DefineReferencePixel(int x, int y)
        {
            _refX = x;
            _refY = y;
        }

        public int GetRefPixelX() { return GetX() + _refX; }

        public int GetRefPixelY() { return GetY() + _refY; }

        public void SetRefPixelPosition(int x, int y)
        {
            int cx, cy;
            MapPoint(_transform, _refX, _refY, GetWidth(), GetHeight(), out cx, out cy);
            SetPosition(x - cx, y - cy);
        }

        public void DefineCollisionRectangle(int x, int y, int width, int height)
        {
            if (width < 0 || height < 0) throw new ArgumentException("negative size");
            _collX = x;
            _collY = y;
            _collWidth = width;
            _collHeight = height;
        }

        public void SetFrameSequence(int[] sequence)
        {
            if (sequence == null)
            {
                _sequence = null;
                _mask = null;
                return;
            }
            if (sequence.Length == 0) throw new ArgumentException("empty sequence");
            int max = _rows * _cols - 1;
            foreach (int v in sequence)
                if (v > max || v < 0) throw new IndexOutOfRangeException("frame index outside the sheet");
            _sequence = sequence;
            _frame = 0;
            _mask = null;
        }

        public int GetFrame() { return _frame; }

        public int GetFrameSequenceLength()
        {
            return _sequence == null ? _rows * _cols : _sequence.Length;
        }

        public void SetFrame(int frame)
        {
            if (frame < 0 || frame >= GetFrameSequenceLength()) throw new IndexOutOfRangeException("frame");
            _frame = frame;
            _mask = null;
        }

        public void NextFrame()
        {
            _frame = _frame == GetFrameSequenceLength() - 1 ? 0 : _frame + 1;
            _mask = null;
        }

        public void PrevFrame()
        {
            _frame = _frame == 0 ? GetFrameSequenceLength() - 1 : _frame - 1;
            _mask = null;
        }

        public void SetImage(Image img, int frameWidth, int frameHeight)
        {
            if (img == null) throw new ArgumentNullException("img");
            if (img.Width % frameWidth != 0 || img.Height % frameHeight != 0)
                throw new ArgumentException("image is not a whole number of frames");
            int oldW = GetWidth(), oldH = GetHeight();
            int oldFrames = _rows * _cols;
            SetSize(frameWidth, frameHeight);
            _img = img;
            _mask = null;
            _cols = img.Width / frameWidth;
            _rows = img.Height / frameHeight;
            if (_rows * _cols < oldFrames)
            {
                _sequence = null;
                _frame = 0;
            }
            if (frameWidth != oldW || frameHeight != oldH)
            {
                DefineCollisionRectangle(0, 0, frameWidth, frameHeight);
                // Keep the reference pixel where it was on screen.
                int ox, oy, nx, ny;
                MapPoint(_transform, _refX, _refY, oldW, oldH, out ox, out oy);
                MapPoint(_transform, _refX, _refY, frameWidth, frameHeight, out nx, out ny);
                Move(ox - nx, oy - ny);
            }
        }

        public override void Paint(Graphics g)
        {
            if (!IsVisible()) return;
            int f = CurrentFrame();
            int w = GetWidth(), h = GetHeight();

            // Cull sprites entirely outside the clip before touching the pixel blitter.
            // Games keep many entities just off screen (spawns, dead enemies, scroll
            // buffers); skipping them avoids per-call setup and bounds work each frame.
            bool swapped = _transform == TRANS_MIRROR_ROT270 || _transform == TRANS_ROT90 ||
                           _transform == TRANS_ROT270 || _transform == TRANS_MIRROR_ROT90;
            int dw = swapped ? h : w;
            int dh = swapped ? w : h;
            int sx = GetX() + g.TranslateX;
            int sy = GetY() + g.TranslateY;
            if (sx + dw <= g.RawClipX || sx >= g.RawClipX + g.RawClipW ||
                sy + dh <= g.RawClipY || sy >= g.RawClipY + g.RawClipH) return;

            int fx = w * (f % _cols), fy = h * (f / _cols);
            g.DrawRegion(_img, fx, fy, w, h, _transform, GetX(), GetY(), Graphics.TOP | Graphics.LEFT);
        }

        public int GetRawFrameCount() { return _cols * _rows; }

        public void SetTransform(int transform)
        {
            if (_transform == transform) return;
            int oldX, oldY, newX, newY;
            MapPoint(_transform, _refX, _refY, GetWidth(), GetHeight(), out oldX, out oldY);
            MapPoint(transform, _refX, _refY, GetWidth(), GetHeight(), out newX, out newY);
            Move(oldX - newX, oldY - newY);
            _transform = transform;
            _mask = null;
        }
    }
}
