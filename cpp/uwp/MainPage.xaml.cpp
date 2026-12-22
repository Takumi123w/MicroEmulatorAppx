// C++/CX start page and emulator shell. Port of uwp-template/MainPage.xaml.cs.
#include "pch.h"
#include "MainPage.xaml.h"

#include <robuffer.h>
#include <wrl/client.h>

#include <algorithm>
#include <atomic>
#include <chrono>
#include <cstdint>
#include <cstring>
#include <fstream>
#include <memory>
#include <sstream>
#include <string>
#include <vector>

#include "interp/class_table.hpp"
#include "interp/host_bridge.hpp"
#include "interp/javax.hpp"
#include "interp/rms.hpp"
#include "interp/vm.hpp"
#include "jar/jar_reader.hpp"
#include "lcdui/display.hpp"
#include "lcdui/displayable.hpp"

using namespace LumiaApp;
using namespace Platform;
using namespace Windows::ApplicationModel;
using namespace Windows::ApplicationModel::DataTransfer;
using namespace Windows::Foundation;
using namespace Windows::Storage;
using namespace Windows::Storage::Pickers;
using namespace Windows::Storage::Streams;
using namespace Windows::UI::Core;
using namespace Windows::UI::Xaml;
using namespace Windows::UI::Xaml::Controls;
using namespace Windows::UI::Xaml::Input;
using namespace Windows::UI::Xaml::Media::Imaging;

using microemu::interp::ClassTable;
using microemu::interp::JarClassLoader;
using microemu::interp::Javax;
using microemu::interp::LibraryHost;
using microemu::interp::RecordBytes;
using microemu::interp::RecordStores;
using microemu::interp::Vm;
using microemu::jar::JarInfo;
using microemu::lcdui::Displayable;

