using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media.Imaging;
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
        private DispatcherTimer _tickTimer;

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
        }

        public MainPage()
        {
            this.InitializeComponent();
            Vm.LogSink = msg => AppendLog(msg, false);
            AppendLog("No jar loaded.\n", false);
            // The CLDC runtime written in Java (java.util, java.io, StringBuffer) ships as an embedded jar.
            JarClassLoader.RuntimeProvider = () => System.Reflection.IntrospectionExtensions
                .GetTypeInfo(typeof(MainPage)).Assembly.GetManifestResourceStream("MicroEmu.rt.jar");
            this.Loaded += MainPage_Loaded;
            this.KeyDown += Page_KeyDown;
            this.KeyUp += Page_KeyUp;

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
            WireRecordStorePersistence();
            Connector.FileRootDir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "files");
            Connector.EnsureDefaultRoot();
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

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            _bitmap = new WriteableBitmap(MicroEmu.Lcdui.Displayable.ScreenWidth, MicroEmu.Lcdui.Displayable.ScreenHeight);
            ScreenImage.Source = _bitmap;
            Javax.LcduiDisplay.FrameReady += CopyFrameToBitmap;
            Javax.LcduiDisplay.SetCurrent(new MicroEmu.Lcdui.DemoScreen());
            RenderScreen();

            _tickTimer = new DispatcherTimer();
            _tickTimer.Interval = TimeSpan.FromMilliseconds(50);
            _tickTimer.Tick += TickTimer_Tick;
        }

        private void TickTimer_Tick(object sender, object e)
        {
            try
            {
                Javax.LcduiDisplay.Tick(50);
                RenderScreen();
            }
            catch (Exception ex)
            {
                _tickTimer.Stop();
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
        }

        // Paints the lcdui screen into the bitmap.
        private void RenderScreen()
        {
            Javax.LcduiDisplay.Render();
            RefreshCommandButtons();
        }

        private void RefreshCommandButtons()
        {
            if (CommandButtonsPanel == null) return;
            CommandButtonsPanel.Children.Clear();

            Displayable cur = Javax.LcduiDisplay.Current;
            if (cur == null || cur.Commands == null || cur.Commands.Count == 0) return;

            foreach (Command cmd in cur.Commands)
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

            try
            {
                AppendLog("[LCDUI] Command: " + (string.IsNullOrEmpty(cmd.Label) ? "Command" : cmd.Label) + "\n", false);
                if (cur.CommandListener != null)
                {
                    cur.CommandListener.CommandAction(cmd, cur);
                }
                RenderScreen();
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
        }

        // Frame is ARGB ints (0xAARRGGBB). Little-endian bytes are B,G,R,A, which is the bitmap's BGRA order.
        private void CopyFrameToBitmap()
        {
            int[] frame = Javax.LcduiDisplay.Frame;
            byte[] bytes = new byte[frame.Length * 4];
            Buffer.BlockCopy(frame, 0, bytes, 0, bytes.Length);
            using (Stream s = _bitmap.PixelBuffer.AsStream())
            {
                s.Seek(0, SeekOrigin.Begin);
                s.Write(bytes, 0, bytes.Length);
            }
            _bitmap.Invalidate();
        }

        private async void BtnOpenJar_Click(object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker();
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeFilter.Add(".jar");

            StorageFile file = await picker.PickSingleFileAsync();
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

        private void LoadAndRunJar(byte[] data, string fileName)
        {
            JarInfo info;
            using (var ms = new MemoryStream(data))
            {
                info = JarReader.Read(ms);
            }
            _jarData = data;
            _jarInfo = info;
            string midletName = info.Midlets.Count > 0 ? info.Midlets[0].Name : (info.Name ?? fileName);
            _currentRmsScope = ComputeRmsScope(info, fileName);
            Rms.Reset();
            AddRecentJar(fileName, midletName, data);
            AppendLog("\n" + info.Describe(fileName) + "\n[RMS] Scope: " + _currentRmsScope + "\n", false);
            ShowEmulatorPage(midletName);
            StartFirstMidlet();
        }

        private void ShowEmulatorPage(string title)
        {
            if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = string.IsNullOrEmpty(title) ? "MicroEmulator" : title;
            if (StartPagePanel != null) StartPagePanel.Visibility = Visibility.Collapsed;
            if (EmulatorPanel != null) EmulatorPanel.Visibility = Visibility.Visible;
            if (_tickTimer != null && !_tickTimer.IsEnabled) _tickTimer.Start();
        }

        private void BtnBackToStart_Click(object sender, RoutedEventArgs e)
        {
            if (_tickTimer != null && _tickTimer.IsEnabled) _tickTimer.Stop();
            Vm.MonitorDepth = 0;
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
                    if (string.IsNullOrEmpty(fileName) || !seen.Add(fileName)) continue;
                    if (!File.Exists(Path.Combine(dir, storedFile))) continue;
                    _recentJars.Add(new RecentJarEntry
                    {
                        FileName = fileName,
                        DisplayName = string.IsNullOrEmpty(displayName) ? fileName : displayName,
                        StoredFile = storedFile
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
                        + (entry.StoredFile ?? ""));
                }
                File.WriteAllLines(Path.Combine(dir, "index.txt"), lines.ToArray());
            }
            catch (Exception ex)
            {
                AppendLog("[Recent] Failed to save recent jars: " + ex.Message + "\n", false);
            }
        }

        private void AddRecentJar(string fileName, string displayName, byte[] data)
        {
            if (string.IsNullOrEmpty(fileName) || data == null) return;
            try
            {
                string dir = RecentJarsDir();
                string stored = SafeRecentFileName(fileName);
                File.WriteAllBytes(Path.Combine(dir, stored), data);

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
                    StoredFile = stored
                });
                while (_recentJars.Count > 20)
                {
                    var removed = _recentJars[_recentJars.Count - 1];
                    _recentJars.RemoveAt(_recentJars.Count - 1);
                    bool stillUsed = false;
                    foreach (var r in _recentJars)
                    {
                        if (string.Equals(r.StoredFile, removed.StoredFile, StringComparison.OrdinalIgnoreCase))
                        {
                            stillUsed = true;
                            break;
                        }
                    }
                    if (!stillUsed)
                    {
                        string oldPath = Path.Combine(dir, removed.StoredFile);
                        if (File.Exists(oldPath)) File.Delete(oldPath);
                    }
                }
                SaveRecentJars();
                RefreshRecentJarsUi();
            }
            catch (Exception ex)
            {
                AppendLog("[Recent] Could not cache recent jar: " + ex.Message + "\n", false);
            }
        }

        private void RefreshRecentJarsUi()
        {
            if (RecentJarsPanel == null) return;
            RecentJarsPanel.Children.Clear();
            if (TxtNoRecent != null)
            {
                TxtNoRecent.Visibility = _recentJars.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            foreach (var entry in _recentJars)
            {
                var item = entry;
                string label = string.Equals(item.DisplayName, item.FileName, StringComparison.OrdinalIgnoreCase)
                    ? item.FileName
                    : item.DisplayName + " (" + item.FileName + ")";
                var btn = new Button
                {
                    Content = label,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 6),
                    Tag = item
                };
                btn.Click += RecentJarButton_Click;
                RecentJarsPanel.Children.Add(btn);
            }
        }

        private void RecentJarButton_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as RecentJarEntry : null;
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

        // Runs MIDlet-1 from the loaded jar and shows its first screen.
        private void StartFirstMidlet()
        {
            if (_jarInfo == null) return;
            string midletClass = _jarInfo.Midlets.Count > 0 ? _jarInfo.Midlets[0].ClassName : _jarInfo.MidletMainClass;
            string midletName = _jarInfo.Midlets.Count > 0 ? _jarInfo.Midlets[0].Name : (_jarInfo.Name ?? midletClass);
            if (string.IsNullOrEmpty(midletClass)) return;
            try
            {
                Vm.MonitorDepth = 0;
                var table = JarClassLoader.Load(new MemoryStream(_jarData));
                var resourceLoader = JarClassLoader.ResourceLoader(_jarData);
                Connector.ResourceResolver = resourceLoader;
                Javax.AppProperties = _jarInfo.Attributes;
                Javax.StartMidlet(table, midletClass, resourceLoader);
                RenderScreen();
                AppendLog("Running " + midletName + ". Use the arrow keys, Enter and number keys.\n", false);
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
        }

        private static int MapKey(VirtualKey key)
        {
            return KeyMap.Lookup(key);
        }

        private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (LogOverlay != null && LogOverlay.Visibility == Visibility.Visible) return;
            if (EmulatorPanel == null || EmulatorPanel.Visibility != Visibility.Visible) return;
            int code = MapKey(e.Key);
            if (code == 0) return;
            try
            {
                Javax.LcduiDisplay.KeyPressed(code);
                RenderScreen();
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
            e.Handled = true;
        }

        // Keys pressed on the on-screen keypad go to the MIDlet exactly like hardware keys.
        private void OnVirtualKey(int code, bool down)
        {
            try
            {
                if (down) Javax.LcduiDisplay.KeyPressed(code);
                else Javax.LcduiDisplay.KeyReleased(code);
                RenderScreen();
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
        }

        private void ChkKeypad_Changed(object sender, RoutedEventArgs e)
        {
            if (KeypadPanel == null) return;
            KeypadPanel.Visibility = ChkKeypad != null && ChkKeypad.IsChecked == true
                ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Page_KeyUp(object sender, KeyRoutedEventArgs e)
        {
            if (LogOverlay != null && LogOverlay.Visibility == Visibility.Visible) return;
            if (EmulatorPanel == null || EmulatorPanel.Visibility != Visibility.Visible) return;
            int code = MapKey(e.Key);
            if (code == 0) return;
            Javax.LcduiDisplay.KeyReleased(code);
            RenderScreen();
            e.Handled = true;
        }

        private void AppendLog(string text, bool isError)
        {
            if (string.IsNullOrEmpty(text)) return;
            string snapshot;
            lock (_logLock)
            {
                _logBuilder.Append(text);
                if (_logBuilder.Length > 65536)
                {
                    _logBuilder.Remove(0, _logBuilder.Length - 32768);
                }
                if (isError) _hasLogError = true;
                snapshot = _logBuilder.ToString();
            }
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
                if (TxtFullLog != null) TxtFullLog.Text = snapshot;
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
            string snapshot;
            lock (_logLock)
            {
                _hasLogError = false;
                snapshot = _logBuilder.ToString();
            }
            if (TxtFullLog != null) TxtFullLog.Text = snapshot;
            SetLogButtonLabel("Log");
            if (BtnCopyLog != null) BtnCopyLog.Content = "Copy All";
            if (LogOverlay != null) LogOverlay.Visibility = Visibility.Visible;
        }

        private void BtnCloseLog_Click(object sender, RoutedEventArgs e)
        {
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
