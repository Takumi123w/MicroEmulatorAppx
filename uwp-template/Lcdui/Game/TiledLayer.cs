// Port of javax.microedition.lcdui.game.TiledLayer. Cell values: 0 is empty, n > 0 is static tile n
// (1-based, row-major in the tile set), and n < 0 is animated tile -n (see CreateAnimatedTile).
using System;

namespace MicroEmu.Lcdui.Game
{
    public class TiledLayer : Layer
    {
        private readonly int _rows;
        private readonly int _cols;
        private Image _img;
        private int _tileWidth;
        private int _tileHeight;
        private int _numStaticTiles;
        private int[,] _tiles;
        private int[] _animatedTiles = new int[5];
        private int _numAnimatedTiles;

        public TiledLayer(int cols, int rows, Image img, int tileWidth, int tileHeight)
            : base(0, 0, cols * tileWidth, rows * tileHeight, true)
        {
            if (img == null) throw new ArgumentNullException("img");
            if (cols <= 0 || rows <= 0 || tileHeight <= 0 || tileWidth <= 0) throw new ArgumentException("bad size");
            if (img.Width % tileWidth != 0 || img.Height % tileHeight != 0) throw new ArgumentException("image is not a whole number of tiles");
            _img = img;
            _cols = cols;
            _rows = rows;
            _tileWidth = tileWidth;
            _tileHeight = tileHeight;
            _numStaticTiles = (img.Width / tileWidth) * (img.Height / tileHeight);
            _tiles = new int[rows, cols];
        }

        public int CreateAnimatedTile(int staticTileIndex)
        {
            if (staticTileIndex < 0 || staticTileIndex > _numStaticTiles) throw new IndexOutOfRangeException("staticTileIndex");
            if (_numAnimatedTiles == _animatedTiles.Length)
            {
                var grown = new int[_numAnimatedTiles + 6];
                Array.Copy(_animatedTiles, grown, _numAnimatedTiles);
                _animatedTiles = grown;
            }
            _animatedTiles[_numAnimatedTiles] = staticTileIndex;
            _numAnimatedTiles++;
            return -_numAnimatedTiles;
        }

        public int GetAnimatedTile(int index)
        {
            int i = -index - 1;
            if (i < 0 || i >= _numAnimatedTiles) throw new IndexOutOfRangeException("index");
            return _animatedTiles[i];
        }

        public void SetAnimatedTile(int index, int staticTileIndex)
        {
            int i = -index - 1;
            if (i < 0 || i >= _numAnimatedTiles) throw new IndexOutOfRangeException("index");
            if (staticTileIndex < 0 || staticTileIndex > _numStaticTiles) throw new IndexOutOfRangeException("staticTileIndex");
            _animatedTiles[i] = staticTileIndex;
        }

        public int GetCell(int col, int row)
        {
            CheckCell(col, row);
            return _tiles[row, col];
        }

        public void SetCell(int col, int row, int index)
        {
            CheckCell(col, row);
            CheckIndex(index);
            _tiles[row, col] = index;
        }

        public void SetStaticTileSet(Image image, int tileWidth, int tileHeight)
        {
            if (image == null) throw new ArgumentNullException("image");
            if (tileHeight <= 0 || tileWidth <= 0) throw new ArgumentException("bad tile size");
            if (image.Width % tileWidth != 0 || image.Height % tileHeight != 0) throw new ArgumentException("image is not a whole number of tiles");
            int newNumStatic = (image.Width / tileWidth) * (image.Height / tileHeight);
            SetSize(_cols * tileWidth, _rows * tileHeight);
            _img = image;
            _tileWidth = tileWidth;
            _tileHeight = tileHeight;
            if (newNumStatic >= _numStaticTiles)
            {
                _numStaticTiles = newNumStatic;
                return;
            }
            // Fewer tiles: animated tiles refer to indexes that no longer exist, so they are dropped
            // and every cell is cleared, as in MIDP.
            _numStaticTiles = newNumStatic;
            _animatedTiles = new int[5];
            _numAnimatedTiles = 0;
            FillCells(0, 0, _cols, _rows, 0);
        }