namespace {

std::string to_utf8(const std::wstring& w) {
    if (w.empty()) return {};
    int needed = WideCharToMultiByte(CP_UTF8, 0, w.data(), static_cast<int>(w.size()), nullptr, 0, nullptr, nullptr);
    if (needed <= 0) return {};
    std::string out(static_cast<std::size_t>(needed), '\0');
    WideCharToMultiByte(CP_UTF8, 0, w.data(), static_cast<int>(w.size()), &out[0], needed, nullptr, nullptr);
    return out;
}

std::string to_utf8(String^ s) {
    if (s == nullptr || s->IsEmpty()) return {};
    return to_utf8(std::wstring(s->Data()));
}

std::wstring from_utf8(const std::string& s) {
    if (s.empty()) return {};
    int needed = MultiByteToWideChar(CP_UTF8, 0, s.data(), static_cast<int>(s.size()), nullptr, 0);
    if (needed <= 0) return {};
    std::wstring out(static_cast<std::size_t>(needed), L'\0');
    MultiByteToWideChar(CP_UTF8, 0, s.data(), static_cast<int>(s.size()), &out[0], needed);
    return out;
}

String^ to_platform(const std::string& s) {
    return ref new String(from_utf8(s).c_str());
}

std::string sanitize_key(const std::string& raw) {
    std::string out;
    out.reserve(raw.size());
    for (unsigned char c : raw) {
        if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
            (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.') {
            out.push_back(static_cast<char>(c));
        } else {
            out.push_back('_');
        }
    }
    if (out.empty()) out = "default";
    return out;
}

std::string class_to_internal(std::string cls) {
    std::replace(cls.begin(), cls.end(), '.', '/');
    return cls;
}

std::vector<std::uint8_t> buffer_to_bytes(IBuffer^ buf) {
    std::vector<std::uint8_t> out;
    if (buf == nullptr || buf->Length == 0) return out;
    out.resize(buf->Length);
    auto reader = DataReader::FromBuffer(buf);
    reader->ReadBytes(ArrayReference<unsigned char>(out.data(), out.size()));
    return out;
}

bool read_local_file_bytes(const std::wstring& path, std::vector<std::uint8_t>& out) {
    std::ifstream f(path, std::ios::binary | std::ios::ate);
    if (!f) return false;
    std::streamsize sz = f.tellg();
    if (sz < 0) return false;
    f.seekg(0, std::ios::beg);
    out.resize(static_cast<std::size_t>(sz));
    if (sz > 0 && !f.read(reinterpret_cast<char*>(out.data()), sz)) return false;
    return true;
}

bool write_local_file_bytes(const std::wstring& path, const std::vector<std::uint8_t>& data) {
    std::ofstream f(path, std::ios::binary | std::ios::trunc);
    if (!f) return false;
    if (!data.empty()) {
        f.write(reinterpret_cast<const char*>(data.data()), static_cast<std::streamsize>(data.size()));
    }
    return f.good();
}

void install_rms_persistence(const std::string& jar_scope) {
    std::wstring base = std::wstring(ApplicationData::Current->LocalFolder->Path->Data()) + L"\\rms\\" +
                        from_utf8(sanitize_key(jar_scope));
    CreateDirectoryW((std::wstring(ApplicationData::Current->LocalFolder->Path->Data()) + L"\\rms").c_str(), nullptr);
    CreateDirectoryW(base.c_str(), nullptr);

    auto& rs = RecordStores::instance();
    rs.reset();
    rs.load = [base](const std::string& name) -> std::optional<RecordBytes> {
        std::wstring path = base + L"\\" + from_utf8(sanitize_key(name)) + L".rms";
        std::vector<std::uint8_t> bytes;
        if (!read_local_file_bytes(path, bytes)) return std::nullopt;
        return bytes;
    };
    rs.save = [base](const std::string& name, const std::optional<RecordBytes>& data) {
        std::wstring path = base + L"\\" + from_utf8(sanitize_key(name)) + L".rms";
        if (!data.has_value()) {
            DeleteFileW(path.c_str());
            return;
        }
        write_local_file_bytes(path, *data);
    };
    rs.list_persisted = [base]() -> std::vector<std::string> {
        std::vector<std::string> names;
        WIN32_FIND_DATAW fd{};
        HANDLE h = FindFirstFileW((base + L"\\*.rms").c_str(), &fd);
        if (h == INVALID_HANDLE_VALUE) return names;
        do {
            if (!(fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)) {
                std::wstring fn(fd.cFileName);
                if (fn.size() > 4) {
                    names.push_back(to_utf8(fn.substr(0, fn.size() - 4)));
                }
            }
        } while (FindNextFileW(h, &fd));
        FindClose(h);
        return names;
    };
}

void clear_rms_scope(const std::string& jar_scope) {
    std::wstring base = std::wstring(ApplicationData::Current->LocalFolder->Path->Data()) + L"\\rms\\" +
                        from_utf8(sanitize_key(jar_scope));
    WIN32_FIND_DATAW fd{};
    HANDLE h = FindFirstFileW((base + L"\\*.rms").c_str(), &fd);
    if (h != INVALID_HANDLE_VALUE) {
        do {
            if (!(fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)) {
                DeleteFileW((base + L"\\" + fd.cFileName).c_str());
            }
        } while (FindNextFileW(h, &fd));
        FindClose(h);
    }
    RecordStores::instance().reset();
}

}  // namespace

namespace LumiaApp {

struct EmulatorSession {
    std::string file_name;
    std::vector<std::uint8_t> jar_bytes;
    std::vector<std::uint8_t> rt_bytes;
    JarInfo info;
    std::shared_ptr<ClassTable> classes;
    std::shared_ptr<LibraryHost> host;
    std::shared_ptr<Vm> vm;
    std::atomic<bool> stop_requested{false};
    std::chrono::steady_clock::time_point last_tick{};
};

}  // namespace LumiaApp

ref class SessionHolder sealed {
internal:
    std::shared_ptr<EmulatorSession> session;
};

