// C++/CX application shell. Port of uwp-template/App.xaml.cs.
#include "pch.h"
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

void App::EnsureRootFrame(Frame^% frame) {
    frame = dynamic_cast<Frame^>(Window::Current->Content);
    if (frame == nullptr) {
        frame = ref new Frame();
        Window::Current->Content = frame;
    }
}

void App::OnLaunched(LaunchActivatedEventArgs^ e) {
    Frame^ rootFrame = nullptr;
    EnsureRootFrame(rootFrame);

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
    Frame^ rootFrame = nullptr;
    EnsureRootFrame(rootFrame);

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
