using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;
using MicroEmu.Jar;

namespace LumiaApp
{
    public sealed partial class MainPage : Page
    {
        private readonly MicroEmu.Lcdui.Display _display = new MicroEmu.Lcdui.Display();
        private WriteableBitmap _bitmap;

        public MainPage()
        {
            this.InitializeComponent();
            this.Loaded += MainPage_Loaded;
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            _bitmap = new WriteableBitmap(MicroEmu.Lcdui.Displayable.ScreenWidth, MicroEmu.Lcdui.Displayable.ScreenHeight);
            ScreenImage.Source = _bitmap;
            _display.FrameReady += CopyFrameToBitmap;
            _display.SetCurrent(new MicroEmu.Lcdui.DemoScreen());
            _display.Render();
        }

        // Frame is ARGB ints (0xAARRGGBB). Little-endian bytes are B,G,R,A, which is the bitmap's BGRA order.
        private void CopyFrameToBitmap()
        {
            int[] frame = _display.Frame;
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
                TxtJarInfo.Text = info.Describe(file.Name);
            }
            catch (Exception ex)
            {
                TxtJarInfo.Text = "Could not read the jar: " + ex.Message;
            }
        }
    }
}