namespace {

std::shared_ptr<EmulatorSession> get_session(Object^ holder) {
    auto sh = dynamic_cast<SessionHolder^>(holder);
    return sh ? sh->session : nullptr;
}

}  // namespace

MainPage::MainPage()
    : log_text_(ref new String(L"")),
      frame_width_(240),
      frame_height_(320),
      pointer_down_(false),
      active_pointer_id_(0),
      session_holder_(ref new SessionHolder()) {
    InitializeComponent();
    ShowStartPage();

    // Wire VM diagnostics into the in-app log buffer (marshaled to UI thread).
    Platform::WeakReference weak_this(this);
    Vm::log_sink = [weak_this](const std::string& msg) {
        auto self = weak_this.Resolve<MainPage>();
        if (self != nullptr) {
            self->AppendLog(to_platform(msg));
        }
    };

    render_timer_ = ref new DispatcherTimer();
    TimeSpan interval{};
    interval.Duration = 333333;  // ~33.3 ms (30 Hz)
    render_timer_->Interval = interval;
    render_timer_->Tick += ref new EventHandler<Object^>(this, &MainPage::OnRenderTick);
}

void MainPage::AppendLog(String^ line) {
    if (line == nullptr) return;
    if (Dispatcher != nullptr && !Dispatcher->HasThreadAccess) {
        Platform::WeakReference weak_this(this);
        Dispatcher->RunAsync(
            CoreDispatcherPriority::Normal,
            ref new DispatchedHandler([weak_this, line]() {
                auto self = weak_this.Resolve<MainPage>();
                if (self != nullptr) {
                    self->AppendLog(line);
                }
            }));
        return;
    }

    std::wstring text = log_text_->Data();
    if (!text.empty()) {
        text += L"\n";
    }
    text += line->Data();
    // Cap log buffer to keep TextBlock responsive on Windows 10 Mobile.
    constexpr std::size_t kMaxChars = 64000;
    if (text.size() > kMaxChars) {
        text = text.substr(text.size() - kMaxChars);
    }
    log_text_ = ref new String(text.c_str());
    if (LogOverlay->Visibility == Windows::UI::Xaml::Visibility::Visible) {
        TxtFullLog->Text = log_text_;
    }
}

void MainPage::ShowOverlay(UIElement^ overlay, bool visible) {
    overlay->Visibility = visible ? Windows::UI::Xaml::Visibility::Visible
                                  : Windows::UI::Xaml::Visibility::Collapsed;
}

void MainPage::ShowStartPage() {
    ShowOverlay(StartPagePanel, true);
    ShowOverlay(EmulatorPanel, false);
}

void MainPage::ShowEmulatorPanel() {
    ShowOverlay(StartPagePanel, false);
    ShowOverlay(EmulatorPanel, true);
}

void MainPage::NotPortedYet(String^ what) {
    std::wstring line = L"not yet ported: ";
    line += what->Data();
    AppendLog(ref new String(line.c_str()));
}

void MainPage::HandleActivationArgument(String^ argument) {
    if (argument != nullptr && !argument->IsEmpty()) {
        AppendLog(L"[Activation] argument: " + argument);
    }
}

void MainPage::HandleActivatedFile(StorageFile^ file) {
    if (file != nullptr) {
        OpenJarFile(file);
    }
}

