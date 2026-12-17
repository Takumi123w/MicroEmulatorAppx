using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics.Imaging;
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

        // The back sensor is mounted sideways, so frames and stills come out rotated 90 degrees counter-clockwise.
        // Turn the back preview clockwise by 90 degrees and the front camera by 180 degrees relative to it (270 degrees).
        private const double PreviewRotationDegrees = 90;
        private const double FrontPreviewRotationDegrees = 270;

        private readonly CoreDispatcher _dispatcher;
        private readonly Grid _overlay;
        private readonly FrameworkElement _screen;
        private readonly Action<bool> _onActiveChanged;
        private readonly object _gate = new object();

        private MediaCapture _capture;
        private CaptureElement _preview;
        private bool _previewing;
        private bool _switching;
        private CameraVideoControl _activeCam;
        private bool _front;   // false = back camera (default), true = front camera

        public UwpCameraSink(CoreDispatcher dispatcher, Grid overlay, FrameworkElement screen, Action<bool> onActiveChanged = null)
        {
            _dispatcher = dispatcher;
            _overlay = overlay;
            _screen = screen;
            _onActiveChanged = onActiveChanged;
        }

        private void NotifyActive(bool active)
        {
            if (_onActiveChanged == null) return;
            var _ = OnUi(() => _onActiveChanged(active));
        }

        // Switches between the back and front camera. If a preview is running, it restarts on the new camera.
        // Returns true when the front camera is now selected.
        public bool ToggleFacing()
        {
            bool front;
            CameraVideoControl cam;
            bool running;
            lock (_gate)
            {
                front = _front;
                cam = _activeCam;
                running = _capture != null;
                if (!running || _switching || cam == null) return front;
                _front = !_front;
                front = _front;
                _switching = true;
            }
            // Runs off the UI thread: Close and Open wait for WinRT operations.
            Task.Run(() =>
            {
                try
                {
                    Close(cam);
                    Open(cam);
                }
                catch (CameraException ex)
                {
                    Vm.Log("[Camera] switch failed: " + ex.Message);
                }
                finally
                {
                    bool active;
                    lock (_gate)
                    {
                        _switching = false;
                        active = _capture != null;
                        if (!active) _front = false;
                    }
                    NotifyActive(active);
                }
            });
            return front;
        }

        public void Open(CameraVideoControl cam)
        {
            lock (_gate)
            {
                _activeCam = cam;
                if (_capture == null)
                {
                    var mc = new MediaCapture();
                    var settings = new MediaCaptureInitializationSettings
                    {
                        StreamingCaptureMode = StreamingCaptureMode.Video
                    };
                    // The back camera is the default and is opened exactly as before. Only the front camera needs a lookup.
                    if (_front) settings.VideoDeviceId = FindFrontCameraId();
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
            NotifyActive(true);
        }

        public void Apply(CameraVideoControl cam)
        {
            ApplyLayout(cam);
        }

        public byte[] Snapshot(CameraVideoControl cam, string options)
        {
            MediaCapture mc;
            bool front;
            lock (_gate)
            {
                mc = _capture;
                front = _front;
            }
            if (mc == null) throw new CameraException("camera is not started");

            using (var stream = new InMemoryRandomAccessStream())
            {
                Wait(mc.CapturePhotoToStreamAsync(ImageEncodingProperties.CreateJpeg(), stream).AsTask(), "capture");
                stream.Seek(0);
                // Task.Run keeps the awaits off the UI thread, which is where the MIDlet is running.
                return WaitResult(Task.Run(() => RotateJpegClockwiseAsync(stream, front ? BitmapRotation.Clockwise270Degrees : BitmapRotation.Clockwise90Degrees)), "rotate photo");
            }
        }

        public void Close(CameraVideoControl cam)
        {
            MediaCapture mc;
            CaptureElement preview;
            bool wasPreviewing;
            bool switching;
            lock (_gate)
            {
                mc = _capture;
                preview = _preview;
                wasPreviewing = _previewing;
                switching = _switching;
                _capture = null;
                _preview = null;
                _previewing = false;
                if (!switching)
                {
                    _activeCam = null;
                    _front = false;
                }
            }
            if (mc == null)
            {
                if (!switching) NotifyActive(false);
                return;
            }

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
            if (!switching) NotifyActive(false);
        }

        // Places the preview over the emulator screen. The game's coordinates are scaled by the
        // screen image's on-screen size; the image is letterboxed inside its own bounds.
        private void ApplyLayout(CameraVideoControl cam)
        {
            CaptureElement preview;
            bool front;
            lock (_gate)
            {
                preview = _preview;
                front = _front;
            }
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

                // Lay the preview out with width and height swapped, centred on the camera box, then rotate
                // it about its centre so it fills the box.
                double boxW = Math.Max(0, cam.Width * scale);
                double boxH = Math.Max(0, cam.Height * scale);
                double centreX = origin.X + offX + (cam.X * scale) + boxW / 2;
                double centreY = origin.Y + offY + (cam.Y * scale) + boxH / 2;
                preview.Width = boxH;
                preview.Height = boxW;
                preview.Margin = new Thickness(centreX - boxH / 2, centreY - boxW / 2, 0, 0);
                preview.RenderTransformOrigin = new Point(0.5, 0.5);
                preview.RenderTransform = new RotateTransform { Angle = front ? FrontPreviewRotationDegrees : PreviewRotationDegrees };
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

        // Like Wait, but returns the operation's result.
        private static T WaitResult<T>(Task<T> task, string what)
        {
            Wait(task, what);
            return task.Result;
        }

        // Rotates a JPEG clockwise by the requested quarter-turn and returns the new JPEG bytes.
        private static async Task<byte[]> RotateJpegClockwiseAsync(IRandomAccessStream source, BitmapRotation rotation)
        {
            BitmapDecoder decoder = await BitmapDecoder.CreateAsync(source).AsTask().ConfigureAwait(false);
            var transform = new BitmapTransform { Rotation = rotation };
            PixelDataProvider pixels = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                transform,
                ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage).AsTask().ConfigureAwait(false);

            using (var output = new InMemoryRandomAccessStream())
            {
                BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output).AsTask().ConfigureAwait(false);
                // Turned 90 degrees, so the width and height swap.
                encoder.SetPixelData(
                    BitmapPixelFormat.Bgra8,
                    BitmapAlphaMode.Premultiplied,
                    decoder.PixelHeight,
                    decoder.PixelWidth,
                    decoder.DpiX,
                    decoder.DpiY,
                    pixels.DetachPixelData());
                await encoder.FlushAsync().AsTask().ConfigureAwait(false);

                output.Seek(0);
                using (var net = output.AsStreamForRead())
                using (var ms = new MemoryStream())
                {
                    await net.CopyToAsync(ms).ConfigureAwait(false);
                    return ms.ToArray();
                }
            }
        }

        // Id of the front camera. Throws CameraException when there is none, so the app gets a MediaException
        // instead of silently using the back camera.
        private static string FindFrontCameraId()
        {
            var all = WaitResult(
                Windows.Devices.Enumeration.DeviceInformation.FindAllAsync(
                    Windows.Devices.Enumeration.DeviceClass.VideoCapture).AsTask(),
                "camera list");
            if (all != null)
            {
                foreach (var d in all)
                {
                    if (d.EnclosureLocation != null &&
                        d.EnclosureLocation.Panel == Windows.Devices.Enumeration.Panel.Front)
                        return d.Id;
                }
            }
            throw new CameraException("no front camera on this device");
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
