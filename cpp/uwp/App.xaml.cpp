// C++/CX application shell. Port of uwp-template/App.xaml.cs.
#include "pch.h"
#if __has_include("App.g.hpp")
#pragma message("DIAG: App.g.hpp found")
#else
#pragma message("DIAG: App.g.hpp NOT found")
#endif
#if __has_include("App.g.hpp")
#include "App.g.hpp"
#endif
#include "App.xaml.h"
#include "MainPage.xaml.h"

using namespace LumiaApp;
using namespace Platform;
using namespace Windows::ApplicationModel::Activation;
using namespace Windows::UI::Xaml;
using namespace Windows::UI::Xaml::Controls;
using namespace Windows::Storage;

App::App() {
    InitializeComponent();
}

Frame^ App::EnsureRootFrame() {
    auto frame = dynamic_cast<Frame^>(Window::Current->Content);
    if (frame == nullptr) {
        frame = ref new Frame();
        Window::Current->Content = frame;
    }
    return frame;
}

void App::OnLaunched(LaunchActivatedEventArgs^ e) {
    Frame^ rootFrame = EnsureRootFrame();

    if (rootFrame->Content == nullptr) {
        rootFrame->Navigate(MainPage::typeid, e->Arguments);
    } else {
        auto page = dynamic_cast<MainPage^>(rootFrame->Content);
        if (page != nullptr && e->Arguments != nullptr && !e->Arguments->IsEmpty()) {
            page->HandleActivationArgument(e->Arguments);
        }
    }
    Window::Current->Activate();
}

void App::OnFileActivated(FileActivatedEventArgs^ args) {
    Frame^ rootFrame = EnsureRootFrame();

    if (rootFrame->Content == nullptr) {
        rootFrame->Navigate(MainPage::typeid);
    }
    auto page = dynamic_cast<MainPage^>(rootFrame->Content);
    if (page != nullptr && args != nullptr && args->Files != nullptr && args->Files->Size > 0) {
        auto file = dynamic_cast<StorageFile^>(args->Files->GetAt(0));
        if (file != nullptr) {
            page->HandleActivatedFile(file);
        }
    }
    Window::Current->Activate();
}

// C++/CX entry point: starts the XAML application with App as its instance.
[Platform::MTAThread]
int main(Platform::Array<Platform::String^>^) {
    Windows::UI::Xaml::Application::Start(ref new Windows::UI::Xaml::ApplicationInitializationCallback(
        [](Windows::UI::Xaml::ApplicationInitializationCallbackParams^) {
            ref new LumiaApp::App();
        }));
    return 0;
}