void MainPage::OpenJarFile(StorageFile^ file) {
    if (file == nullptr) return;
    String^ file_name = file->Name;
    AppendLog(L"[Open] reading " + file_name + L"...");

    Platform::WeakReference weak_this(this);
    concurrency::create_task(FileIO::ReadBufferAsync(file)).then([weak_this, file_name](IBuffer^ buf) {
        auto self = weak_this.Resolve<MainPage>();
        if (self == nullptr) return;
        try {
            auto bytes = buffer_to_bytes(buf);
            if (bytes.empty()) {
                self->AppendLog(L"[Open] error: file is empty");
                return;
            }
            auto info = microemu::jar::read_jar(bytes);
            auto sess = std::make_shared<EmulatorSession>();
            sess->file_name = to_utf8(file_name);
            sess->jar_bytes = std::move(bytes);
            sess->info = std::move(info);

            auto sh = safe_cast<SessionHolder^>(self->session_holder_);
            sh->session = sess;

            self->AppendLog(to_platform(sess->info.describe(sess->file_name)));
            self->PopulateJarSettings();
            self->ShowOverlay(self->JarSettingsOverlay, true);
        } catch (const std::exception& ex) {
            self->AppendLog(L"[Open] failed: " + to_platform(ex.what()));
        }
    }, concurrency::task_continuation_context::use_current());
}

void MainPage::PopulateJarSettings() {
    auto sess = get_session(session_holder_);
    if (!sess) return;

    TxtSettingsJarName->Text = to_platform(sess->info.name.value_or(sess->file_name));
    CmbSettingsMidlet->Items->Clear();
    if (!sess->info.midlets.empty()) {
        for (const auto& m : sess->info.midlets) {
            auto item = ref new ComboBoxItem();
            item->Content = to_platform(m.name.empty() ? m.class_name : m.name);
            item->Tag = to_platform(m.class_name);
            CmbSettingsMidlet->Items->Append(item);
        }
        CmbSettingsMidlet->SelectedIndex = 0;
    } else if (sess->info.midlet_main_class.has_value()) {
        auto item = ref new ComboBoxItem();
        item->Content = to_platform(*sess->info.midlet_main_class);
        item->Tag = to_platform(*sess->info.midlet_main_class);
        CmbSettingsMidlet->Items->Append(item);
        CmbSettingsMidlet->SelectedIndex = 0;
    }
    TxtSettingsStatus->Text = L"Ready to launch (" + sess->info.entries.size().ToString() + L" entries)";
}

void MainPage::ReadSelectedResolution(int* out_w, int* out_h) {
    int w = 240;
    int h = 320;
    auto item = dynamic_cast<ComboBoxItem^>(CmbSettingsResolution->SelectedItem);
    if (item != nullptr) {
        auto tag = dynamic_cast<String^>(item->Tag);
        if (tag != nullptr) {
            std::string t = to_utf8(tag);
            if (t == "custom") {
                int cw = _wtoi(TxtCustomWidth->Text->Data());
                int ch = _wtoi(TxtCustomHeight->Text->Data());
                if (cw >= 64 && cw <= 1920) w = cw;
                if (ch >= 64 && ch <= 1920) h = ch;
            } else {
                auto x_pos = t.find('x');
                if (x_pos != std::string::npos) {
                    int tw = std::atoi(t.substr(0, x_pos).c_str());
                    int th = std::atoi(t.substr(x_pos + 1).c_str());
                    if (tw >= 64 && th >= 64) {
                        w = tw;
                        h = th;
                    }
                }
            }
        }
    }
    *out_w = w;
    *out_h = h;
}

void MainPage::StopEmulator() {
    if (render_timer_ != nullptr && render_timer_->IsEnabled) {
        render_timer_->Stop();
    }
    auto sess = get_session(session_holder_);
    if (sess) {
        sess->stop_requested.store(true);
        if (sess->vm) {
            sess->vm->stop();
        }
    }
    pointer_down_ = false;
}

