// C++/CX application shell. Port of uwp-template/App.xaml.cs.
#include "pch.h"
#include "App.xaml.h"
#include "MainPage.xaml.h"

#include <cstdio>
#include <fstream>
#include <mutex>
#include <string>

using namespace LumiaApp;
using namespace Platform;
using namespace Windows::ApplicationModel::Activation;
using namespace Windows::UI::Xaml;
using namespace Windows::UI::Xaml::Controls;
using namespace Windows::Storage;

App::App() {
    InitializeComponent();
    this->UnhandledException += ref new UnhandledExceptionEventHandler(this, &App::OnUnhandledException);
}

void App::OnUnhandledException(Object^ sender, UnhandledExceptionEventArgs^ e) {
    wchar_t hr_buf[32]{};
    swprintf_s(hr_buf, L"0x%08X", static_cast<unsigned int>(e->Exception.Value));
    std::wstring msg = L"[CRASH] UnhandledException (" + std::wstring(hr_buf) + L"): ";
    if (e->Message != nullptr && !e->Message->IsEmpty()) {
        msg += e->Message->Data();
    } else {
        msg += L"(no message)";
    }

    try {
        OutputDebugStringW((msg + L"\n").c_str());
        static std::mutex crash_log_mutex;
        std::lock_guard<std::mutex> lock(crash_log_mutex);
        std::wstring local_path = ApplicationData::Current->LocalFolder->Path->Data();
        std::wofstream ofs(local_path + L"\\microemu.log", std::ios::app | std::ios::binary);
        if (ofs.is_open()) {
            ofs << msg << L"\r\n";
            ofs.flush();
        }
        std::wofstream last_ofs(local_path + L"\\last_crash.log", std::ios::app | std::ios::binary);
        if (last_ofs.is_open()) {
            last_ofs << msg << L"\r\n";
            last_ofs.flush();
        }
    } catch (...) {}

    try {
        auto frame = dynamic_cast<Frame^>(Window::Current != nullptr ? Window::Current->Content : nullptr);
        auto page = dynamic_cast<MainPage^>(frame != nullptr ? frame->Content : nullptr);
        if (page != nullptr) {
            page->ShowCrashLog(ref new String(msg.c_str()));
            e->Handled = true;
        }
    } catch (...) {}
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
