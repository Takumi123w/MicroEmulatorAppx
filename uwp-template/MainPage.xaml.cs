using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.UI.StartScreen;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;
using MicroEmu.Interp;
using MicroEmu.Io;
using MicroEmu.Jar;
using MicroEmu.Lcdui;
using Windows.System;

namespace LumiaApp
{
    public sealed partial class MainPage : Page
    {
        private WriteableBitmap _bitmap;
        private Stream _bitmapPixelStream;
        private long _framesPresented;
        // Per-second timing sums for the overlay (UI thread only).
        private double _tickLogicMs, _tickRenderMs, _copyMs;
        private int _tickCount;
        private long _statFrames, _statNative, _statCallbacks, _statFramesAtCopyReset;
        private System.Diagnostics.Stopwatch _statClock;
        private readonly System.Diagnostics.Stopwatch _tickSw = new System.Diagnostics.Stopwatch();
        private readonly System.Diagnostics.Stopwatch _copySw = new System.Diagnostics.Stopwatch();
        private DispatcherTimer _tickTimer;
        // Presentation clock. Ticker/alert time must follow real elapsed time, not a
        // hardcoded per-tick value, now that the display is refreshed far more often.
        // A Stopwatch is monotonic and high-resolution (DateTime.UtcNow only ticks every
        // ~15 ms on Windows, which would make these short intervals very uneven).
        private System.Diagnostics.Stopwatch _tickClock;

        private byte[] _jarData;
        private JarInfo _jarInfo;
        private readonly System.Text.StringBuilder _logBuilder = new System.Text.StringBuilder();
        private readonly object _logLock = new object();
        private bool _hasLogError;
        private readonly List<RecentJarEntry> _recentJars = new List<RecentJarEntry>();

        private sealed class RecentJarEntry
        {
            public string FileName;
            public string DisplayName;
            public string StoredFile;
            public string IconFile;
            public string Version;
        }

        private sealed class JarLaunchSettings
        {
            public int MidletIndex = 0;
            public int Width = 240;
            public int Height = 320;
            public double Scale = 1.0;
            public string Keypad = "keep";
            // Dual core: interpreted threads run in parallel. Off restores the single-thread GIL.
            public bool DualCore = true;
        }

        private RecentJarEntry _settingsEntry;
        private string _pendingTileJar;
        private StorageFile _pendingFile;
        private bool _screenPointerDown;
        private int _lastPointerX;
        private int _lastPointerY;
        private readonly UwpMediaSink _mediaSink;
        private byte[] _frameBytes;
        private Displayable _lastCmdDisplayable;
        private string _lastCmdSig;
        private volatile bool _logOverlayOpen;
        private object _activeTextInput;
        private SoftKeyboard _softKeyboard;
        private volatile bool _midletStopped;
        private volatile int _launchGeneration;

        private enum InputKind
        {
            KeyDown,
            KeyUp,
            PointerDown,
            PointerMove,
            PointerUp,
            Command
        }

        private struct InputEvent
        {
            public InputKind Kind;
            public int A;
            public int B;
            public Command Cmd;
            public Displayable Target;
            public int Generation;
        }

        private readonly object _inputLock = new object();
        private readonly List<InputEvent> _inputQueue = new List<InputEvent>();
        private bool _inputWorkerRunning;

        private const string JitOverlaySettingKey = "MicroEmu_JitOverlayEnabled";
        private bool _jitOverlayEnabled = false;
        private bool _syncingJitOverlayToggle;

        private void LoadJitOverlaySetting()
        {
            try
            {
                object val = ApplicationData.Current.LocalSettings.Values[JitOverlaySettingKey];
                if (val is bool b) _jitOverlayEnabled = b;
            }
            catch { }
            ApplyJitOverlayVisibility();
        }

        private void ApplyJitOverlayVisibility()
        {
            if (JitStatusOverlay != null)
                JitStatusOverlay.Visibility = _jitOverlayEnabled ? Visibility.Visible : Visibility.Collapsed;
            if (TglJitOverlay != null)
            {
                _syncingJitOverlayToggle = true;
                TglJitOverlay.IsOn = _jitOverlayEnabled;
                _syncingJitOverlayToggle = false;
            }
        }

        private void TglJitOverlay_Toggled(object sender, RoutedEventArgs e)
        {
            if (_syncingJitOverlayToggle || TglJitOverlay == null) return;
            _jitOverlayEnabled = TglJitOverlay.IsOn;
            try { ApplicationData.Current.LocalSettings.Values[JitOverlaySettingKey] = _jitOverlayEnabled; }
            catch { }
            ApplyJitOverlayVisibility();
        }

        private void UpdateJitStatusOverlay()
        {
            if (!_jitOverlayEnabled || TxtJitStatus == null) return;
            try
            {
                bool isNative = NativeThumb2Bridge.IsAvailable;
                long frames = System.Threading.Interlocked.Read(ref _framesPresented);
                long native = NativeThumb2Bridge.NativeCallCount;
                long cbs = NativeThumb2Bridge.CallbackCount;
                if (_statClock == null) _statClock = System.Diagnostics.Stopwatch.StartNew();
                double secs = _statClock.Elapsed.TotalSeconds;
                _statClock.Restart();
                double fps = 0, nat = 0, cb = 0;
                double logicAvg = 0, renderAvg = 0, copyAvg = 0;
                if (secs > 0.05)
                {
                    fps = (frames - _statFrames) / secs;
                    nat = (native - _statNative) / secs;
                    cb = (cbs - _statCallbacks) / secs;
                    _statFrames = frames; _statNative = native; _statCallbacks = cbs;
                    if (_tickCount > 0)
                    {
                        logicAvg = _tickLogicMs / _tickCount;
                        renderAvg = _tickRenderMs / _tickCount;
                    }
                    long copies = frames - _statFramesAtCopyReset;
                    if (copies > 0) copyAvg = _copyMs / copies;
                    _tickLogicMs = 0; _tickRenderMs = 0; _tickCount = 0; _copyMs = 0;
                    _statFramesAtCopyReset = frames;
                }
                TxtJitStatus.Text =
                    "JIT native: " + (isNative ? "ON" : "OFF") + "  [" + NativeThumb2Bridge.Status + "]" +
                    "  cores=" + Environment.ProcessorCount + " threads=" + (Vm.MultiCore ? "ON" : "OFF") + "\n" +
                    "backend=" + Jit.ActiveBackend +
                    "  compiled=" + Jit.CompiledCount +
                    " thumb2=" + Jit.Thumb2CompiledCount +
                    " regIR=" + Jit.RegCompiledCount +
                    " expr=" + Jit.ExprCompiledCount +
                    " failed=" + Jit.FailedCount + "\n" +
                    "FPS=" + fps.ToString("0.0") +
                    "  native/s=" + nat.ToString("0") +
                    "  callbacks/s=" + cb.ToString("0") + "\n" +
                    "logic=" + logicAvg.ToString("0.0") + "ms" +
                    " render=" + renderAvg.ToString("0.0") + "ms" +
                    " copy=" + copyAvg.ToString("0.0") + "ms";
            }
            catch (Exception ex)
            {
                TxtJitStatus.Text = "JIT status error: " + ex.GetType().Name + ": " + ex.Message;
            }
        }

        public MainPage()
        {
            this.InitializeComponent();
            // Backend selection: JitBackend.Auto (default) uses the Thumb-2 JIT when available.
            MicroEmu.Interp.Jit.PreferredBackend = MicroEmu.Interp.JitBackend.Auto;
            Connector.UiThreadId = System.Environment.CurrentManagedThreadId;
            _mediaSink = new UwpMediaSink(Dispatcher, AudioHostGrid);
            MicroEmu.Media.Manager.Sink = _mediaSink;
            MicroEmu.Media.CameraBridge.Sink = new UwpCameraSink(Dispatcher, CameraHostGrid, ScreenImage, active =>
            {
                if (BtnSwitchCamera == null) return;
                BtnSwitchCamera.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                if (!active) BtnSwitchCamera.Content = "Cam: Back";
            });
            MicroEmu.Media.MicBridge.Sink = new UwpMicSink();
            Vm.LogSink = msg => AppendLog(msg, false);
            AppendLog("No jar loaded.\n", false);
            // The CLDC runtime written in Java (java.util, java.io, StringBuffer) ships as an embedded jar.
            JarClassLoader.RuntimeProvider = () => System.Reflection.IntrospectionExtensions
                .GetTypeInfo(typeof(MainPage)).Assembly.GetManifestResourceStream("MicroEmu.rt.jar");
            this.Loaded += MainPage_Loaded;
            this.KeyDown += Page_KeyDown;
            this.KeyUp += Page_KeyUp;

            // Always-on JIT status overlay: refreshed once a second.
            LoadJitOverlaySetting();
            var jitTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            jitTimer.Tick += (s, e) => UpdateJitStatusOverlay();
            jitTimer.Start();
            UpdateJitStatusOverlay();

            // Build the keypad here, after InitializeComponent has assigned the named elements.
            // Do not wire the checkbox events in XAML: IsChecked="True" raises Checked while the
            // XAML is still being parsed, before KeypadPanel exists, which used to crash on launch.
            try
            {
                KeypadPanel.Children.Add(VirtualKeypad.Build(OnVirtualKey));
                ChkKeypad.Checked += ChkKeypad_Changed;
                ChkKeypad.Unchecked += ChkKeypad_Changed;
                ChkKeypad_Changed(null, null);
            }
            catch (Exception)
            {
                // The keypad is optional; keep the emulator usable with the hardware keyboard.
                if (ChkKeypad != null) ChkKeypad.IsEnabled = false;
            }
            if (SoftKeyboardPanel != null)
            {
                _softKeyboard = new SoftKeyboard(
                    OnSoftKeyboardChar,
                    OnSoftKeyboardBackspace,
                    OnSoftKeyboardMoveCaret,
                    OnSoftKeyboardEnter,
                    HideTextInput);
                SoftKeyboardPanel.Children.Add(_softKeyboard.Root);
            }
            WireRecordStorePersistence();
            AlertType.PlaySoundHook = (type, disp) =>
            {
                int note = 72;
                int dur = 180;
                if (type == AlertType.ERROR) { note = 55; dur = 320; }
                else if (type == AlertType.WARNING) { note = 64; dur = 240; }
                else if (type == AlertType.ALARM) { note = 79; dur = 350; }
                else if (type == AlertType.CONFIRMATION) { note = 76; dur = 160; }
                MicroEmu.Media.Manager.PlayTone(note, dur, 75);
                return true;
            };
            Connector.FileRootDir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "files");
            Connector.OffUi(() => Connector.EnsureDefaultRoot());
            RestoreStorageRootsAsync();
            LoadRecentJars();
            RefreshRecentJarsUi();
        }