void MainPage::LaunchCurrentJar() {
    auto sess = get_session(session_holder_);
    if (!sess || sess->jar_bytes.empty()) {
        TxtSettingsStatus->Text = L"No JAR loaded.";
        return;
    }

    StopEmulator();
    sess->stop_requested.store(false);

    std::string main_class;
    auto mid_item = dynamic_cast<ComboBoxItem^>(CmbSettingsMidlet->SelectedItem);
    if (mid_item != nullptr && mid_item->Tag != nullptr) {
        main_class = to_utf8(safe_cast<String^>(mid_item->Tag));
    } else if (sess->info.midlet_main_class.has_value()) {
        main_class = *sess->info.midlet_main_class;
    }
    if (main_class.empty()) {
        TxtSettingsStatus->Text = L"No MIDlet-1 main class found in manifest.";
        AppendLog(L"[Launch] error: no MIDlet main class in manifest");
        return;
    }

    ReadSelectedResolution(&frame_width_, &frame_height_);
    Displayable::screen_width = frame_width_;
    Displayable::screen_height = frame_height_;

    frame_bitmap_ = ref new WriteableBitmap(frame_width_, frame_height_);
    ScreenImage->Source = frame_bitmap_;

    TxtEmulatorTitle->Text = to_platform(sess->info.name.value_or(sess->file_name));
    ShowOverlay(JarSettingsOverlay, false);
    ShowEmulatorPanel();

    // Load bundled Runtime\rt.jar if present.
    sess->rt_bytes.clear();
    std::wstring rt_path = std::wstring(Package::Current->InstalledLocation->Path->Data()) + L"\\Runtime\\rt.jar";
    if (read_local_file_bytes(rt_path, sess->rt_bytes)) {
        AppendLog(L"[Load] rt.jar loaded (" + sess->rt_bytes.size().ToString() + L" bytes)");
    } else {
        AppendLog(L"[Load] warning: Runtime\\rt.jar not found, continuing with JAR classes only");
    }

    // Install RMS persistence and resource loader.
    install_rms_persistence(sess->file_name);
    Javax::set_resource_loader(JarClassLoader::resource_loader(sess->jar_bytes));
    Javax::display().reset();

    try {
        sess->classes = JarClassLoader::load(sess->rt_bytes.empty() ? nullptr : &sess->rt_bytes,
                                             sess->jar_bytes.data(), sess->jar_bytes.size());
        sess->host = std::make_shared<LibraryHost>();
        sess->vm = std::make_shared<Vm>(*sess->classes, *sess->host);
    } catch (const std::exception& ex) {
        AppendLog(L"[Load] class load failed: " + to_platform(ex.what()));
        return;
    }

    sess->last_tick = std::chrono::steady_clock::now();
    render_timer_->Start();

    std::string internal_cls = class_to_internal(main_class);
    AppendLog(L"[Launch] starting " + to_platform(internal_cls) + L" (" + frame_width_.ToString() + L"x" + frame_height_.ToString() + L")");

    Platform::WeakReference weak_this(this);
    concurrency::create_task([sess, internal_cls, weak_this]() {
        try {
            auto midlet = sess->vm->new_instance(internal_cls, "()V", {});
            if (!sess->stop_requested.load()) {
                sess->vm->invoke_virtual_internal(0xB6 /* invokevirtual */,
                                                  microemu::interp::Value(midlet),
                                                  internal_cls, "startApp", "()V", {});
            }
        } catch (const microemu::interp::VmStoppedException&) {
            // Normal shutdown when returning to start page.
        } catch (const std::exception& ex) {
            auto self = weak_this.Resolve<MainPage>();
            if (self != nullptr) {
                self->AppendLog(L"[VM] " + to_platform(ex.what()));
            }
        }
    });
}

void MainPage::PresentFramebuffer() {
    if (frame_bitmap_ == nullptr) return;
    const auto& frame = Javax::display().frame();
    const std::size_t expected = static_cast<std::size_t>(frame_width_) * static_cast<std::size_t>(frame_height_);
    if (frame.size() < expected) return;

    IBuffer^ buf = frame_bitmap_->PixelBuffer;
    Microsoft::WRL::ComPtr<IInspectable> inspectable(reinterpret_cast<IInspectable*>(buf));
    Microsoft::WRL::ComPtr<IBufferByteAccess> byte_access;
    if (SUCCEEDED(inspectable.As(&byte_access))) {
        byte* dst = nullptr;
        if (SUCCEEDED(byte_access->Buffer(&dst)) && dst != nullptr) {
            std::memcpy(dst, frame.data(), expected * sizeof(std::uint32_t));
            frame_bitmap_->Invalidate();
        }
    }
}

