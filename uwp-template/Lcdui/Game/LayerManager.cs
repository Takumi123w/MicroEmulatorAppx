// Port of javax.microedition.lcdui.game.LayerManager: an ordered list of layers painted through
// a view window. Layer 0 is on top, as in MIDP.
using System;
using System.Collections.Generic;

namespace MicroEmu.Lcdui.Game
{
    public class LayerManager
    {
        // Unbounded view, as MIDP's Integer.MAX_VALUE, kept small enough for clip arithmetic.
        private const int Unbounded = 1 << 29;

        private readonly List<Layer> _layers = new List<Layer>();
        private int _viewX, _viewY, _viewW = Unbounded, _viewH = Unbounded;

        public void Append(Layer layer)
        {
            if (layer == null) throw new ArgumentNullException("layer");
            _layers.Add(layer);
        }

        public Layer GetLayerAt(int index)
        {
            if (index < 0 || index >= _layers.Count) throw new ArgumentOutOfRangeException("index");
            return _layers[index];
        }

        public int GetSize() { return _layers.Count; }

        public void Insert(Layer layer, int index)
        {
            if (layer == null) throw new ArgumentNullException("layer");
            if (index < 0 || index > _layers.Count) throw new ArgumentOutOfRangeException("index");
            _layers.Insert(index, layer);
        }

        public void Remove(Layer layer)
        {
            if (layer == null) throw new ArgumentNullException("layer");
            _layers.Remove(layer);
        }

        public void SetViewWindow(int x, int y, int width, int height)
        {
            if (width < 0 || height < 0) throw new ArgumentException("negative view size");
            _viewX = x;
            _viewY = y;
            _viewW = width;
            _viewH = height;
        }

        public void Paint(Graphics g, int x, int y)
        {
            if (g == null) throw new ArgumentNullException("g");
            int clipX = g.ClipX, clipY = g.ClipY, clipW = g.ClipWidth, clipH = g.ClipHeight;
            g.Translate(x - _viewX, y - _viewY);
            g.ClipRect(_viewX, _viewY, _viewW, _viewH);
            for (int i = _layers.Count - 1; i >= 0; i--)
            {
                Layer layer = _layers[i];
                if (layer.IsVisible()) layer.Paint(g);
            }
            g.Translate(-(x - _viewX), -(y - _viewY));
            g.SetClip(clipX, clipY, clipW, clipH);
        }
    }
}
