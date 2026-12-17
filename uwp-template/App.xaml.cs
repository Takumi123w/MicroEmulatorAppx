using System;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace LumiaApp
{
    sealed partial class App : Application
    {
        public App()
        {
            this.InitializeComponent();
            this.Suspending += OnSuspending;
        }

        private void OnSuspending(object sender, Windows.ApplicationModel.SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            try
            {
                MainPage.SaveCurrentVmState();
            }
            finally
            {
                deferral.Complete();
            }
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            Frame rootFrame = Window.Current.Content as Frame;
            if (rootFrame == null)
            {
                rootFrame = new Frame();
                Window.Current.Content = rootFrame;
            }
            if (rootFrame.Content == null)
            {
                rootFrame.Navigate(typeof(MainPage), e.Arguments);
            }
            else
            {
                var page = rootFrame.Content as MainPage;
                if (page != null && !string.IsNullOrEmpty(e.Arguments))
                {
                    page.HandleActivationArgument(e.Arguments);
                }
            }
            Window.Current.Activate();
        }

        protected override void OnFileActivated(FileActivatedEventArgs args)
        {
            Frame rootFrame = Window.Current.Content as Frame;
            if (rootFrame == null)
            {
                rootFrame = new Frame();
                Window.Current.Content = rootFrame;
            }
            if (rootFrame.Content == null)
            {
                rootFrame.Navigate(typeof(MainPage));
            }
            var page = rootFrame.Content as MainPage;
            if (page != null && args != null && args.Files != null && args.Files.Count > 0)
            {
                var file = args.Files[0] as Windows.Storage.StorageFile;
                if (file != null) page.HandleActivatedFile(file);
            }
            Window.Current.Activate();
        }
    }
}