        public void FillCells(int col, int row, int numCols, int numRows, int index)
        {
            if (numCols < 0 || numRows < 0) throw new ArgumentException("negative size");
            if (row < 0 || col < 0 || col + numCols > _cols || row + numRows > _rows)
                throw new IndexOutOfRangeException("cells outside the layer");
            CheckIndex(index);
            for (int r = row; r < row + numRows; r++)
                for (int c = col; c < col + numCols; c++)
                    _tiles[r, c] = index;
        }

        public int GetColumns() { return _cols; }

        public int GetRows() { return _rows; }

        public int GetCellWidth() { return _tileWidth; }

        public int GetCellHeight() { return _tileHeight; }

        private void CheckCell(int col, int row)
        {
            if (col < 0 || col >= _cols || row < 0 || row >= _rows) throw new IndexOutOfRangeException("cell outside the layer");
        }

        private void CheckIndex(int index)
        {
            if (-index - 1 >= _numAnimatedTiles || index > _numStaticTiles) throw new IndexOutOfRangeException("tile index");
        }

        // The static tile (1-based, 0 = empty) shown by a cell, resolving animated tiles.
        internal int StaticTileAt(int col, int row)
        {
            int tile = _tiles[row, col];
            if (tile < 0) tile = GetAnimatedTile(tile);
            return tile;
        }

        // True when the cell at layer-relative pixel (px, py) is drawn with an opaque pixel.
        internal bool OpaqueAt(int px, int py)
        {
            if (px < 0 || py < 0 || px >= _cols * _tileWidth || py >= _rows * _tileHeight) return false;
            int tile = StaticTileAt(px / _tileWidth, py / _tileHeight);
            if (tile == 0) return false;
            int imgCols = _img.Width / _tileWidth;
            int sx = _tileWidth * ((tile - 1) % imgCols) + px % _tileWidth;
            int sy = _tileHeight * ((tile - 1) / imgCols) + py % _tileHeight;
            return (_img.Pixels[sy * _img.Width + sx] >> 24) != 0;
        }

        private static int FloorDiv(int a, int b)
        {
            int q = a / b;
            int r = a % b;
            if (r != 0 && (r < 0)) q--;
            return q;
        }

        private static int CeilDiv(int a, int b)
        {
            int q = a / b;
            int r = a % b;
            if (r != 0 && (r > 0)) q++;
            return q;
        }

        public override void Paint(Graphics g)
        {
            if (!IsVisible()) return;
            int x = GetX();
            int y = GetY();
            int tW = _tileWidth;
            int tH = _tileHeight;
            int clipX = g.ClipX, clipY = g.ClipY, clipW = g.ClipWidth, clipH = g.ClipHeight;
            int c0 = Math.Max(0, FloorDiv(clipX - x, tW));
            int c1 = Math.Min(_cols, CeilDiv(clipX + clipW - x, tW));
            int r0 = Math.Max(0, FloorDiv(clipY - y, tH));
            int r1 = Math.Min(_rows, CeilDiv(clipY + clipH - y, tH));
            int imgCols = _img.Width / tW;
            int anchor = Graphics.LEFT | Graphics.TOP;
            for (int r = r0; r < r1; r++)
            {
                int dy = y + r * tH;
                for (int c = c0; c < c1; c++)
                {
                    int tile = StaticTileAt(c, r);
                    if (tile == 0) continue;
                    tile--;
                    int xSrc = tW * (tile % imgCols);
                    int ySrc = (tile / imgCols) * tH;
                    g.DrawRegion(_img, xSrc, ySrc, tW, tH, Sprite.TRANS_NONE, x + c * tW, dy, anchor);
                }
            }
        }
    }
}
