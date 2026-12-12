using System;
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

        public MainPage()
        {
            this.InitializeComponent();
            // The CLDC runtime written in Java (java.util, java.io, StringBuffer) ships as an embedded jar.
            JarClassLoader.RuntimeProvider = () => System.Reflection.IntrospectionExtensions
                .GetTypeInfo(typeof(MainPage)).Assembly.GetManifestResourceStream("MicroEmu.rt.jar");
            this.Loaded += MainPage_Loaded;
            this.KeyDown += Page_KeyDown;
            this.KeyUp += Page_KeyUp;
            KeypadPanel.Children.Add(VirtualKeypad.Build(OnVirtualKey));
            WireRecordStorePersistence();
        }

        // RecordStores live in the app's local folder so saves survive a restart.
        private static string RmsFile(string name)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in name)
                sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            string dir = Path.Combine(ApplicationData.Current.LocalFolder.Path, "rms");
            return Path.Combine(dir, sb.ToString() + ".dat");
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
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            ShowLastCrash();
            try
            {
                _bitmap = new WriteableBitmap(MicroEmu.Lcdui.Displayable.ScreenWidth, MicroEmu.Lcdui.Displayable.ScreenHeight);
                ScreenImage.Source = _bitmap;
                Javax.LcduiDisplay.FrameReady += CopyFrameToBitmap;
                Javax.LcduiDisplay.SetCurrent(new MicroEmu.Lcdui.DemoScreen());
                RenderScreen();

                _tickTimer = new DispatcherTimer();
                _tickTimer.Interval = TimeSpan.FromMilliseconds(50);
                _tickTimer.Tick += TickTimer_Tick;
                _tickTimer.Start();
            }
            catch (Exception ex)
            {
                TxtJarInfo.Text = "Start-up failed: " + ex;
            }
        }

        // A crash from the previous run is saved by App; show it once so the cause is visible.
        private void ShowLastCrash()
        {
            try
            {
                string path = Path.Combine(ApplicationData.Current.LocalFolder.Path, App.CrashLogName);
                if (!File.Exists(path)) return;
                string text = File.ReadAllText(path);
                File.Delete(path);
                if (text.Length > 1500) text = text.Substring(0, 1500);
                TxtJarInfo.Text = "The app closed unexpectedly last time:\n" + text;
            }
            catch (Exception)
            {
                // Showing the old crash is best effort.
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
                TxtJarInfo.Text += "\nThe MIDlet stopped: " + ex.Message;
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
                if (cur.CommandListener != null)
                {
                    cur.CommandListener.CommandAction(cmd, cur);
                }
                RenderScreen();
            }
            catch (Exception ex)
            {
                TxtJarInfo.Text += "\nThe MIDlet stopped: " + ex.Message;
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
                JarInfo info;
                using (var ms = new MemoryStream(data))
                {
                    info = JarReader.Read(ms);
                }
                _jarData = data;
                _jarInfo = info;
                TxtJarInfo.Text = info.Describe(file.Name);
                StartFirstMidlet();
            }
            catch (Exception ex)
            {
                TxtJarInfo.Text = "Could not read the jar: " + ex.Message;
            }
        }

        // Runs MIDlet-1 from the loaded jar and shows its first screen.
        private void StartFirstMidlet()
        {
            if (_jarInfo == null || _jarInfo.Midlets.Count == 0) return;
            try
            {
                var table = JarClassLoader.Load(new MemoryStream(_jarData));
                var resourceLoader = JarClassLoader.ResourceLoader(_jarData);
                Connector.ResourceResolver = resourceLoader;
                Javax.AppProperties = _jarInfo.Attributes;
                Javax.StartMidlet(table, _jarInfo.Midlets[0].ClassName, resourceLoader);
                RenderScreen();
                TxtJarInfo.Text += "\nRunning " + _jarInfo.Midlets[0].Name + ". Use the arrow keys, Enter and number keys.";
            }
            catch (Exception ex)
            {
                TxtJarInfo.Text += "\nThe MIDlet stopped: " + ex.Message;
            }
        }

        private static int MapKey(VirtualKey key)
        {
            switch (key)
            {
                case VirtualKey.Up: return GameAction.CODE_UP;
                case VirtualKey.Down: return GameAction.CODE_DOWN;
                case VirtualKey.Left: return GameAction.CODE_LEFT;
                case VirtualKey.Right: return GameAction.CODE_RIGHT;
                case VirtualKey.Enter: return GameAction.CODE_SELECT;
                case VirtualKey.Multiply: return GameAction.KEY_STAR;
                case VirtualKey.F1: return GameAction.CODE_SOFT1;
                case VirtualKey.F2: return GameAction.CODE_SOFT2;
                case (VirtualKey)187: return GameAction.KEY_POUND; // '+' / '#' key on standard keyboards
            }
            if (key >= VirtualKey.Number0 && key <= VirtualKey.Number9) return (int)key;
            if (key >= VirtualKey.NumberPad0 && key <= VirtualKey.NumberPad9)
                return GameAction.KEY_NUM0 + ((int)key - (int)VirtualKey.NumberPad0);
            return 0;
        }

        private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            int code = MapKey(e.Key);
            if (code == 0) return;
            try
            {
                Javax.LcduiDisplay.KeyPressed(code);
                RenderScreen();
            }
            catch (Exception ex)
            {
                TxtJarInfo.Text += "\nThe MIDlet stopped: " + ex.Message;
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
                TxtJarInfo.Text += "\nThe MIDlet stopped: " + ex.Message;
            }
        }

        private void ChkKeypad_Changed(object sender, RoutedEventArgs e)
        {
            KeypadPanel.Visibility = ChkKeypad.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Page_KeyUp(object sender, KeyRoutedEventArgs e)
        {
            int code = MapKey(e.Key);
            if (code == 0) return;
            try
            {
                Javax.LcduiDisplay.KeyReleased(code);
                RenderScreen();
            }
            catch (Exception ex)
            {
                TxtJarInfo.Text += "\nThe MIDlet stopped: " + ex.Message;
            }
            e.Handled = true;
        }
    }
}
