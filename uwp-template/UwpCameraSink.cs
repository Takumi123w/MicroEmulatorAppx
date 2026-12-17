using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using MicroEmu.Interp;
using MicroEmu.Media;

namespace LumiaApp
{
    // Host camera for JSR-135 capture:// players, built on Windows.Media.Capture.
    // The preview is a CaptureElement laid over the emulator screen, positioned in game-screen
    // pixels mapped through the screen image's current scale. Snapshots are JPEG stills.
    // One physical camera is shared; closing any capture player releases it.
    internal sealed class UwpCameraSink : ICameraSink
    {
        private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(15);

        private readonly CoreDispatcher _dispatcher;
        private readonly Grid _overlay;
        private readonly FrameworkElement _screen;
        private readonly object _gate = new object();

        private MediaCapture _capture;
        private CaptureElement _preview;
        private bool _previewing;

        public UwpCameraSink(CoreDispatcher dispatcher, Grid overlay, FrameworkElement screen)
        {
            _dispatcher = dispatcher;
            _overlay = overlay;
            _screen = screen;
        }

        public void Open(CameraVideoControl cam)
        {
            lock (_gate)
            {
                if (_capture == null)
                {
                    var mc = new MediaCapture();
                    var settings = new MediaCaptureInitializationSettings
                    {
                        StreamingCaptureMode = StreamingCaptureMode.Video
                    };
                    Wait(mc.InitializeAsync(settings).AsTask(), "camera init");
                    _capture = mc;
                }

                if (_preview == null)
                {
                    var mc = _capture;
                    Wait(OnUi(() =>
                    {
                        _preview = new CaptureElement
                        {
                            HorizontalAlignment = HorizontalAlignment.Left,
                            VerticalAlignment = VerticalAlignment.Top,
                            Stretch = Stretch.Fill
                        };
                        _preview.Source = mc;
                        _overlay.Children.Add(_preview);
                    }), "camera preview");
                }

                if (!_previewing)
                {
                    Wait(_capture.StartPreviewAsync().AsTask(), "start preview");
                    _previewing = true;
                }
            }
            ApplyLayout(cam);
        }

        public void Apply(CameraVideoControl cam)
        {
            ApplyLayout(cam);
        }

        public byte[] Snapshot(CameraVideoControl cam, string options)
        {
            MediaCapture mc;
            lock (_gate) mc = _capture;
            if (mc == null) throw new CameraException("camera is not started");

            using (var stream = new InMemoryRandomAccessStream())
            {
                Wait(mc.CapturePhotoToStreamAsync(ImageEncodingProperties.CreateJpeg(), stream).AsTask(), "capture");
                stream.Seek(0);
                using (var net = stream.AsStreamForRead())
                using (var ms = new MemoryStream())
                {
                    net.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        public void Close(CameraVideoControl cam)
        {
            MediaCapture mc;
            CaptureElement preview;
            bool wasPreviewing;
            lock (_gate)
            {
                mc = _capture;
                preview = _preview;
                wasPreviewing = _previewing;
                _capture = null;
                _preview = null;
                _previewing = false;
            }
            if (mc == null) return;

            try
            {
                if (wasPreviewing) Wait(mc.StopPreviewAsync().AsTask(), "stop preview");
            }
            catch (CameraException ex)
            {
                Vm.Log("[Camera] " + ex.Message);
            }

            try
            {
                Wait(OnUi(() =>
                {
                    if (preview == null) return;
                    preview.Source = null;
                    _overlay.Children.Remove(preview);
                }), "remove preview");
            }
            catch (CameraException ex)
            {
                Vm.Log("[Camera] " + ex.Message);
            }

            mc.Dispose();
        }

        // Places the preview over the emulator screen. The game's coordinates are scaled by the
        // screen image's on-screen size; the image is letterboxed inside its own bounds.
        private void ApplyLayout(CameraVideoControl cam)
        {
            CaptureElement preview;
            lock (_gate) preview = _preview;
            if (preview == null) return;

            Wait(OnUi(() =>
            {
                double sw = MicroEmu.Lcdui.Displayable.ScreenWidth;
                double sh = MicroEmu.Lcdui.Displayable.ScreenHeight;
                double aw = _screen.ActualWidth;
                double ah = _screen.ActualHeight;
                double scale = 1;
                double offX = 0, offY = 0;
                if (sw > 0 && sh > 0 && aw > 0 && ah > 0)
                {
                    scale = Math.Min(aw / sw, ah / sh);
                    offX = (aw - sw * scale) / 2;
                    offY = (ah - sh * scale) / 2;
                }

                Point origin = _screen.TransformToVisual(_overlay).TransformPoint(new Point(0, 0));
                preview.Margin = new Thickness(origin.X + offX + cam.X * scale, origin.Y + offY + cam.Y * scale, 0, 0);
                preview.Width = Math.Max(0, cam.Width * scale);
                preview.Height = Math.Max(0, cam.Height * scale);
                preview.Visibility = cam.Visible ? Visibility.Visible : Visibility.Collapsed;
            }), "camera layout");
        }

        // Runs on the UI thread. Returns a task that completes when the action has run.
        private Task OnUi(Action action)
        {
            if (_dispatcher == null || _dispatcher.HasThreadAccess)
            {
                action();
                return Task.FromResult(true);
            }
            var tcs = new TaskCompletionSource<bool>();
            var ignored = _dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                try
                {
                    action();
                    tcs.SetResult(true);
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });
            return tcs.Task;
        }

        // Blocks the interpreter thread until a WinRT operation finishes, and turns failures into CameraException.
        private static void Wait(Task task, string what)
        {
            try
            {
                if (!task.Wait(WaitLimit)) throw new CameraException(what + " timed out");
            }
            catch (AggregateException ae)
            {
                Exception inner = ae.InnerException ?? ae;
                throw new CameraException(what + " failed: " + inner.Message);
            }
        }
    }
}