void MainPage::OnRenderTick(Object^ sender, Object^ e) {
    auto sess = get_session(session_holder_);
    if (!sess || sess->stop_requested.load()) return;

    auto now = std::chrono::steady_clock::now();
    long long dt_ms = std::chrono::duration_cast<std::chrono::milliseconds>(now - sess->last_tick).count();
    sess->last_tick = now;
    if (dt_ms < 0) dt_ms = 0;
    if (dt_ms > 200) dt_ms = 200;

    auto& display = Javax::display();
    try {
        display.tick(dt_ms);
        display.render();
        PresentFramebuffer();
    } catch (const std::exception& ex) {
        AppendLog(L"[Render] " + to_platform(ex.what()));
    }
}

bool MainPage::MapPointerToScreen(PointerRoutedEventArgs^ e, int* out_x, int* out_y) {
    if (e == nullptr || ScreenImage == nullptr) return false;
    double aw = ScreenImage->ActualWidth;
    double ah = ScreenImage->ActualHeight;
    if (aw <= 0.0 || ah <= 0.0) return false;
    auto pt = e->GetCurrentPoint(ScreenImage)->Position;
    int x = static_cast<int>(pt.X * frame_width_ / aw);
    int y = static_cast<int>(pt.Y * frame_height_ / ah);
    *out_x = std::clamp(x, 0, frame_width_ - 1);
    *out_y = std::clamp(y, 0, frame_height_ - 1);
    return true;
}

// --- Start page and emulator panel ---

void MainPage::BtnOpenJar_Click(Object^ sender, RoutedEventArgs^ e) {
    auto picker = ref new FileOpenPicker();
    picker->ViewMode = PickerViewMode::List;
    picker->SuggestedStartLocation = PickerLocationId::Downloads;
    picker->FileTypeFilter->Append(L".jar");

    Platform::WeakReference weak_this(this);
    concurrency::create_task(picker->PickSingleFileAsync()).then([weak_this](StorageFile^ file) {
        auto self = weak_this.Resolve<MainPage>();
        if (self != nullptr && file != nullptr) {
            self->OpenJarFile(file);
        }
    }, concurrency::task_continuation_context::use_current());
}

void MainPage::BtnViewLog_Click(Object^ sender, RoutedEventArgs^ e) {
    TxtFullLog->Text = log_text_;
    ShowOverlay(LogOverlay, true);
}

void MainPage::BtnEmulatorSettings_Click(Object^ sender, RoutedEventArgs^ e) {
    ShowOverlay(EmulatorSettingsOverlay, true);
}

void MainPage::BtnBackToStart_Click(Object^ sender, RoutedEventArgs^ e) {
    StopEmulator();
    ShowStartPage();
}

void MainPage::BtnSwitchCamera_Click(Object^ sender, RoutedEventArgs^ e) {
    NotPortedYet(L"switch camera");
}

void MainPage::ScreenImage_PointerPressed(Object^ sender, PointerRoutedEventArgs^ e) {
    int x = 0, y = 0;
    if (!MapPointerToScreen(e, &x, &y)) return;
    pointer_down_ = true;
    active_pointer_id_ = e->Pointer->PointerId;
    ScreenImage->CapturePointer(e->Pointer);
    Javax::display().pointer_pressed(x, y);
}

void MainPage::ScreenImage_PointerMoved(Object^ sender, PointerRoutedEventArgs^ e) {
    if (!pointer_down_ || e->Pointer->PointerId != active_pointer_id_) return;
    int x = 0, y = 0;
    if (!MapPointerToScreen(e, &x, &y)) return;
    Javax::display().pointer_dragged(x, y);
}

