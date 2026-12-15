using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage;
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
            public string IconFile;
        }

        private sealed class JarLaunchSettings
        {
            public int MidletIndex = 0;
            public int Width = 240;
            public int Height = 320;
            public double Scale = 1.0;
            public string Keypad = "keep";
        }

        private RecentJarEntry _settingsEntry;
        private string _pendingTileJar;
        private bool _screenPointerDown;
        private int _lastPointerX;
        private int _lastPointerY;
        private readonly UwpMediaSink _mediaSink;
        private byte[] _frameBytes;
        private Displayable _lastCmdDisplayable;
        private string _lastCmdSig;
        private volatile bool _logOverlayOpen;
        private object _activeTextInput;
        private bool _syncingHiddenInput;

        public MainPage()
        {
            this.InitializeComponent();
            _mediaSink = new UwpMediaSink(Dispatcher, AudioHostGrid);
            MicroEmu.Media.Manager.Sink = _mediaSink;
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

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            string arg = e != null ? e.Parameter as string : null;
            if (!string.IsNullOrEmpty(arg) && arg.StartsWith("recent:", StringComparison.Ordinal))
            {
                _pendingTileJar = arg.Substring("recent:".Length);
            }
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

            _tickTimer = new DispatcherTimer();
            _tickTimer.Interval = TimeSpan.FromMilliseconds(50);
            _tickTimer.Tick += TickTimer_Tick;

            if (!string.IsNullOrEmpty(_pendingTileJar))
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
            Displayable cur = Javax.LcduiDisplay.Current;
            int count = (cur != null && cur.Commands != null) ? cur.Commands.Count : 0;
            string sig = null;
            if (count > 0)
            {
                var sb = new System.Text.StringBuilder(count * 12);
                for (int i = 0; i < count; i++)
                {
                    var c = cur.Commands[i];
                    sb.Append(c != null ? (c.Label ?? "") : "").Append('\0');
                }
                sig = sb.ToString();
            }
            if (ReferenceEquals(cur, _lastCmdDisplayable) && sig == _lastCmdSig) return;
            _lastCmdDisplayable = cur;
            _lastCmdSig = sig;

            CommandButtonsPanel.Children.Clear();
            if (count == 0) return;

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
            int w = MicroEmu.Lcdui.Displayable.ScreenWidth;
            int h = MicroEmu.Lcdui.Displayable.ScreenHeight;
            if (_bitmap == null || _bitmap.PixelWidth != w || _bitmap.PixelHeight != h)
            {
                _bitmap = new WriteableBitmap(w, h);
                if (ScreenImage != null) ScreenImage.Source = _bitmap;
            }
            int[] frame = Javax.LcduiDisplay.Frame;
            if (frame == null || frame.Length < w * h) return;
            int byteCount = w * h * 4;
            if (_frameBytes == null || _frameBytes.Length != byteCount)
                _frameBytes = new byte[byteCount];
            System.Buffer.BlockCopy(frame, 0, _frameBytes, 0, byteCount);
            using (Stream s = _bitmap.PixelBuffer.AsStream())
            {
                s.Seek(0, SeekOrigin.Begin);
                s.Write(_frameBytes, 0, byteCount);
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
            if (_mediaSink != null) _mediaSink.StopAll();
            Rms.Reset();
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
            ShowEmulatorPage(midletName);
            StartFirstMidlet(settings.MidletIndex);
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
            HideTextInput();
            if (_tickTimer != null && _tickTimer.IsEnabled) _tickTimer.Stop();
            if (_mediaSink != null) _mediaSink.StopAll();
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
                    if (string.IsNullOrEmpty(fileName) || !seen.Add(fileName)) continue;
                    string jarPath = Path.Combine(dir, storedFile);
                    if (!File.Exists(jarPath)) continue;
                    string iconFile = IconFileName(storedFile);
                    if (!File.Exists(Path.Combine(dir, iconFile)))
                    {
                        try
                        {
                            byte[] jarBytes = File.ReadAllBytes(jarPath);
                            JarInfo info;
                            using (var ms = new MemoryStream(jarBytes)) info = JarReader.Read(ms);
                            SaveJarIcon(dir, storedFile, jarBytes, info);
                        }
                        catch { }
                    }
                    _recentJars.Add(new RecentJarEntry
                    {
                        FileName = fileName,
                        DisplayName = string.IsNullOrEmpty(displayName) ? fileName : displayName,
                        StoredFile = storedFile,
                        IconFile = iconFile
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
                    IconFile = IconFileName(stored)
                });
                while (_recentJars.Count > 20)
                {
                    var removed = _recentJars[_recentJars.Count - 1];
                    _recentJars.RemoveAt(_recentJars.Count - 1);
                    CleanupUnusedRecentFiles(dir, removed.StoredFile);
                }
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
                if (!string.Equals(item.DisplayName, item.FileName, StringComparison.OrdinalIgnoreCase))
                {
                    textPanel.Children.Add(new TextBlock
                    {
                        Text = item.FileName,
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

        private void RecentJarRemove_Click(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            var item = btn != null ? btn.Tag as RecentJarEntry : null;
            if (item == null) return;
            _recentJars.Remove(item);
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
                    "keypad=" + (s.Keypad ?? "keep")
                });
            }
            catch { }
        }

        private void ApplyLaunchSettings(JarLaunchSettings s)
        {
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

        private static void SelectComboByTag(ComboBox cmb, string tag)
        {
            if (cmb == null) return;
            foreach (object obj in cmb.Items)
            {
                var item = obj as ComboBoxItem;
                if (item != null && string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedItem = item;
                    return;
                }
            }
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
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

            SelectComboByTag(CmbSettingsResolution, s.Width + "x" + s.Height);
            SelectComboByTag(CmbSettingsScale, s.Scale.ToString(CultureInfo.InvariantCulture));
            SelectComboByTag(CmbSettingsKeypad, s.Keypad ?? "keep");

            if (JarSettingsOverlay != null) JarSettingsOverlay.Visibility = Visibility.Visible;
        }

        private JarLaunchSettings ReadSettingsFromOverlay()
        {
            var s = new JarLaunchSettings();
            var midletItem = CmbSettingsMidlet != null ? CmbSettingsMidlet.SelectedItem as ComboBoxItem : null;
            int mIdx;
            if (midletItem != null && int.TryParse(midletItem.Tag as string, out mIdx)) s.MidletIndex = mIdx;

            var resItem = CmbSettingsResolution != null ? CmbSettingsResolution.SelectedItem as ComboBoxItem : null;
            string resTag = resItem != null ? resItem.Tag as string : null;
            if (!string.IsNullOrEmpty(resTag))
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
            int idx = _jarInfo.Midlets.Count > 0 ? Math.Max(0, Math.Min(midletIndex, _jarInfo.Midlets.Count - 1)) : 0;
            string midletClass = _jarInfo.Midlets.Count > 0 ? _jarInfo.Midlets[idx].ClassName : _jarInfo.MidletMainClass;
            string midletName = _jarInfo.Midlets.Count > 0 ? _jarInfo.Midlets[idx].Name : (_jarInfo.Name ?? midletClass);
            if (string.IsNullOrEmpty(midletClass)) return;
            byte[] jarBytes = _jarData;
            var attrs = _jarInfo.Attributes;
            try
            {
                if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = "Loading " + midletName + "...";
                await System.Threading.Tasks.Task.Run(() =>
                {
                    Vm.MonitorDepth = 0;
                    Vm.Log("[Scan] Scanning jar audio resources...");
                    JarClassLoader.LogAudioResources(jarBytes, msg => Vm.Log(msg));
                    var table = JarClassLoader.Load(new MemoryStream(jarBytes));
                    var resourceLoader = JarClassLoader.ResourceLoader(jarBytes);
                    Connector.ResourceResolver = resourceLoader;
                    Javax.AppProperties = attrs;
                    Javax.StartMidlet(table, midletClass, resourceLoader);
                });
                if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = midletName;
                RenderScreen();
                AppendLog("Running " + midletName + ". Use the arrow keys, Enter and number keys.\n", false);
            }
            catch (Exception ex)
            {
                if (TxtEmulatorTitle != null) TxtEmulatorTitle.Text = midletName;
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
            if (JarSettingsOverlay != null && JarSettingsOverlay.Visibility == Visibility.Visible) return;
            if (EmulatorPanel == null || EmulatorPanel.Visibility != Visibility.Visible) return;
            if (HiddenInputBox != null && FocusManager.GetFocusedElement() == HiddenInputBox) return;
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
                if (down && _activeTextInput != null) SyncHiddenInputFromTarget();
                RenderScreen();
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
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

        private static InputScope BuildInputScope(int constraints)
        {
            var scope = new InputScope();
            var name = new InputScopeName();
            switch (constraints & MicroEmu.Lcdui.TextField.CONSTRAINT_MASK)
            {
                case MicroEmu.Lcdui.TextField.NUMERIC:
                case MicroEmu.Lcdui.TextField.DECIMAL:
                    name.NameValue = InputScopeNameValue.Number;
                    break;
                case MicroEmu.Lcdui.TextField.PHONENUMBER:
                    name.NameValue = InputScopeNameValue.TelephoneNumber;
                    break;
                case MicroEmu.Lcdui.TextField.EMAILADDR:
                    name.NameValue = InputScopeNameValue.EmailSmtpAddress;
                    break;
                case MicroEmu.Lcdui.TextField.URL:
                    name.NameValue = InputScopeNameValue.Url;
                    break;
                default:
                    name.NameValue = InputScopeNameValue.Default;
                    break;
            }
            scope.Names.Add(name);
            return scope;
        }

        private void SyncHiddenInputFromTarget()
        {
            if (HiddenInputBox == null || _activeTextInput == null) return;
            string text = "";
            int caret = 0;
            int maxSize = 0;
            int constraints = 0;
            bool acceptsReturn = false;

            var tf = _activeTextInput as MicroEmu.Lcdui.TextField;
            if (tf != null)
            {
                text = tf.GetString() ?? "";
                caret = tf.GetCaretPosition();
                maxSize = tf.GetMaxSize();
                constraints = tf.GetConstraints();
            }
            else
            {
                var tb = _activeTextInput as MicroEmu.Lcdui.TextBox;
                if (tb == null) return;
                text = tb.GetString() ?? "";
                caret = tb.GetCaretPosition();
                maxSize = tb.GetMaxSize();
                constraints = tb.GetConstraints();
                acceptsReturn = true;
            }

            _syncingHiddenInput = true;
            try
            {
                HiddenInputBox.MaxLength = maxSize > 0 ? maxSize : 0;
                HiddenInputBox.AcceptsReturn = acceptsReturn;
                HiddenInputBox.InputScope = BuildInputScope(constraints);
                HiddenInputBox.Text = text;
                int clamped = Math.Max(0, Math.Min(text.Length, caret));
                HiddenInputBox.SelectionStart = clamped;
                HiddenInputBox.SelectionLength = 0;
            }
            finally
            {
                _syncingHiddenInput = false;
            }
        }

        private void ShowTextInputFor(object target)
        {
            if (HiddenInputBox == null) return;
            _activeTextInput = target;
            SyncHiddenInputFromTarget();
            HiddenInputBox.Focus(FocusState.Programmatic);
            try
            {
                Windows.UI.ViewManagement.InputPane.GetForCurrentView().TryShow();
            }
            catch { }
        }

        private void HideTextInput()
        {
            _activeTextInput = null;
            try
            {
                Windows.UI.ViewManagement.InputPane.GetForCurrentView().TryHide();
            }
            catch { }
            if (HiddenInputBox != null && FocusManager.GetFocusedElement() == HiddenInputBox)
            {
                HiddenInputBox.IsEnabled = false;
                HiddenInputBox.IsEnabled = true;
            }
        }

        private void HiddenInputBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_syncingHiddenInput || _activeTextInput == null || HiddenInputBox == null) return;
            string raw = HiddenInputBox.Text ?? "";
            int caret = HiddenInputBox.SelectionStart;

            string sanitized = raw;
            int newCaret = caret;
            var tf = _activeTextInput as MicroEmu.Lcdui.TextField;
            if (tf != null)
            {
                tf.ApplyHostText(raw, caret);
                sanitized = tf.GetString() ?? "";
                newCaret = tf.GetCaretPosition();
            }
            else
            {
                var tb = _activeTextInput as MicroEmu.Lcdui.TextBox;
                if (tb == null) return;
                tb.ApplyHostText(raw, caret);
                sanitized = tb.GetString() ?? "";
                newCaret = tb.GetCaretPosition();
            }

            if (!string.Equals(sanitized, raw, StringComparison.Ordinal))
            {
                _syncingHiddenInput = true;
                try
                {
                    HiddenInputBox.Text = sanitized;
                    HiddenInputBox.SelectionStart = Math.Max(0, Math.Min(sanitized.Length, newCaret));
                }
                finally
                {
                    _syncingHiddenInput = false;
                }
            }
            RenderScreen();
        }

        private void HiddenInputBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                HideTextInput();
                return;
            }
            if (e.Key == VirtualKey.Enter && _activeTextInput is MicroEmu.Lcdui.TextField)
            {
                e.Handled = true;
                HideTextInput();
            }
        }

        private void HiddenInputBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // Keep _activeTextInput null when focus leaves the hidden box unless re-requested.
            if (!_syncingHiddenInput)
            {
                _activeTextInput = null;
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
            if (EmulatorPanel == null || EmulatorPanel.Visibility != Visibility.Visible) return;
            int x, y;
            if (!MapScreenPoint(e, out x, out y)) return;
            _screenPointerDown = true;
            _lastPointerX = x;
            _lastPointerY = y;
            ScreenImage.CapturePointer(e.Pointer);
            e.Handled = true;
            try
            {
                Javax.LcduiDisplay.PointerPressed(x, y);
                RenderScreen();
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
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
            try
            {
                Javax.LcduiDisplay.PointerDragged(x, y);
                RenderScreen();
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
        }

        private void ScreenImage_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_screenPointerDown) return;
            _screenPointerDown = false;
            ScreenImage.ReleasePointerCapture(e.Pointer);
            int x = _lastPointerX, y = _lastPointerY;
            MapScreenPoint(e, out x, out y);
            e.Handled = true;
            try
            {
                Javax.LcduiDisplay.PointerReleased(x, y);
                RenderScreen();
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
        }

        private void ScreenImage_PointerCanceled(object sender, PointerRoutedEventArgs e)
        {
            if (!_screenPointerDown) return;
            _screenPointerDown = false;
            try
            {
                Javax.LcduiDisplay.PointerReleased(_lastPointerX, _lastPointerY);
                RenderScreen();
            }
            catch (Exception ex)
            {
                AppendLog("\nThe MIDlet stopped: " + ex + "\n", true);
            }
        }

        private void ScreenImage_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            if (!_screenPointerDown) return;
            _screenPointerDown = false;
            try
            {
                Javax.LcduiDisplay.PointerReleased(_lastPointerX, _lastPointerY);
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
            if (JarSettingsOverlay != null && JarSettingsOverlay.Visibility == Visibility.Visible) return;
            if (EmulatorPanel == null || EmulatorPanel.Visibility != Visibility.Visible) return;
            if (HiddenInputBox != null && FocusManager.GetFocusedElement() == HiddenInputBox) return;
            int code = MapKey(e.Key);
            if (code == 0) return;
            Javax.LcduiDisplay.KeyReleased(code);
            RenderScreen();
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