        private static string _currentRmsScope = "default";

        private static string SanitizeSegment(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s ?? "")
                sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.Length > 0 ? sb.ToString() : "app";
        }

        private static string ComputeRmsScope(JarInfo info, string fallbackName)
        {
            string midletClass = info != null && info.Midlets.Count > 0 ? info.Midlets[0].ClassName : (info != null ? info.MidletMainClass : "");
            string raw = (info != null ? (info.Name ?? "") : "") + "|" + (info != null ? (info.Vendor ?? "") : "") + "|" + (midletClass ?? "") + "|" + (fallbackName ?? "");
            uint hash = 2166136261u;
            foreach (char ch in raw)
            {
                hash ^= ch;
                hash *= 16777619u;
            }
            string prefix = SanitizeSegment(info != null && !string.IsNullOrEmpty(info.Name) ? info.Name : fallbackName);
            if (prefix.Length > 24) prefix = prefix.Substring(0, 24);
            return prefix + "_" + hash.ToString("x8");
        }

        private static string CurrentRmsDir()
        {
            string dir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "rms", _currentRmsScope);
            Directory.CreateDirectory(dir);
            return dir;
        }

        // RecordStores live in a per-JAR subfolder so different JARs with the same store name never overwrite each other.
        private static string RmsFile(string name)
        {
            return Path.Combine(CurrentRmsDir(), SanitizeSegment(name) + ".dat");
        }

        private static void WireRecordStorePersistence()
        {
            Directory.CreateDirectory(Path.Combine(ApplicationData.Current.LocalFolder.Path, "rms"));
            Rms.Load = name =>
            {
                try { return File.ReadAllBytes(RmsFile(name)); }
                catch (FileNotFoundException) { return null; }
                catch (DirectoryNotFoundException) { return null; }
            };
            Rms.Save = (name, data) =>
            {
                string path = RmsFile(name);
                if (data == null) { if (File.Exists(path)) File.Delete(path); }
                else File.WriteAllBytes(path, data);
            };
            Rms.ListPersisted = () =>
            {
                try
                {
                    string dir = CurrentRmsDir();
                    var files = Directory.GetFiles(dir, "*.dat");
                    var names = new string[files.Length];
                    for (int i = 0; i < files.Length; i++)
                        names[i] = Path.GetFileNameWithoutExtension(files[i]);
                    return names;
                }
                catch { return new string[0]; }
            };
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            string arg = e != null ? e.Parameter as string : null;
            if (!string.IsNullOrEmpty(arg) && arg.StartsWith("recent:", StringComparison.Ordinal))
            {
                _pendingTileJar = arg.Substring("recent:".Length);
            }
        }

        public void HandleActivationArgument(string arg)
        {
            if (string.IsNullOrEmpty(arg) || !arg.StartsWith("recent:", StringComparison.Ordinal)) return;
            string target = arg.Substring("recent:".Length);
            if (_tickTimer == null)
            {
                _pendingTileJar = target;
                return;
            }
            _pendingTileJar = null;
            _screenPointerDown = false;
            _logOverlayOpen = false;
            if (LogOverlay != null) LogOverlay.Visibility = Visibility.Collapsed;
            if (JarSettingsOverlay != null) JarSettingsOverlay.Visibility = Visibility.Collapsed;
            LaunchRecentByName(target);
        }

        public void HandleActivatedFile(StorageFile file)
        {
            if (file == null) return;
            if (_tickTimer == null)
            {
                _pendingFile = file;
                return;
            }
            _pendingFile = null;
            _pendingTileJar = null;
            _screenPointerDown = false;
            _logOverlayOpen = false;
            if (LogOverlay != null) LogOverlay.Visibility = Visibility.Collapsed;
            if (JarSettingsOverlay != null) JarSettingsOverlay.Visibility = Visibility.Collapsed;
            LoadStorageFileAsync(file);
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            _bitmap = new WriteableBitmap(MicroEmu.Lcdui.Displayable.ScreenWidth, MicroEmu.Lcdui.Displayable.ScreenHeight);
            ScreenImage.Source = _bitmap;
            Javax.LcduiDisplay.FrameReady += CopyFrameToBitmap;
            Javax.LcduiDisplay.TextInputRequested += OnTextInputRequested;
            Javax.LcduiDisplay.TextInputDismissed += OnTextInputDismissed;
            Javax.LcduiDisplay.SetCurrent(new MicroEmu.Lcdui.DemoScreen());
            RenderScreen();

            // 20 FPS presentation capped every game to ~20 FPS even when the interpreter
            // produced frames faster, which showed up as judder on W10M. Poll at display
            // rate; Display.Render() still skips the work (and the bitmap copy) when the
            // MIDlet has not requested a repaint.
            _tickTimer = new DispatcherTimer();
            _tickTimer.Interval = TimeSpan.FromMilliseconds(16);
            _tickTimer.Tick += TickTimer_Tick;
            _tickClock = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                Windows.UI.Core.SystemNavigationManager.GetForCurrentView().BackRequested += OnSystemBackRequested;
            }
            catch { }

            if (_pendingFile != null)
            {
                StorageFile file = _pendingFile;
                _pendingFile = null;
                _pendingTileJar = null;
                LoadStorageFileAsync(file);
            }
            else if (!string.IsNullOrEmpty(_pendingTileJar))
            {
                string target = _pendingTileJar;
                _pendingTileJar = null;
                LaunchRecentByName(target);
            }
        }

        private void TickTimer_Tick(object sender, object e)
        {
            try
            {
                long ms = _tickClock != null ? _tickClock.ElapsedMilliseconds : 16;
                if (_tickClock != null) { _tickClock.Restart(); }
                // Clamp after a suspend/resume so tickers and alerts don't jump.
                if (ms < 0) ms = 0;
                else if (ms > 100) ms = 100;
                if (_jitOverlayEnabled)
                {
                    _tickSw.Restart();
                    Javax.LcduiDisplay.Tick(ms);
                    _tickLogicMs += _tickSw.Elapsed.TotalMilliseconds;
                    _tickSw.Restart();
                    RenderScreen();
                    _tickRenderMs += _tickSw.Elapsed.TotalMilliseconds;
                    _tickCount++;
                }
                else
                {
                    Javax.LcduiDisplay.Tick(ms);
                    RenderScreen();
                }
            }
            catch (Exception ex)
            {
                _midletStopped = true;
                _tickTimer.Stop();
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
                ShowStatusScreen(TxtEmulatorTitle != null ? TxtEmulatorTitle.Text : "MIDlet",
                    "The MIDlet stopped with an error.\n\n" + ex.Message);
            }
        }

        // Paints the lcdui screen into the bitmap.
        private void RenderScreen()
        {
            // The emulator must never sit blank: whenever it is showing and no screen is current
            // (a failed load, a MIDlet that has not drawn yet, or one that cleared its screen),
            // show a status screen instead.
            if (Javax.LcduiDisplay.Current == null && EmulatorPanel != null &&
                EmulatorPanel.Visibility == Visibility.Visible)
            {
                ShowStatusScreen(TxtEmulatorTitle != null ? TxtEmulatorTitle.Text : "MicroEmulator",
                    "Waiting for the app to show a screen...");
            }
            Javax.LcduiDisplay.Render();
            RefreshCommandButtons();
        }

        private void RefreshCommandButtons()
        {
            if (CommandButtonsPanel == null) return;
            Displayable cur = Javax.LcduiDisplay.Current;
            var cmds = cur != null ? cur.SoftKeyCommands() : null;
            int count = cmds != null ? cmds.Count : 0;
            string sig = null;
            if (count > 0)
            {
                var sb = new System.Text.StringBuilder(count * 12);
                for (int i = 0; i < count; i++)
                {
                    var c = cmds[i];
                    sb.Append(c != null ? (c.Label ?? "") : "").Append('\0');
                }
                sig = sb.ToString();
            }
            if (ReferenceEquals(cur, _lastCmdDisplayable) && sig == _lastCmdSig) return;
            _lastCmdDisplayable = cur;
            _lastCmdSig = sig;

            CommandButtonsPanel.Children.Clear();
            if (count == 0) return;

            foreach (Command cmd in cmds)
            {
                if (cmd == null) continue;
                var btn = new Button
                {
                    Content = string.IsNullOrEmpty(cmd.Label) ? "Command" : cmd.Label,
                    Margin = new Thickness(0, 0, 6, 4),
                    Tag = cmd
                };
                btn.Click += CommandButton_Click;
                CommandButtonsPanel.Children.Add(btn);
            }
        }

        private void CommandButton_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var cmd = btn != null ? btn.Tag as Command : null;
            Displayable cur = Javax.LcduiDisplay.Current;
            if (cmd == null || cur == null) return;

            AppendLog("[LCDUI] Command: " + (string.IsNullOrEmpty(cmd.Label) ? "Command" : cmd.Label) + "\n", false);
            EnqueueInput(InputKind.Command, 0, 0, cmd, cur);
        }

        // Frame is ARGB ints (0xAARRGGBB). Little-endian bytes are B,G,R,A, which is the bitmap's BGRA order.
        private void CopyFrameToBitmap()
        {
            if (_jitOverlayEnabled)
            {
                _copySw.Restart();
                CopyFrameToBitmapCore();
                _copyMs += _copySw.Elapsed.TotalMilliseconds;
            }
            else
            {
                CopyFrameToBitmapCore();
            }
        }

        private void CopyFrameToBitmapCore()
        {
            int w = MicroEmu.Lcdui.Displayable.ScreenWidth;
            int h = MicroEmu.Lcdui.Displayable.ScreenHeight;
            if (_bitmap == null || _bitmap.PixelWidth != w || _bitmap.PixelHeight != h)
            {
                if (_bitmapPixelStream != null) { _bitmapPixelStream.Dispose(); _bitmapPixelStream = null; }
                _bitmap = new WriteableBitmap(w, h);
                _bitmapPixelStream = _bitmap.PixelBuffer.AsStream();
                if (ScreenImage != null) ScreenImage.Source = _bitmap;
            }
            int[] frame = Javax.LcduiDisplay.Frame;
            if (frame == null || frame.Length < w * h) return;
            int byteCount = w * h * 4;
            if (_frameBytes == null || _frameBytes.Length != byteCount)
                _frameBytes = new byte[byteCount];
            System.Buffer.BlockCopy(frame, 0, _frameBytes, 0, byteCount);
            if (_bitmapPixelStream == null)
                _bitmapPixelStream = _bitmap.PixelBuffer.AsStream();
            _bitmapPixelStream.Seek(0, SeekOrigin.Begin);
            _bitmapPixelStream.Write(_frameBytes, 0, byteCount);
            _bitmap.Invalidate();
            System.Threading.Interlocked.Increment(ref _framesPresented);
        }

        // Tokens for the folders chosen for E: and F: in the future-access list (persists across launches).
        private const string RootTokenE = "MicroEmu_E_root";
        private const string RootTokenF = "MicroEmu_F_root";

        // Restores the folders the user chose for E: and F:. A folder that is gone or no longer
        // accessible leaves that root in app storage.
        private async void RestoreStorageRootsAsync()
        {
            await RestoreRootAsync(RootTokenE, Connector.ManualRootE);
            await RestoreRootAsync(RootTokenF, Connector.ManualRootF);
        }

        private static async Task RestoreRootAsync(string token, string root)
        {
            try
            {
                if (!StorageApplicationPermissions.FutureAccessList.ContainsItem(token)) return;
                StorageFolder folder = await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(token);
                Connector.SetRootPath(root, folder.Path);
            }
            catch (Exception)
            {
                // Folder moved or access was revoked. Keep the app-storage fallback.
            }
        }

        private async Task PickRootAsync(string token, string root)
        {
            var picker = new FolderPicker();
            picker.SuggestedStartLocation = PickerLocationId.Downloads;
            picker.FileTypeFilter.Add("*");

            StorageFolder folder = await picker.PickSingleFolderAsync();
            if (folder == null) return;

            StorageApplicationPermissions.FutureAccessList.AddOrReplace(token, folder);
            Connector.SetRootPath(root, folder.Path);
            RefreshRootLabels();
        }

        private async void BtnSetRootE_Click(object sender, RoutedEventArgs e)
        {
            await PickRootAsync(RootTokenE, Connector.ManualRootE);
        }

        private async void BtnSetRootF_Click(object sender, RoutedEventArgs e)
        {
            await PickRootAsync(RootTokenF, Connector.ManualRootF);
        }

        // Gear button (start page and emulator toolbar): shows the emulator settings overlay.
        private void BtnEmulatorSettings_Click(object sender, RoutedEventArgs e)
        {
            RefreshRootLabels();
            ApplyJitOverlayVisibility();
            if (EmulatorSettingsOverlay != null) EmulatorSettingsOverlay.Visibility = Visibility.Visible;
        }

        private void BtnCloseEmulatorSettings_Click(object sender, RoutedEventArgs e)
        {
            if (EmulatorSettingsOverlay != null) EmulatorSettingsOverlay.Visibility = Visibility.Collapsed;
        }

        private void RefreshRootLabels()
        {
            if (TxtRootE != null)
                TxtRootE.Text = Connector.ManualRootEPath ?? "Not set (app storage)";
            if (TxtRootF != null)
                TxtRootF.Text = Connector.ManualRootFPath ?? "Not set (app storage)";
        }

        private async void BtnOpenJar_Click(object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker();
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeFilter.Add(".jar");

            StorageFile file = await picker.PickSingleFileAsync();
            if (file == null) return;

            LoadStorageFileAsync(file);
        }

        private async void LoadStorageFileAsync(StorageFile file)
        {
            if (file == null) return;
            try
            {
                byte[] data;
                using (var stream = await file.OpenStreamForReadAsync())
                using (var copy = new MemoryStream())
                {
                    await stream.CopyToAsync(copy);
                    data = copy.ToArray();
                }
                LoadAndRunJar(data, file.Name);
            }
            catch (Exception ex)
            {
                AppendLog("\nCould not read the jar: " + ex + "\n", true);
            }
        }

        // Shows a plain text screen so a failed or unfinished launch never leaves the emulator blank.
        private void ShowStatusScreen(string title, string message)
        {
            try
            {
                var form = new Form(string.IsNullOrEmpty(title) ? "MicroEmulator" : title);
                form.Append(message ?? "");
                Javax.LcduiDisplay.Reset();
                Javax.LcduiDisplay.SetCurrent(form);
                // Render directly, not via RenderScreen, which itself falls back to this method.
                Javax.LcduiDisplay.Render();
                RefreshCommandButtons();
            }
            catch (Exception ex)
            {
                AppendLog("\n[Status] Could not show the status screen: " + ex.Message + "\n", true);
            }
        }

        private void LoadAndRunJar(byte[] data, string fileName)
        {
            // Parse before tearing anything down: a broken jar then reports an error on screen
            // instead of blanking the emulator.
            JarInfo info;
            try
            {
                using (var ms = new MemoryStream(data))
                {
                    info = JarReader.Read(ms);
                }
            }
            catch (Exception ex)
            {
                UnloadCurrentRom(false);
                AppendLog("\nCould not open " + fileName + ": " + ex.Message + "\n", true);
                ShowEmulatorPage(fileName);
                ShowStatusScreen(fileName, "This file could not be opened as a JAR.\n\n" + ex.Message);
                return;
            }

            UnloadCurrentRom(false);
            _jarData = data;
            _jarInfo = info;
            string midletName = info.Midlets.Count > 0 ? info.Midlets[0].Name : (info.Name ?? fileName);
            _currentRmsScope = ComputeRmsScope(info, fileName);
            AddRecentJar(fileName, midletName, data, info);

            string stored = SafeRecentFileName(fileName);
            JarLaunchSettings settings = LoadJarSettings(stored);
            ApplyLaunchSettings(settings);
            if (info.Midlets.Count > 0)
            {
                int idx = Math.Max(0, Math.Min(settings.MidletIndex, info.Midlets.Count - 1));
                if (!string.IsNullOrEmpty(info.Midlets[idx].Name)) midletName = info.Midlets[idx].Name;
            }

            AppendLog("\n" + info.Describe(fileName) + "\n[RMS] Scope: " + _currentRmsScope + "\n", false);
            _midletStopped = false;
            ShowEmulatorPage(midletName);
            ShowStatusScreen(midletName, "Loading " + midletName + "...");
            StartFirstMidlet(settings.MidletIndex);
        }

        private void ShowEmulatorPage(string title)
        {
            if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = string.IsNullOrEmpty(title) ? "MicroEmulator" : title;
            if (StartPagePanel != null) StartPagePanel.Visibility = Visibility.Collapsed;
            if (EmulatorPanel != null) EmulatorPanel.Visibility = Visibility.Visible;
            if (_tickTimer != null && !_tickTimer.IsEnabled)
            {
                if (_tickClock == null) _tickClock = new System.Diagnostics.Stopwatch();
                _tickClock.Reset();
                _tickClock.Start();
                _tickTimer.Start();
            }
        }

        private void UnloadCurrentRom(bool resetLog)
        {
            _launchGeneration++;
            lock (_inputLock) { _inputQueue.Clear(); }
            HideTextInput();
            _midletStopped = true;
            if (_mediaSink != null) _mediaSink.StopAll();
            // A running camera preview is not part of the media sink, so close it here too.
            if (MicroEmu.Media.CameraVideoControl.HasOpenCamera)
                Task.Run(() => MicroEmu.Media.CameraVideoControl.CloseOpenByHost());
            // Keep the host emulator shell/timer alive; only tear down the active ROM/VM state.
            Vm.StopCurrent();
            Vm.Current = null;
            Vm.MonitorDepth = 0;
            Javax.LcduiDisplay.Reset();
            MicroEmu.Lcdui.Image.ResourceLoader = null;
            Connector.ResourceResolver = null;
            Javax.AppProperties = null;
            Rms.Reset();
            _jarData = null;
            _jarInfo = null;
            _frameBytes = null;
            _lastCmdDisplayable = null;
            _lastCmdSig = null;
            if (CommandButtonsPanel != null) CommandButtonsPanel.Children.Clear();
            if (_bitmap != null)
            {
                try
                {
                    int clearLen = _bitmap.PixelWidth * _bitmap.PixelHeight * 4;
                    var blank = new byte[clearLen];
                    if (_bitmapPixelStream == null)
                        _bitmapPixelStream = _bitmap.PixelBuffer.AsStream();
                    _bitmapPixelStream.Seek(0, SeekOrigin.Begin);
                    _bitmapPixelStream.Write(blank, 0, blank.Length);
                    _bitmap.Invalidate();
                }
                catch { }
            }
            if (resetLog)
            {
                lock (_logLock) { _logBuilder.Clear(); }
                AppendLog("No jar loaded.\n", false);
            }
        }

        private void OnSystemBackRequested(object sender, Windows.UI.Core.BackRequestedEventArgs e)
        {
            if (LogOverlay != null && LogOverlay.Visibility == Visibility.Visible)
            {
                LogOverlay.Visibility = Visibility.Collapsed;
                _logOverlayOpen = false;
                e.Handled = true;
                return;
            }
            if (EmulatorSettingsOverlay != null && EmulatorSettingsOverlay.Visibility == Visibility.Visible)
            {
                EmulatorSettingsOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (JarSettingsOverlay != null && JarSettingsOverlay.Visibility == Visibility.Visible)
            {
                JarSettingsOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (EmulatorPanel != null && EmulatorPanel.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                BtnBackToStart_Click(this, null);
            }
        }

        private void BtnSwitchCamera_Click(object sender, RoutedEventArgs e)
        {
            var sink = MicroEmu.Media.CameraBridge.Sink as UwpCameraSink;
            if (sink == null) return;
            bool front = sink.ToggleFacing();
            if (BtnSwitchCamera != null) BtnSwitchCamera.Content = front ? "Cam: Front" : "Cam: Back";
        }

        private void BtnBackToStart_Click(object sender, RoutedEventArgs e)
        {
            UnloadCurrentRom(true);
            if (EmulatorPanel != null) EmulatorPanel.Visibility = Visibility.Collapsed;
            if (StartPagePanel != null) StartPagePanel.Visibility = Visibility.Visible;
            RefreshRecentJarsUi();
        }

        private static string RecentJarsDir()
        {
            string dir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "recent_jars");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static string SafeRecentFileName(string fileName)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in fileName ?? "app.jar")
                sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' ? c : '_');
            string s = sb.ToString();
            if (!s.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)) s += ".jar";
            return s;
        }

        private static string IconFileName(string storedFile)
        {
            return storedFile + ".icon";
        }

        private static byte[] ExtractJarIconBytes(byte[] jarData, JarInfo info)
        {
            if (jarData == null || jarData.Length == 0) return null;
            try
            {
                var candidates = new List<string>();
                if (info != null)
                {
                    if (info.Midlets.Count > 0 && !string.IsNullOrEmpty(info.Midlets[0].Icon))
                        candidates.Add(info.Midlets[0].Icon.TrimStart('/'));
                    string attrIcon;
                    if (info.Attributes.TryGetValue("MIDlet-Icon", out attrIcon) && !string.IsNullOrEmpty(attrIcon))
                        candidates.Add(attrIcon.TrimStart('/'));
                }
                candidates.Add("icon.png");
                candidates.Add("Icon.png");

                using (var ms = new MemoryStream(jarData))
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Read, false))
                {
                    foreach (string cand in candidates)
                    {
                        foreach (var entry in zip.Entries)
                        {
                            if (string.Equals(entry.FullName, cand, StringComparison.OrdinalIgnoreCase))
                            {
                                using (var es = entry.Open())
                                using (var copy = new MemoryStream())
                                {
                                    es.CopyTo(copy);
                                    if (copy.Length > 0) return copy.ToArray();
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private static void SaveJarIcon(string dir, string storedFile, byte[] jarData, JarInfo info)
        {
            string iconPath = Path.Combine(dir, IconFileName(storedFile));
            byte[] iconBytes = ExtractJarIconBytes(jarData, info);
            if (iconBytes != null && iconBytes.Length > 0)
            {
                File.WriteAllBytes(iconPath, iconBytes);
            }
            else if (File.Exists(iconPath))
            {
                File.Delete(iconPath);
            }
        }

        private void LoadRecentJars()
        {
            _recentJars.Clear();
            try
            {
                string dir = RecentJarsDir();
                string idxPath = Path.Combine(dir, "index.txt");
                if (!File.Exists(idxPath)) return;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadAllLines(idxPath))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 3) continue;
                    string fileName = parts[0].Trim();
                    string displayName = parts[1].Trim();
                    string storedFile = parts[2].Trim();
                    string version = parts.Length >= 4 ? parts[3].Trim() : "";
                    if (string.IsNullOrEmpty(fileName) || !seen.Add(fileName)) continue;
                    string jarPath = Path.Combine(dir, storedFile);
                    if (!File.Exists(jarPath)) continue;
                    string iconFile = IconFileName(storedFile);
                    bool needIcon = !File.Exists(Path.Combine(dir, iconFile));
                    if (needIcon || string.IsNullOrEmpty(version))
                    {
                        try
                        {
                            byte[] jarBytes = File.ReadAllBytes(jarPath);
                            JarInfo info;
                            using (var ms = new MemoryStream(jarBytes)) info = JarReader.Read(ms);
                            if (needIcon) SaveJarIcon(dir, storedFile, jarBytes, info);
                            if (string.IsNullOrEmpty(version) && info != null) version = info.Version ?? "";
                        }
                        catch { }
                    }
                    _recentJars.Add(new RecentJarEntry
                    {
                        FileName = fileName,
                        DisplayName = string.IsNullOrEmpty(displayName) ? fileName : displayName,
                        StoredFile = storedFile,
                        IconFile = iconFile,
                        Version = version
                    });
                }
            }
            catch (Exception ex)
            {
                AppendLog("[Recent] Failed to load recent jars: " + ex.Message + "\n", false);
            }
        }

        private void SaveRecentJars()
        {
            try
            {
                string dir = RecentJarsDir();
                var lines = new List<string>();
                foreach (var entry in _recentJars)
                {
                    lines.Add((entry.FileName ?? "").Replace("\t", " ") + "\t"
                        + (entry.DisplayName ?? "").Replace("\t", " ") + "\t"
                        + (entry.StoredFile ?? "") + "\t"
                        + (entry.Version ?? "").Replace("\t", " "));
                }
                File.WriteAllLines(Path.Combine(dir, "index.txt"), lines.ToArray());
            }
            catch (Exception ex)
            {
                AppendLog("[Recent] Failed to save recent jars: " + ex.Message + "\n", false);
            }
        }

        private void AddRecentJar(string fileName, string displayName, byte[] data, JarInfo info)
        {
            if (string.IsNullOrEmpty(fileName) || data == null) return;
            try
            {
                string dir = RecentJarsDir();
                string stored = SafeRecentFileName(fileName);
                File.WriteAllBytes(Path.Combine(dir, stored), data);
                SaveJarIcon(dir, stored, data, info);

                for (int i = _recentJars.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(_recentJars[i].FileName, fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        _recentJars.RemoveAt(i);
                    }
                }
                _recentJars.Insert(0, new RecentJarEntry
                {
                    FileName = fileName,
                    DisplayName = string.IsNullOrEmpty(displayName) ? fileName : displayName,
                    StoredFile = stored,
                    IconFile = IconFileName(stored),
                    Version = info != null ? (info.Version ?? "") : ""
                });
                SaveRecentJars();
                RefreshRecentJarsUi();
            }
            catch (Exception ex)
            {
                AppendLog("[Recent] Could not cache recent jar: " + ex.Message + "\n", false);
            }
        }

        private void CleanupUnusedRecentFiles(string dir, string storedFile)
        {
            foreach (var r in _recentJars)
            {
                if (string.Equals(r.StoredFile, storedFile, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            string oldJar = Path.Combine(dir, storedFile);
            if (File.Exists(oldJar)) File.Delete(oldJar);
            string oldIcon = Path.Combine(dir, IconFileName(storedFile));
            if (File.Exists(oldIcon)) File.Delete(oldIcon);
            string oldCfg = Path.Combine(dir, storedFile + ".cfg");
            if (File.Exists(oldCfg)) File.Delete(oldCfg);
        }

        private async void LoadIconIntoImageAsync(Windows.UI.Xaml.Controls.Image imgControl, string iconPath)
        {
            try
            {
                if (!File.Exists(iconPath)) return;
                byte[] bytes = File.ReadAllBytes(iconPath);
                if (bytes.Length == 0) return;
                using (var ras = new InMemoryRandomAccessStream())
                {
                    using (var writer = new DataWriter(ras.GetOutputStreamAt(0)))
                    {
                        writer.WriteBytes(bytes);
                        await writer.StoreAsync();
                    }
                    ras.Seek(0);
                    var bmp = new BitmapImage();
                    await bmp.SetSourceAsync(ras);
                    imgControl.Source = bmp;
                }
            }
            catch { }
        }

        private void RefreshRecentJarsUi()
        {
            if (RecentJarsPanel == null) return;
            RecentJarsPanel.Children.Clear();
            if (TxtNoRecent != null)
            {
                TxtNoRecent.Visibility = _recentJars.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            string dir = RecentJarsDir();
            foreach (var entry in _recentJars)
            {
                var item = entry;
                var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var contentPanel = new StackPanel { Orientation = Orientation.Horizontal };
                string iconPath = Path.Combine(dir, item.IconFile ?? IconFileName(item.StoredFile));
                if (File.Exists(iconPath))
                {
                    var img = new Windows.UI.Xaml.Controls.Image
                    {
                        Width = 32,
                        Height = 32,
                        Margin = new Thickness(0, 0, 10, 0),
                        Stretch = Stretch.Uniform
                    };
                    LoadIconIntoImageAsync(img, iconPath);
                    contentPanel.Children.Add(img);
                }
                else
                {
                    var placeholder = new Border
                    {
                        Width = 32,
                        Height = 32,
                        Margin = new Thickness(0, 0, 10, 0),
                        Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 42, 42, 42)),
                        CornerRadius = new CornerRadius(4),
                        Child = new SymbolIcon(Symbol.Document)
                    };
                    contentPanel.Children.Add(placeholder);
                }

                var textPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                textPanel.Children.Add(new TextBlock
                {
                    Text = item.DisplayName ?? item.FileName,
                    FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                string ver = string.IsNullOrEmpty(item.Version) ? "" : ("v" + item.Version.TrimStart('v', 'V'));
                string sub = "";
                if (!string.IsNullOrEmpty(ver) && !string.Equals(item.DisplayName, item.FileName, StringComparison.OrdinalIgnoreCase))
                    sub = ver + " • " + item.FileName;
                else if (!string.IsNullOrEmpty(ver))
                    sub = ver;
                else if (!string.Equals(item.DisplayName, item.FileName, StringComparison.OrdinalIgnoreCase))
                    sub = item.FileName;
                if (!string.IsNullOrEmpty(sub))
                {
                    textPanel.Children.Add(new TextBlock
                    {
                        Text = sub,
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 160, 160, 160)),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
                contentPanel.Children.Add(textPanel);

                var btnLaunch = new Button
                {
                    Content = contentPanel,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(8, 6, 8, 6),
                    Tag = item
                };
                btnLaunch.Click += RecentJarButton_Click;
                Grid.SetColumn(btnLaunch, 0);
                row.Children.Add(btnLaunch);

                var btnSettings = new Button
                {
                    Content = new SymbolIcon(Symbol.Setting),
                    Margin = new Thickness(6, 0, 0, 0),
                    Padding = new Thickness(10, 8, 10, 8),
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Tag = item
                };
                ToolTipService.SetToolTip(btnSettings, "Settings");
                btnSettings.Click += RecentJarSettings_Click;
                Grid.SetColumn(btnSettings, 1);
                row.Children.Add(btnSettings);

                var btnPin = new Button
                {
                    Content = new SymbolIcon(Symbol.Pin),
                    Margin = new Thickness(6, 0, 0, 0),
                    Padding = new Thickness(10, 8, 10, 8),
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Tag = item
                };
                ToolTipService.SetToolTip(btnPin, "Pin to Start");
                btnPin.Click += RecentJarPin_Click;
                Grid.SetColumn(btnPin, 2);
                row.Children.Add(btnPin);

                var btnRemove = new Button
                {
                    Content = new SymbolIcon(Symbol.Cancel),
                    Margin = new Thickness(6, 0, 0, 0),
                    Padding = new Thickness(10, 8, 10, 8),
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 196, 43, 28)),
                    BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 224, 83, 68)),
                    Tag = item
                };
                ToolTipService.SetToolTip(btnRemove, "Remove");
                btnRemove.Click += RecentJarRemove_Click;
                Grid.SetColumn(btnRemove, 3);
                row.Children.Add(btnRemove);

                RecentJarsPanel.Children.Add(row);
            }
        }

        private void LaunchRecentByName(string fileName)
        {
            foreach (var entry in _recentJars)
            {
                if (string.Equals(entry.FileName, fileName, StringComparison.OrdinalIgnoreCase))
                {
                    LaunchRecentEntry(entry);
                    return;
                }
            }
        }

        private void LaunchRecentEntry(RecentJarEntry item)
        {
            if (item == null) return;
            try
            {
                string path = Path.Combine(RecentJarsDir(), item.StoredFile);
                byte[] data = File.ReadAllBytes(path);
                LoadAndRunJar(data, item.FileName);
            }
            catch (Exception ex)
            {
                AppendLog("\nCould not open recent jar " + item.FileName + ": " + ex + "\n", true);
            }
        }

        private void RecentJarButton_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as RecentJarEntry : null;
            LaunchRecentEntry(item);
        }

        private async void RecentJarRemove_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as RecentJarEntry : null;
            if (item == null) return;

            // Ask before removing so an accidental tap on the X does not drop the jar from the list.
            var confirm = new ContentDialog
            {
                Title = "Remove JAR?",
                Content = "Remove \"" + (item.DisplayName ?? item.FileName) + "\" from the recent list?",
                PrimaryButtonText = "Remove",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };
            ContentDialogResult result = await confirm.ShowAsync();
            if (result != ContentDialogResult.Primary) return;

            if (!_recentJars.Remove(item)) return;
            CleanupUnusedRecentFiles(RecentJarsDir(), item.StoredFile);
            SaveRecentJars();
            RefreshRecentJarsUi();
        }

        private async void RecentJarPin_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as RecentJarEntry : null;
            if (item == null) return;
            try
            {
                string tileId = "jar_" + ComputeShortHash(item.FileName);
                Uri logoUri = new Uri("ms-appx:///Assets/Square150x150Logo.png");
                string iconPath = Path.Combine(RecentJarsDir(), item.IconFile ?? IconFileName(item.StoredFile));
                if (File.Exists(iconPath))
                {
                    byte[] iconBytes = File.ReadAllBytes(iconPath);
                    if (iconBytes.Length > 0)
                    {
                        string tileIconsDir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "tile_icons");
                        Directory.CreateDirectory(tileIconsDir);
                        string tileFile = tileId + ".png";
                        File.WriteAllBytes(Path.Combine(tileIconsDir, tileFile), iconBytes);
                        logoUri = new Uri("ms-appdata:///local/tile_icons/" + tileFile);
                    }
                }
                string displayName = string.IsNullOrEmpty(item.DisplayName) ? item.FileName : item.DisplayName;
                var tile = new SecondaryTile(
                    tileId,
                    displayName,
                    "recent:" + item.FileName,
                    logoUri,
                    TileSize.Square150x150);
                tile.VisualElements.ShowNameOnSquare150x150Logo = true;
                bool pinned = await tile.RequestCreateAsync();
                AppendLog("[Pin] " + displayName + (pinned ? " pinned to Start.\n" : " pin cancelled.\n"), false);
            }
            catch (Exception ex)
            {
                AppendLog("[Pin] Failed to pin " + item.FileName + ": " + ex.Message + "\n", true);
            }
        }

        private static string ComputeShortHash(string raw)
        {
            uint hash = 2166136261u;
            foreach (char ch in raw ?? "")
            {
                hash ^= ch;
                hash *= 16777619u;
            }
            return hash.ToString("x8");
        }

        private static JarLaunchSettings LoadJarSettings(string storedFile)
        {
            var s = new JarLaunchSettings();
            try
            {
                string cfgPath = Path.Combine(RecentJarsDir(), storedFile + ".cfg");
                if (!File.Exists(cfgPath)) return s;
                foreach (string line in File.ReadAllLines(cfgPath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    int iv;
                    double dv;
                    if (k == "midlet" && int.TryParse(v, out iv)) s.MidletIndex = Math.Max(0, iv);
                    else if (k == "width" && int.TryParse(v, out iv) && iv >= 96 && iv <= 1080) s.Width = iv;
                    else if (k == "height" && int.TryParse(v, out iv) && iv >= 96 && iv <= 1920) s.Height = iv;
                    else if (k == "scale" && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out dv) && dv >= 0.5 && dv <= 4.0) s.Scale = dv;
                    else if (k == "keypad") s.Keypad = v;
                    else if (k == "dualcore") s.DualCore = !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { }
            return s;
        }

        private static void SaveJarSettings(string storedFile, JarLaunchSettings s)
        {
            try
            {
                string cfgPath = Path.Combine(RecentJarsDir(), storedFile + ".cfg");
                File.WriteAllLines(cfgPath, new[]
                {
                    "midlet=" + s.MidletIndex,
                    "width=" + s.Width,
                    "height=" + s.Height,
                    "scale=" + s.Scale.ToString(CultureInfo.InvariantCulture),
                    "keypad=" + (s.Keypad ?? "keep"),
                    "dualcore=" + (s.DualCore ? "true" : "false")
                });
            }
            catch { }
        }

        private void ApplyLaunchSettings(JarLaunchSettings s)
        {
            // Read once per launch, before any interpreted thread starts.
            Vm.MultiCore = s.DualCore;
            MicroEmu.Lcdui.Displayable.ScreenWidth = s.Width;
            MicroEmu.Lcdui.Displayable.ScreenHeight = s.Height;
            if (ScreenImage != null)
            {
                ScreenImage.Width = double.NaN;
                ScreenImage.Height = double.NaN;
                if (s.Scale > 1.0)
                {
                    ScreenImage.MaxWidth = double.PositiveInfinity;
                    ScreenImage.MaxHeight = double.PositiveInfinity;
                }
                else
                {
                    ScreenImage.MaxWidth = Math.Round(s.Width * s.Scale);
                    ScreenImage.MaxHeight = Math.Round(s.Height * s.Scale);
                }
            }
            if (ChkKeypad != null)
            {
                if (s.Keypad == "show") ChkKeypad.IsChecked = true;
                else if (s.Keypad == "hide") ChkKeypad.IsChecked = false;
            }
        }

        private static bool SelectComboByTag(ComboBox cmb, string tag)
        {
            if (cmb == null) return false;
            foreach (object obj in cmb.Items)
            {
                var item = obj as ComboBoxItem;
                if (item != null && string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedItem = item;
                    return true;
                }
            }
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
            return false;
        }

        private void RecentJarSettings_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as RecentJarEntry : null;
            if (item == null) return;
            _settingsEntry = item;
            if (TxtSettingsJarName != null) TxtSettingsJarName.Text = item.DisplayName + " (" + item.FileName + ")";
            if (TxtSettingsStatus != null) TxtSettingsStatus.Visibility = Visibility.Collapsed;

            JarLaunchSettings s = LoadJarSettings(item.StoredFile);
            if (CmbSettingsMidlet != null)
            {
                CmbSettingsMidlet.Items.Clear();
                try
                {
                    string jarPath = Path.Combine(RecentJarsDir(), item.StoredFile);
                    if (File.Exists(jarPath))
                    {
                        using (var fs = File.OpenRead(jarPath))
                        {
                            JarInfo info = JarReader.Read(fs);
                            for (int i = 0; i < info.Midlets.Count; i++)
                            {
                                var m = info.Midlets[i];
                                CmbSettingsMidlet.Items.Add(new ComboBoxItem
                                {
                                    Content = (i + 1) + ". " + (string.IsNullOrEmpty(m.Name) ? m.ClassName : m.Name),
                                    Tag = i.ToString(CultureInfo.InvariantCulture)
                                });
                            }
                        }
                    }
                }
                catch { }
                if (CmbSettingsMidlet.Items.Count == 0)
                {
                    CmbSettingsMidlet.Items.Add(new ComboBoxItem { Content = "Default (MIDlet-1)", Tag = "0" });
                }
                SelectComboByTag(CmbSettingsMidlet, s.MidletIndex.ToString(CultureInfo.InvariantCulture));
            }

            string resKey = s.Width + "x" + s.Height;
            if (!SelectComboByTag(CmbSettingsResolution, resKey))
            {
                SelectComboByTag(CmbSettingsResolution, "custom");
                if (TxtCustomWidth != null) TxtCustomWidth.Text = s.Width.ToString(CultureInfo.InvariantCulture);
                if (TxtCustomHeight != null) TxtCustomHeight.Text = s.Height.ToString(CultureInfo.InvariantCulture);
                if (CustomResolutionPanel != null) CustomResolutionPanel.Visibility = Visibility.Visible;
            }
            else
            {
                if (CustomResolutionPanel != null) CustomResolutionPanel.Visibility = Visibility.Collapsed;
            }
            SelectComboByTag(CmbSettingsScale, s.Scale.ToString(CultureInfo.InvariantCulture));
            SelectComboByTag(CmbSettingsKeypad, s.Keypad ?? "keep");
            if (ChkSettingsDualCore != null) ChkSettingsDualCore.IsChecked = s.DualCore;

            if (JarSettingsOverlay != null) JarSettingsOverlay.Visibility = Visibility.Visible;
        }

        private void CmbSettingsResolution_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CustomResolutionPanel == null || CmbSettingsResolution == null) return;
            var resItem = CmbSettingsResolution.SelectedItem as ComboBoxItem;
            string tag = resItem != null ? resItem.Tag as string : null;
            bool isCustom = string.Equals(tag, "custom", StringComparison.OrdinalIgnoreCase);
            CustomResolutionPanel.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            if (isCustom)
            {
                if (TxtCustomWidth != null && string.IsNullOrWhiteSpace(TxtCustomWidth.Text)) TxtCustomWidth.Text = "240";
                if (TxtCustomHeight != null && string.IsNullOrWhiteSpace(TxtCustomHeight.Text)) TxtCustomHeight.Text = "320";
            }
        }

        private JarLaunchSettings ReadSettingsFromOverlay()
        {
            var s = new JarLaunchSettings();
            var midletItem = CmbSettingsMidlet != null ? CmbSettingsMidlet.SelectedItem as ComboBoxItem : null;
            int mIdx;
            if (midletItem != null && int.TryParse(midletItem.Tag as string, out mIdx)) s.MidletIndex = mIdx;

            var resItem = CmbSettingsResolution != null ? CmbSettingsResolution.SelectedItem as ComboBoxItem : null;
            string resTag = resItem != null ? resItem.Tag as string : null;
            if (string.Equals(resTag, "custom", StringComparison.OrdinalIgnoreCase))
            {
                int cw, ch;
                if (TxtCustomWidth != null && int.TryParse(TxtCustomWidth.Text.Trim(), out cw))
                    s.Width = Math.Max(96, Math.Min(1080, cw));
                if (TxtCustomHeight != null && int.TryParse(TxtCustomHeight.Text.Trim(), out ch))
                    s.Height = Math.Max(96, Math.Min(1920, ch));
            }
            else if (!string.IsNullOrEmpty(resTag))
            {
                string[] parts = resTag.Split('x');
                int w, h;
                if (parts.Length == 2 && int.TryParse(parts[0], out w) && int.TryParse(parts[1], out h))
                {
                    s.Width = w;
                    s.Height = h;
                }
            }

            var scaleItem = CmbSettingsScale != null ? CmbSettingsScale.SelectedItem as ComboBoxItem : null;
            double sc;
            if (scaleItem != null && double.TryParse(scaleItem.Tag as string, NumberStyles.Float, CultureInfo.InvariantCulture, out sc))
                s.Scale = sc;

            var keypadItem = CmbSettingsKeypad != null ? CmbSettingsKeypad.SelectedItem as ComboBoxItem : null;
            if (keypadItem != null && keypadItem.Tag is string) s.Keypad = (string)keypadItem.Tag;

            s.DualCore = ChkSettingsDualCore == null || ChkSettingsDualCore.IsChecked == true;
            return s;
        }

        private void BtnCloseSettings_Click(object sender, RoutedEventArgs e)
        {
            if (JarSettingsOverlay != null) JarSettingsOverlay.Visibility = Visibility.Collapsed;
        }

        private void BtnSettingsClearRms_Click(object sender, RoutedEventArgs e)
        {
            if (_settingsEntry == null) return;
            try
            {
                string jarPath = Path.Combine(RecentJarsDir(), _settingsEntry.StoredFile);
                if (!File.Exists(jarPath)) return;
                JarInfo info;
                using (var fs = File.OpenRead(jarPath)) info = JarReader.Read(fs);
                string scope = ComputeRmsScope(info, _settingsEntry.FileName);
                string dir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "rms", scope);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                if (TxtSettingsStatus != null)
                {
                    TxtSettingsStatus.Text = "Saved RMS data cleared.";
                    TxtSettingsStatus.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                if (TxtSettingsStatus != null)
                {
                    TxtSettingsStatus.Text = "Failed to clear RMS: " + ex.Message;
                    TxtSettingsStatus.Visibility = Visibility.Visible;
                }
            }
        }

        private void BtnSettingsSave_Click(object sender, RoutedEventArgs e)
        {
            if (_settingsEntry == null) return;
            SaveJarSettings(_settingsEntry.StoredFile, ReadSettingsFromOverlay());
            if (JarSettingsOverlay != null) JarSettingsOverlay.Visibility = Visibility.Collapsed;
        }

        private void BtnSettingsSaveLaunch_Click(object sender, RoutedEventArgs e)
        {
            if (_settingsEntry == null) return;
            SaveJarSettings(_settingsEntry.StoredFile, ReadSettingsFromOverlay());
            var target = _settingsEntry;
            if (JarSettingsOverlay != null) JarSettingsOverlay.Visibility = Visibility.Collapsed;
            LaunchRecentEntry(target);
        }

        // Runs the selected MIDlet from the loaded jar and shows its first screen.
        private async void StartFirstMidlet(int midletIndex)
        {
            if (_jarInfo == null) return;
            int gen = _launchGeneration;
            int idx = _jarInfo.Midlets.Count > 0 ? Math.Max(0, Math.Min(midletIndex, _jarInfo.Midlets.Count - 1)) : 0;
            string midletClass = _jarInfo.Midlets.Count > 0 ? _jarInfo.Midlets[idx].ClassName : _jarInfo.MidletMainClass;
            string midletName = _jarInfo.Midlets.Count > 0 ? _jarInfo.Midlets[idx].Name : (_jarInfo.Name ?? midletClass);
            if (string.IsNullOrEmpty(midletClass))
            {
                AppendLog("\nNo MIDlet class was found in this JAR.\n", true);
                ShowStatusScreen(midletName, "No MIDlet class was found in this JAR.");
                return;
            }
            byte[] jarBytes = _jarData;
            var attrs = _jarInfo.Attributes;
            try
            {
                if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = "Loading " + midletName + "...";
                var loadTask = System.Threading.Tasks.Task.Run(() =>
                {
                    Vm.MonitorDepth = 0;
                    AppendLog("[Load] JarClassLoader.Load start\n", false);
                    var table = JarClassLoader.Load(new MemoryStream(jarBytes));
                    AppendLog("[Load] ResourceLoader init\n", false);
                    var resourceLoader = JarClassLoader.ResourceLoader(jarBytes);
                    Connector.ResourceResolver = resourceLoader;
                    Javax.AppProperties = attrs;
                    AppendLog("[Load] StartMidlet: " + midletClass + "\n", false);
                    Javax.StartMidlet(table, midletClass, resourceLoader);
                    AppendLog("[Load] StartMidlet returned\n", false);
                });
                var finished = await System.Threading.Tasks.Task.WhenAny(loadTask, System.Threading.Tasks.Task.Delay(15000));
                if (finished != loadTask)
                {
                    if (gen == _launchGeneration && TxtEmulatorTitle != null) TxtEmulatorTitle.Text = midletName;
                    AppendLog("[Load] HANG >15s in " + midletClass + " (gen=" + gen + ")\n", true);
                }
                await loadTask;
                if (gen != _launchGeneration) return;
                if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = midletName;
                // A MIDlet that has not set a screen yet would leave the emulator blank; say so instead.
                if (Javax.LcduiDisplay.Current == null)
                    ShowStatusScreen(midletName, midletName + " started but has not shown a screen yet.");
                RenderScreen();
                AppendLog("Running " + midletName + ". Use the arrow keys, Enter and number keys.\n", false);
            }
            catch (VmStoppedException)
            {
                if (gen != _launchGeneration) return;
                if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = midletName;
                if (Javax.LcduiDisplay.Current == null)
                    ShowStatusScreen(midletName, midletName + " stopped.");
            }
            catch (Exception ex)
            {
                if (gen != _launchGeneration) return;
                if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = midletName;
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
                ShowStatusScreen(midletName, "The MIDlet could not start.\n\n" + ex.Message);
            }
        }

        private static int MapKey(VirtualKey key)
        {
            return KeyMap.Lookup(key);
        }

        private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (_midletStopped) return;
            if (LogOverlay != null && LogOverlay.Visibility == Visibility.Visible) return;
            if (JarSettingsOverlay != null && JarSettingsOverlay.Visibility == Visibility.Visible) return;
            if (EmulatorSettingsOverlay != null && EmulatorSettingsOverlay.Visibility == Visibility.Visible) return;
            if (EmulatorPanel == null || EmulatorPanel.Visibility != Visibility.Visible) return;
            if (_activeTextInput != null && HandleActiveTextKey(e.Key))
            {
                e.Handled = true;
                return;
            }
            int code = MapKey(e.Key);
            if (code == 0) return;
            EnqueueInput(InputKind.KeyDown, code, 0);
            e.Handled = true;
        }

        private bool HandleActiveTextKey(VirtualKey key)
        {
            if (key == VirtualKey.Escape)
            {
                HideTextInput();
                return true;
            }
            if (key == VirtualKey.Enter)
            {
                OnSoftKeyboardEnter();
                return true;
            }
            if (key == VirtualKey.Back)
            {
                OnSoftKeyboardBackspace();
                return true;
            }
            if (key == VirtualKey.Left)
            {
                OnSoftKeyboardMoveCaret(-1);
                return true;
            }
            if (key == VirtualKey.Right)
            {
                OnSoftKeyboardMoveCaret(1);
                return true;
            }
            if (key == VirtualKey.Space)
            {
                OnSoftKeyboardChar(' ');
                return true;
            }
            if (key >= VirtualKey.A && key <= VirtualKey.Z)
            {
                bool shift = (Windows.UI.Core.CoreWindow.GetForCurrentThread().GetKeyState(VirtualKey.Shift) & Windows.UI.Core.CoreVirtualKeyStates.Down) != 0;
                char ch = (char)((shift ? 'A' : 'a') + ((int)key - (int)VirtualKey.A));
                OnSoftKeyboardChar(ch);
                return true;
            }
            if (key >= VirtualKey.Number0 && key <= VirtualKey.Number9)
            {
                OnSoftKeyboardChar((char)('0' + ((int)key - (int)VirtualKey.Number0)));
                return true;
            }
            if (key >= VirtualKey.NumberPad0 && key <= VirtualKey.NumberPad9)
            {
                OnSoftKeyboardChar((char)('0' + ((int)key - (int)VirtualKey.NumberPad0)));
                return true;
            }
            return false;
        }

        // Keys pressed on the on-screen keypad go to the MIDlet off the UI thread so touch input never stalls rendering.
        private void OnVirtualKey(int code, bool down)
        {
            if (_midletStopped) return;
            EnqueueInput(down ? InputKind.KeyDown : InputKind.KeyUp, code, 0);
        }

        private void EnqueueInput(InputKind kind, int a, int b, Command cmd = null, Displayable target = null)
        {
            if (_midletStopped) return;
            bool startWorker = false;
            lock (_inputLock)
            {
                int gen = _launchGeneration;
                if (kind == InputKind.PointerMove)
                {
                    int last = _inputQueue.Count - 1;
                    if (last >= 0 && _inputQueue[last].Kind == InputKind.PointerMove && _inputQueue[last].Generation == gen)
                    {
                        var ev = _inputQueue[last];
                        ev.A = a;
                        ev.B = b;
                        _inputQueue[last] = ev;
                    }
                    else
                    {
                        _inputQueue.Add(new InputEvent { Kind = kind, A = a, B = b, Generation = gen });
                    }
                }
                else
                {
                    _inputQueue.Add(new InputEvent { Kind = kind, A = a, B = b, Cmd = cmd, Target = target, Generation = gen });
                }
                if (!_inputWorkerRunning)
                {
                    _inputWorkerRunning = true;
                    startWorker = true;
                }
            }
            if (startWorker)
            {
                System.Threading.Tasks.Task.Run(() => DrainInputQueue());
            }
        }

        private void DrainInputQueue()
        {
            try
            {
                while (true)
                {
                    InputEvent ev;
                    lock (_inputLock)
                    {
                        if (_inputQueue.Count == 0)
                        {
                            _inputWorkerRunning = false;
                            return;
                        }
                        ev = _inputQueue[0];
                        _inputQueue.RemoveAt(0);
                    }
                    if (_midletStopped || ev.Generation != _launchGeneration) continue;
                    switch (ev.Kind)
                    {
                        case InputKind.KeyDown:
                            Javax.LcduiDisplay.KeyPressed(ev.A);
                            break;
                        case InputKind.KeyUp:
                            Javax.LcduiDisplay.KeyReleased(ev.A);
                            break;
                        case InputKind.PointerDown:
                            Javax.LcduiDisplay.PointerPressed(ev.A, ev.B);
                            break;
                        case InputKind.PointerMove:
                            Javax.LcduiDisplay.PointerDragged(ev.A, ev.B);
                            break;
                        case InputKind.PointerUp:
                            Javax.LcduiDisplay.PointerReleased(ev.A, ev.B);
                            break;
                        case InputKind.Command:
                            if (ev.Target != null && ev.Cmd != null)
                                ev.Target.DispatchCommand(ev.Cmd);
                            break;
                    }
                }
            }
            catch (VmStoppedException)
            {
                lock (_inputLock) { _inputWorkerRunning = false; }
            }
            catch (Exception ex)
            {
                lock (_inputLock)
                {
                    _inputQueue.Clear();
                    _inputWorkerRunning = false;
                }
                _midletStopped = true;
                var disp = this.Dispatcher;
                if (disp != null)
                {
                    var _ = disp.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                    {
                        if (_tickTimer != null && _tickTimer.IsEnabled) _tickTimer.Stop();
                        AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
                    });
                }
            }
        }

        private void OnTextInputRequested(object target)
        {
            if (target == null) return;
            var disp = this.Dispatcher;
            if (disp != null && !disp.HasThreadAccess)
            {
                var _ = disp.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => ShowTextInputFor(target));
                return;
            }
            ShowTextInputFor(target);
        }

        private void OnTextInputDismissed()
        {
            var disp = this.Dispatcher;
            if (disp != null && !disp.HasThreadAccess)
            {
                var _ = disp.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, HideTextInput);
                return;
            }
            HideTextInput();
        }

        private void ShowTextInputFor(object target)
        {
            if (SoftKeyboardPanel == null || _softKeyboard == null) return;
            _activeTextInput = target;
            int constraints = 0;
            bool multiLine = false;
            var tf = target as MicroEmu.Lcdui.TextField;
            if (tf != null)
            {
                constraints = tf.GetConstraints();
            }
            else
            {
                var tb = target as MicroEmu.Lcdui.TextBox;
                if (tb == null) return;
                constraints = tb.GetConstraints();
                multiLine = true;
            }
            _softKeyboard.SetConstraints(constraints, multiLine);
            if (KeypadPanel != null) KeypadPanel.Visibility = Visibility.Collapsed;
            SoftKeyboardPanel.Visibility = Visibility.Visible;
        }

        private void HideTextInput()
        {
            _activeTextInput = null;
            if (SoftKeyboardPanel != null) SoftKeyboardPanel.Visibility = Visibility.Collapsed;
            ChkKeypad_Changed(null, null);
        }

        private void OnSoftKeyboardChar(char c)
        {
            if (_activeTextInput == null) return;
            var tf = _activeTextInput as MicroEmu.Lcdui.TextField;
            if (tf != null) tf.TypeChar(c);
            else
            {
                var tb = _activeTextInput as MicroEmu.Lcdui.TextBox;
                if (tb != null) tb.TypeChar(c);
            }
            RenderScreen();
        }

        private void OnSoftKeyboardBackspace()
        {
            if (_activeTextInput == null) return;
            var tf = _activeTextInput as MicroEmu.Lcdui.TextField;
            if (tf != null) tf.Backspace();
            else
            {
                var tb = _activeTextInput as MicroEmu.Lcdui.TextBox;
                if (tb != null) tb.Backspace();
            }
            RenderScreen();
        }

        private void OnSoftKeyboardMoveCaret(int delta)
        {
            if (_activeTextInput == null) return;
            var tf = _activeTextInput as MicroEmu.Lcdui.TextField;
            if (tf != null) tf.MoveCaret(delta);
            else
            {
                var tb = _activeTextInput as MicroEmu.Lcdui.TextBox;
                if (tb != null) tb.MoveCaret(delta);
            }
            RenderScreen();
        }

        private void OnSoftKeyboardEnter()
        {
            if (_activeTextInput is MicroEmu.Lcdui.TextBox)
            {
                OnSoftKeyboardChar('\n');
            }
            else
            {
                HideTextInput();
            }
        }

        private bool MapScreenPoint(PointerRoutedEventArgs e, out int x, out int y)
        {
            x = 0;
            y = 0;
            if (ScreenImage == null || ScreenImage.ActualWidth <= 0 || ScreenImage.ActualHeight <= 0) return false;
            var pos = e.GetCurrentPoint(ScreenImage).Position;
            int w = MicroEmu.Lcdui.Displayable.ScreenWidth;
            int h = MicroEmu.Lcdui.Displayable.ScreenHeight;
            x = Math.Max(0, Math.Min(w - 1, (int)Math.Floor(pos.X * w / ScreenImage.ActualWidth)));
            y = Math.Max(0, Math.Min(h - 1, (int)Math.Floor(pos.Y * h / ScreenImage.ActualHeight)));
            return true;
        }

        private void ScreenImage_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (_midletStopped) return;
            if (EmulatorPanel == null || EmulatorPanel.Visibility != Visibility.Visible) return;
            int x, y;
            if (!MapScreenPoint(e, out x, out y)) return;
            _screenPointerDown = true;
            _lastPointerX = x;
            _lastPointerY = y;
            ScreenImage.CapturePointer(e.Pointer);
            e.Handled = true;
            EnqueueInput(InputKind.PointerDown, x, y);
        }

        private void ScreenImage_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_screenPointerDown) return;
            var pt = e.GetCurrentPoint(ScreenImage);
            if (!pt.IsInContact) return;
            int x, y;
            if (!MapScreenPoint(e, out x, out y)) return;
            if (x == _lastPointerX && y == _lastPointerY) return;
            _lastPointerX = x;
            _lastPointerY = y;
            e.Handled = true;
            EnqueueInput(InputKind.PointerMove, x, y);
        }

        private void ScreenImage_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_screenPointerDown) return;
            _screenPointerDown = false;
            ScreenImage.ReleasePointerCapture(e.Pointer);
            int x = _lastPointerX, y = _lastPointerY;
            MapScreenPoint(e, out x, out y);
            e.Handled = true;
            EnqueueInput(InputKind.PointerUp, x, y);
        }

        private void ScreenImage_PointerCanceled(object sender, PointerRoutedEventArgs e)
        {
            if (!_screenPointerDown) return;
            _screenPointerDown = false;
            EnqueueInput(InputKind.PointerUp, _lastPointerX, _lastPointerY);
        }

        private void ScreenImage_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            if (!_screenPointerDown) return;
            _screenPointerDown = false;
            EnqueueInput(InputKind.PointerUp, _lastPointerX, _lastPointerY);
        }

        private void ChkKeypad_Changed(object sender, RoutedEventArgs e)
        {
            if (KeypadPanel == null) return;
            bool keyboardOpen = SoftKeyboardPanel != null && SoftKeyboardPanel.Visibility == Visibility.Visible;
            KeypadPanel.Visibility = !keyboardOpen && ChkKeypad != null && ChkKeypad.IsChecked == true
                ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Page_KeyUp(object sender, KeyRoutedEventArgs e)
        {
            if (LogOverlay != null && LogOverlay.Visibility == Visibility.Visible) return;
            if (JarSettingsOverlay != null && JarSettingsOverlay.Visibility == Visibility.Visible) return;
            if (EmulatorSettingsOverlay != null && EmulatorSettingsOverlay.Visibility == Visibility.Visible) return;
            if (EmulatorPanel == null || EmulatorPanel.Visibility != Visibility.Visible) return;
            if (_activeTextInput != null) return;
            int code = MapKey(e.Key);
            if (code == 0) return;
            EnqueueInput(InputKind.KeyUp, code, 0);
            e.Handled = true;
        }

        private void AppendLog(string text, bool isError)
        {
            if (string.IsNullOrEmpty(text)) return;
            string snapshot = null;
            bool needUi = _logOverlayOpen || isError;
            lock (_logLock)
            {
                _logBuilder.Append(text);
                if (_logBuilder.Length > 65536)
                {
                    _logBuilder.Remove(0, _logBuilder.Length - 32768);
                }
                if (isError) _hasLogError = true;
                if (_logOverlayOpen) snapshot = _logBuilder.ToString();
            }
            if (!needUi) return;
            var disp = this.Dispatcher;
            if (disp == null) return;
            if (disp.HasThreadAccess)
            {
                UpdateLogUi(snapshot);
            }
            else
            {
                var _ = disp.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => UpdateLogUi(snapshot));
            }
        }

        private void SetLogButtonLabel(string label)
        {
            if (BtnViewLog != null) BtnViewLog.Content = label;
            if (BtnViewLogStart != null) BtnViewLogStart.Content = label;
        }

        private void UpdateLogUi(string snapshot)
        {
            if (LogOverlay != null && LogOverlay.Visibility == Visibility.Visible)
            {
                if (snapshot != null && TxtFullLog != null) TxtFullLog.Text = snapshot;
                _hasLogError = false;
                SetLogButtonLabel("Log");
            }
            else if (_hasLogError)
            {
                SetLogButtonLabel("Log (!)");
            }
        }

        private void BtnViewLog_Click(object sender, RoutedEventArgs e)
        {
            HideTextInput();
            string snapshot;
            lock (_logLock)
            {
                _hasLogError = false;
                snapshot = _logBuilder.ToString();
            }
            _logOverlayOpen = true;
            if (TxtFullLog != null) TxtFullLog.Text = snapshot;
            SetLogButtonLabel("Log");
            if (BtnCopyLog != null) BtnCopyLog.Content = "Copy All";
            if (LogOverlay != null) LogOverlay.Visibility = Visibility.Visible;
        }

        private void BtnCloseLog_Click(object sender, RoutedEventArgs e)
        {
            _logOverlayOpen = false;
            if (LogOverlay != null) LogOverlay.Visibility = Visibility.Collapsed;
        }

        private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
        {
            string snapshot;
            lock (_logLock)
            {
                snapshot = _logBuilder.ToString();
            }
            var pkg = new Windows.ApplicationModel.DataTransfer.DataPackage();
            pkg.SetText(snapshot);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(pkg);
            if (BtnCopyLog != null) BtnCopyLog.Content = "Copied";
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            lock (_logLock)
            {
                _logBuilder.Clear();
                _hasLogError = false;
            }
            if (TxtFullLog != null) TxtFullLog.Text = "";
            SetLogButtonLabel("Log");
            if (BtnCopyLog != null) BtnCopyLog.Content = "Copy All";
        }
    }
}