void MainPage::ScreenImage_PointerReleased(Object^ sender, PointerRoutedEventArgs^ e) {
    if (!pointer_down_ || e->Pointer->PointerId != active_pointer_id_) return;
    int x = 0, y = 0;
    if (MapPointerToScreen(e, &x, &y)) {
        Javax::display().pointer_released(x, y);
    }
    pointer_down_ = false;
    ScreenImage->ReleasePointerCapture(e->Pointer);
}

void MainPage::ScreenImage_PointerCanceled(Object^ sender, PointerRoutedEventArgs^ e) {
    pointer_down_ = false;
}

void MainPage::ScreenImage_PointerCaptureLost(Object^ sender, PointerRoutedEventArgs^ e) {
    pointer_down_ = false;
}

// --- Full log overlay ---

void MainPage::BtnCopyLog_Click(Object^ sender, RoutedEventArgs^ e) {
    auto package = ref new DataPackage();
    package->SetText(log_text_);
    Clipboard::SetContent(package);
    Clipboard::Flush();
}

void MainPage::BtnClearLog_Click(Object^ sender, RoutedEventArgs^ e) {
    log_text_ = ref new String(L"");
    TxtFullLog->Text = log_text_;
}

void MainPage::BtnCloseLog_Click(Object^ sender, RoutedEventArgs^ e) {
    ShowOverlay(LogOverlay, false);
}

// --- Emulator settings overlay ---

void MainPage::BtnCloseEmulatorSettings_Click(Object^ sender, RoutedEventArgs^ e) {
    ShowOverlay(EmulatorSettingsOverlay, false);
}

void MainPage::TglJitOverlay_Toggled(Object^ sender, RoutedEventArgs^ e) {
    ShowOverlay(JitStatusOverlay, TglJitOverlay->IsOn);
}

void MainPage::BtnSetRootE_Click(Object^ sender, RoutedEventArgs^ e) {
    NotPortedYet(L"Set E: folder");
}

void MainPage::BtnSetRootF_Click(Object^ sender, RoutedEventArgs^ e) {
    NotPortedYet(L"Set F: folder");
}

// --- JAR settings overlay ---

void MainPage::BtnCloseSettings_Click(Object^ sender, RoutedEventArgs^ e) {
    ShowOverlay(JarSettingsOverlay, false);
}

void MainPage::CmbSettingsResolution_SelectionChanged(Object^ sender, SelectionChangedEventArgs^ e) {
    auto item = dynamic_cast<ComboBoxItem^>(CmbSettingsResolution->SelectedItem);
    bool custom = false;
    if (item != nullptr) {
        auto tag = dynamic_cast<String^>(item->Tag);
        custom = tag != nullptr && std::wstring(tag->Data()) == L"custom";
    }
    CustomResolutionPanel->Visibility = custom ? Windows::UI::Xaml::Visibility::Visible
                                               : Windows::UI::Xaml::Visibility::Collapsed;
}

void MainPage::BtnSettingsClearRms_Click(Object^ sender, RoutedEventArgs^ e) {
    auto sess = get_session(session_holder_);
    if (!sess) return;
    clear_rms_scope(sess->file_name);
    TxtSettingsStatus->Text = L"Saved data (RMS) cleared.";
    AppendLog(L"[RMS] cleared for " + to_platform(sess->file_name));
}

void MainPage::BtnSettingsSave_Click(Object^ sender, RoutedEventArgs^ e) {
    int w = 240, h = 320;
    ReadSelectedResolution(&w, &h);
    TxtSettingsStatus->Text = L"Settings applied (" + w.ToString() + L"x" + h.ToString() + L").";
}

void MainPage::BtnSettingsSaveLaunch_Click(Object^ sender, RoutedEventArgs^ e) {
    LaunchCurrentJar();
}
