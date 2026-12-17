// JSR-135 camera: javax.microedition.media.control.VideoControl backed by a host camera sink.
// The interpreter calls CameraVideoControl through Libraries; the platform (UWP) supplies ICameraSink.
using System;

namespace MicroEmu.Media
{
    /// <summary>A camera failure. The interpreter maps it to javax.microedition.media.MediaException.</summary>
    public sealed class CameraException : Exception
    {
        public CameraException(string message) : base(message) { }
    }

    /// <summary>Host side of the camera. Implemented per platform.</summary>
    public interface ICameraSink
    {
        /// <summary>Acquire the device and show the preview. Throws CameraException when there is no usable camera.</summary>
        void Open(CameraVideoControl cam);

        /// <summary>Re-apply location, size and visibility after the game changed them.</summary>
        void Apply(CameraVideoControl cam);

        /// <summary>Capture one still as JPEG bytes.</summary>
        byte[] Snapshot(CameraVideoControl cam, string options);

        /// <summary>Stop the preview and release the device.</summary>
        void Close(CameraVideoControl cam);
    }

    public sealed class NullCameraSink : ICameraSink
    {
        public void Open(CameraVideoControl cam) { throw new CameraException("no camera on this device"); }
        public void Apply(CameraVideoControl cam) { }
        public byte[] Snapshot(CameraVideoControl cam, string options) { throw new CameraException("no camera on this device"); }
        public void Close(CameraVideoControl cam) { }
    }

    public static class CameraBridge
    {
        public static ICameraSink Sink = new NullCameraSink();

        /// <summary>True for capture://image, capture://video and other capture:// locators.</summary>
        public static bool IsCaptureLocator(string locator)
        {
            return locator != null && locator.StartsWith("capture://", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>VideoControl for a capture:// player. Geometry is in game-screen pixels.</summary>
    public sealed class CameraVideoControl : IControl
    {
        public const int DefaultSourceWidth = 640;
        public const int DefaultSourceHeight = 480;

        private readonly ICameraSink _sink;
        private bool _open;

        public int X { get; private set; }
        public int Y { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public bool Visible { get; private set; }
        public bool FullScreen { get; private set; }

        public CameraVideoControl(ICameraSink sink)
        {
            _sink = sink ?? new NullCameraSink();
            Visible = true;
            Width = MicroEmu.Lcdui.Displayable.ScreenWidth;
            Height = MicroEmu.Lcdui.Displayable.ScreenHeight;
        }

        public bool IsOpen { get { return _open; } }

        // Called by Player.Start.
        public void Open()
        {
            if (_open) return;
            _sink.Open(this);
            _open = true;
        }

        // Called by Player.Stop and Player.Close.
        public void Close()
        {
            if (!_open) return;
            _open = false;
            _sink.Close(this);
        }

        public void SetLocation(int x, int y)
        {
            X = x; Y = y;
            Apply();
        }

        public void SetSize(int width, int height)
        {
            if (width < 0 || height < 0) throw new ArgumentException("negative size");
            Width = width; Height = height;
            Apply();
        }

        public void SetFullScreen(bool fullScreen)
        {
            FullScreen = fullScreen;
            if (fullScreen)
            {
                X = 0; Y = 0;
                Width = MicroEmu.Lcdui.Displayable.ScreenWidth;
                Height = MicroEmu.Lcdui.Displayable.ScreenHeight;
            }
            Apply();
        }

        public void SetVisible(bool visible)
        {
            Visible = visible;
            Apply();
        }

        public int SourceWidth { get { return DefaultSourceWidth; } }
        public int SourceHeight { get { return DefaultSourceHeight; } }

        public byte[] Snapshot(string options)
        {
            if (!_open) throw new CameraException("camera is not started");
            return _sink.Snapshot(this, options);
        }

        private void Apply()
        {
            if (_open) _sink.Apply(this);
        }
    }
}
