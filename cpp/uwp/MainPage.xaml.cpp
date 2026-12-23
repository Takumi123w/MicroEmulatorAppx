// C++/CX start page and emulator shell. Port of uwp-template/MainPage.xaml.cs.
#include "pch.h"
#include "MainPage.xaml.h"

#include <robuffer.h>
#include <wrl/client.h>

#include <algorithm>
#include <atomic>
#include <chrono>
#include <condition_variable>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <deque>
#include <fstream>
#include <functional>
#include <memory>
#include <mutex>
#include <sstream>
#include <string>
#include <thread>
#include <vector>

#include "interp/class_table.hpp"
#include "interp/host_bridge.hpp"
#include "interp/java_format.hpp"
#include "interp/javax.hpp"
#include "interp/rms.hpp"
#include "interp/vm.hpp"
#include "jar/jar_reader.hpp"
#include "lcdui/command.hpp"
#include "lcdui/display.hpp"
#include "lcdui/displayable.hpp"
#include "shell/jar_settings.hpp"
#ifdef VK_ESCAPE
#pragma push_macro("VK_ESCAPE")
#pragma push_macro("VK_RETURN")
#pragma push_macro("VK_LEFT")
#pragma push_macro("VK_UP")
#pragma push_macro("VK_RIGHT")
#pragma push_macro("VK_DOWN")
#pragma push_macro("VK_NUMPAD0")
#pragma push_macro("VK_NUMPAD9")
#pragma push_macro("VK_MULTIPLY")
#pragma push_macro("VK_F1")
#pragma push_macro("VK_F2")
#undef VK_ESCAPE
#undef VK_RETURN
#undef VK_LEFT
#undef VK_UP
#undef VK_RIGHT
#undef VK_DOWN
#undef VK_NUMPAD0
#undef VK_NUMPAD9
#undef VK_MULTIPLY
#undef VK_F1
#undef VK_F2
#include "shell/key_map.hpp"
#pragma pop_macro("VK_F2")
#pragma pop_macro("VK_F1")
#pragma pop_macro("VK_MULTIPLY")
#pragma pop_macro("VK_NUMPAD9")
#pragma pop_macro("VK_NUMPAD0")
#pragma pop_macro("VK_DOWN")
#pragma pop_macro("VK_RIGHT")
#pragma pop_macro("VK_UP")
#pragma pop_macro("VK_LEFT")
#pragma pop_macro("VK_RETURN")
#pragma pop_macro("VK_ESCAPE")
#else
#include "shell/key_map.hpp"
#endif
#include "shell/keypad_model.hpp"
#include "shell/recent_jars.hpp"

using namespace LumiaApp;
using namespace Platform;
using namespace Windows::ApplicationModel;
using namespace Windows::ApplicationModel::DataTransfer;
using namespace Windows::Foundation;
using namespace Windows::Storage;
using namespace Windows::Storage::Pickers;
using namespace Windows::Storage::Streams;
using namespace Windows::UI;
using namespace Windows::UI::Core;
using namespace Windows::UI::Xaml;
using namespace Windows::UI::Xaml::Controls;
using namespace Windows::UI::Xaml::Input;
using namespace Windows::UI::Xaml::Media;
using namespace Windows::UI::Xaml::Media::Imaging;

using microemu::interp::ClassTable;
using microemu::interp::JarClassLoader;
using microemu::interp::Javax;
using microemu::interp::LibraryHost;
using microemu::interp::RecordBytes;
using microemu::interp::RecordStores;
using microemu::interp::Vm;
using microemu::jar::JarInfo;
using microemu::lcdui::Command;
using microemu::lcdui::Displayable;
using microemu::shell::JarLaunchSettings;
using microemu::shell::KeyMap;
using microemu::shell::KeyRole;
using microemu::shell::KeySpec;
using microemu::shell::KeyTile;
using microemu::shell::RecentJarEntry;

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

String^ to_platform(const std::u16string& s) {
    return ref new String(reinterpret_cast<const wchar_t*>(s.c_str()), static_cast<unsigned int>(s.size()));
}

std::u16string to_u16(const std::string& s) {
    return microemu::interp::java_format::from_utf8(s);
}

std::string from_u16(const std::u16string& s) {
    return microemu::interp::java_format::to_utf8(s);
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

std::wstring local_root() {
    return std::wstring(ApplicationData::Current->LocalFolder->Path->Data());
}

std::wstring format_platform_ex(Platform::Exception^ ex) {
    wchar_t hr_buf[32]{};
    swprintf_s(hr_buf, L"0x%08X", static_cast<unsigned int>(ex != nullptr ? ex->HResult : 0));
    std::wstring out = L"(" + std::wstring(hr_buf) + L") ";
    if (ex != nullptr && ex->Message != nullptr && !ex->Message->IsEmpty()) {
        out += ex->Message->Data();
    } else {
        out += L"(no message)";
    }
    return out;
}

std::mutex& log_file_mutex() {
    static std::mutex mu;
    return mu;
}

void persist_log_line(const std::wstring& line, bool is_crash) {
    try {
        OutputDebugStringW((line + L"\n").c_str());
        std::lock_guard<std::mutex> lock(log_file_mutex());
        std::wstring base = local_root();
        std::wofstream ofs(base + L"\\microemu.log", std::ios::app | std::ios::binary);
        if (ofs.is_open()) {
            ofs << line << L"\r\n";
            ofs.flush();
        }
        if (is_crash) {
            std::wofstream crash_ofs(base + L"\\last_crash.log", std::ios::app | std::ios::binary);
            if (crash_ofs.is_open()) {
                crash_ofs << line << L"\r\n";
                crash_ofs.flush();
            }
        }
    } catch (...) {}
}

void clear_persisted_logs() {
    try {
        std::lock_guard<std::mutex> lock(log_file_mutex());
        std::wstring base = local_root();
        DeleteFileW((base + L"\\microemu.log").c_str());
        DeleteFileW((base + L"\\last_crash.log").c_str());
    } catch (...) {}
}

bool file_exists(const std::wstring& path) {
    DWORD attrs = GetFileAttributesW(path.c_str());
    return attrs != INVALID_FILE_ATTRIBUTES && !(attrs & FILE_ATTRIBUTE_DIRECTORY);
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

std::vector<std::string> read_local_lines(const std::wstring& path) {
    std::vector<std::string> lines;
    std::ifstream f(path);
    if (!f) return lines;
    std::string line;
    while (std::getline(f, line)) {
        if (!line.empty() && line.back() == '\r') line.pop_back();
        lines.push_back(std::move(line));
    }
    return lines;
}

bool write_local_lines(const std::wstring& path, const std::vector<std::string>& lines) {
    std::ofstream f(path, std::ios::trunc);
    if (!f) return false;
    for (const auto& l : lines) {
        f << l << "\n";
    }
    return f.good();
}

std::string compute_jar_scope(const JarInfo& info, const std::string& file_name) {
    std::u16string name = info.name.has_value() ? to_u16(*info.name) : std::u16string{};
    std::u16string vendor = info.vendor.has_value() ? to_u16(*info.vendor) : std::u16string{};
    std::u16string midlet_cls = info.midlet_main_class.has_value() ? to_u16(*info.midlet_main_class) : std::u16string{};
    std::u16string fallback = to_u16(file_name);
    return from_u16(microemu::shell::rms_scope(name, vendor, midlet_cls, fallback));
}

void install_rms_persistence(const std::string& jar_scope) {
    std::wstring rms_dir = local_root() + L"\\rms";
    std::wstring base = rms_dir + L"\\" + from_utf8(sanitize_key(jar_scope));
    CreateDirectoryW(rms_dir.c_str(), nullptr);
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
    std::wstring base = local_root() + L"\\rms\\" + from_utf8(sanitize_key(jar_scope));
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

Color role_color(KeyRole role) {
    switch (role) {
        case KeyRole::Soft1:
        case KeyRole::Soft2:
            return ColorHelper::FromArgb(255, 58, 58, 62);
        case KeyRole::Ok:
            return ColorHelper::FromArgb(255, 0, 120, 212);
        case KeyRole::Pad:
        default:
            return ColorHelper::FromArgb(255, 38, 38, 42);
    }
}

class InputQueue {
public:
    InputQueue() = default;
    ~InputQueue() { stop(); }

    void start() {
        stop();
        {
            std::lock_guard<std::mutex> lk(mu_);
            stopping_ = false;
        }
        worker_ = std::thread([this]() { run(); });
    }

    void stop() {
        {
            std::lock_guard<std::mutex> lk(mu_);
            stopping_ = true;
            queue_.clear();
        }
        cv_.notify_all();
        if (worker_.joinable()) {
            worker_.join();
        }
    }

    void enqueue(std::function<void()> fn) {
        {
            std::lock_guard<std::mutex> lk(mu_);
            if (stopping_) return;
            queue_.push_back(std::move(fn));
        }
        cv_.notify_one();
    }

    void set_error_handler(std::function<void(const std::wstring&)> handler) {
        std::lock_guard<std::mutex> lk(mu_);
        on_error_ = std::move(handler);
    }

private:
    void run() {
        for (;;) {
            std::function<void()> fn;
            std::function<void(const std::wstring&)> err;
            {
                std::unique_lock<std::mutex> lk(mu_);
                cv_.wait(lk, [this]() { return stopping_ || !queue_.empty(); });
                if (stopping_ && queue_.empty()) return;
                fn = std::move(queue_.front());
                queue_.pop_front();
                err = on_error_;
            }
            try {
                fn();
            } catch (Platform::Exception^ ex) {
                if (err) err(L"[Input] " + format_platform_ex(ex));
            } catch (const std::exception& ex) {
                if (err) err(L"[Input] " + from_utf8(ex.what()));
            } catch (...) {
                if (err) err(L"[Input] unknown exception");
            }
        }
    }

    std::mutex mu_;
    std::condition_variable cv_;
    std::deque<std::function<void()>> queue_;
    std::function<void(const std::wstring&)> on_error_;
    bool stopping_ = true;
    std::thread worker_;
};

}  // namespace

namespace LumiaApp {

struct EmulatorSession {
    std::string file_name;
    std::string scope;
    std::vector<std::uint8_t> jar_bytes;
    JarInfo info;
    std::shared_ptr<ClassTable> classes;
    std::shared_ptr<LibraryHost> host;
    std::shared_ptr<Vm> vm;
    InputQueue input;
    std::atomic<bool> stop_requested{false};
    std::atomic<bool> startup_done{false};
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
      launch_generation_(0),
      pointer_down_(false),
      active_pointer_id_(0),
      fps_frames_(0),
      fps_elapsed_ms_(0),
      last_cmd_displayable_(nullptr),
      session_holder_(ref new SessionHolder()) {
    InitializeComponent();

    // Wire virtual keypad toggle & build on-screen keypad buttons from shell models.
    ChkKeypad->Checked += ref new RoutedEventHandler(this, &MainPage::ChkKeypad_Changed);
    ChkKeypad->Unchecked += ref new RoutedEventHandler(this, &MainPage::ChkKeypad_Changed);
    BuildKeypad();
    UpdateKeypadVisibility();

    // Wire hardware keyboard events on CoreWindow.
    auto cw = CoreWindow::GetForCurrentThread();
    if (cw != nullptr) {
        cw->KeyDown += ref new TypedEventHandler<CoreWindow^, KeyEventArgs^>(this, &MainPage::CoreWindow_KeyDown);
        cw->KeyUp += ref new TypedEventHandler<CoreWindow^, KeyEventArgs^>(this, &MainPage::CoreWindow_KeyUp);
    }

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

    RefreshRecentJars();
    ShowStartPage();

    // If the previous session terminated with a crash log, surface it immediately on launch.
    try {
        std::wstring crash_path = local_root() + L"\\last_crash.log";
        if (file_exists(crash_path)) {
            auto lines = read_local_lines(crash_path);
            DeleteFileW(crash_path.c_str());
            if (!lines.empty()) {
                std::wstring joined = L"[Previous crash detected]";
                for (const auto& l : lines) {
                    joined += L"\n" + from_utf8(l);
                }
                AppendLogInternal(ref new String(joined.c_str()), false, true, false);
            }
        }
    } catch (...) {}
}

void MainPage::AppendLog(String^ line) {
    AppendLogInternal(line, true, false, false);
}

void MainPage::ShowCrashLog(String^ line) {
    AppendLogInternal(line, true, true, true);
}

void MainPage::AppendLogInternal(String^ line, bool persist, bool show_overlay, bool is_crash) {
    if (line == nullptr) return;
    if (persist) {
        persist_log_line(line->Data(), is_crash);
    }
    if (Dispatcher != nullptr && !Dispatcher->HasThreadAccess) {
        Platform::WeakReference weak_this(this);
        Dispatcher->RunAsync(
            CoreDispatcherPriority::Normal,
            ref new DispatchedHandler([weak_this, line, show_overlay]() {
                auto self = weak_this.Resolve<MainPage>();
                if (self != nullptr) {
                    self->AppendLogInternal(line, false, show_overlay, false);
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
    if (show_overlay) {
        TxtFullLog->Text = log_text_;
        ShowOverlay(LogOverlay, true);
    } else if (LogOverlay->Visibility == Windows::UI::Xaml::Visibility::Visible) {
        TxtFullLog->Text = log_text_;
    }
}

void MainPage::ShowOverlay(UIElement^ overlay, bool visible) {
    overlay->Visibility = visible ? Windows::UI::Xaml::Visibility::Visible
                                  : Windows::UI::Xaml::Visibility::Collapsed;
}

bool MainPage::IsAnyOverlayOpen() {
    return LogOverlay->Visibility == Windows::UI::Xaml::Visibility::Visible ||
           JarSettingsOverlay->Visibility == Windows::UI::Xaml::Visibility::Visible ||
           EmulatorSettingsOverlay->Visibility == Windows::UI::Xaml::Visibility::Visible;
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

void MainPage::EnqueueInput(std::function<void()> action) {
    auto sess = get_session(session_holder_);
    if (!sess || sess->stop_requested.load()) return;
    sess->input.enqueue(std::move(action));
}

// --- Recent JARs & per-JAR settings persistence ---

void MainPage::RefreshRecentJars() {
    RecentJarsPanel->Children->Clear();
    std::wstring recent_dir = local_root() + L"\\recent";
    std::wstring index_path = recent_dir + L"\\index.txt";
    auto raw_lines = read_local_lines(index_path);
    std::vector<std::u16string> u16_lines;
    u16_lines.reserve(raw_lines.size());
    for (const auto& l : raw_lines) u16_lines.push_back(to_u16(l));

    auto entries = microemu::shell::load_recent_entries(
        u16_lines,
        [recent_dir](const std::u16string& stored) {
            return file_exists(recent_dir + L"\\" + from_utf8(from_u16(stored)));
        });

    if (entries.empty()) {
        TxtNoRecent->Visibility = Windows::UI::Xaml::Visibility::Visible;
        return;
    }
    TxtNoRecent->Visibility = Windows::UI::Xaml::Visibility::Collapsed;

    Platform::WeakReference weak_this(this);
    for (const auto& entry : entries) {
        auto btn = ref new Button();
        btn->HorizontalAlignment = Windows::UI::Xaml::HorizontalAlignment::Stretch;
        btn->HorizontalContentAlignment = Windows::UI::Xaml::HorizontalAlignment::Left;
        btn->Margin = Thickness(0, 0, 0, 6);
        btn->Padding = Thickness(10, 8, 10, 8);

        auto panel = ref new StackPanel();
        auto title = ref new TextBlock();
        title->Text = to_platform(entry.display_name);
        title->FontWeight = Windows::UI::Text::FontWeights::SemiBold;
        title->Foreground = ref new SolidColorBrush(Colors::White);
        title->TextTrimming = TextTrimming::CharacterEllipsis;
        panel->Children->Append(title);

        auto sub = ref new TextBlock();
        std::wstring sub_text = from_utf8(from_u16(entry.file_name));
        if (!entry.version.empty()) {
            sub_text += L"  v" + from_utf8(from_u16(entry.version));
        }
        sub->Text = ref new String(sub_text.c_str());
        sub->FontSize = 11;
        sub->Foreground = ref new SolidColorBrush(ColorHelper::FromArgb(255, 170, 170, 170));
        sub->TextTrimming = TextTrimming::CharacterEllipsis;
        panel->Children->Append(sub);

        btn->Content = panel;
        String^ stored_name = to_platform(entry.stored_file);
        String^ orig_name = to_platform(entry.file_name);
        btn->Click += ref new RoutedEventHandler([weak_this, stored_name, orig_name](Object^, RoutedEventArgs^) {
            auto self = weak_this.Resolve<MainPage>();
            if (self != nullptr) {
                self->OpenRecentJar(stored_name, orig_name);
            }
        });
        RecentJarsPanel->Children->Append(btn);
    }
}

void MainPage::AddToRecentJars(const std::string& file_name, const std::string& display_name,
                               const std::string& version, const std::vector<std::uint8_t>& bytes) {
    std::wstring recent_dir = local_root() + L"\\recent";
    CreateDirectoryW(recent_dir.c_str(), nullptr);

    std::u16string safe_name = microemu::shell::safe_recent_file_name(to_u16(file_name));
    std::wstring jar_path = recent_dir + L"\\" + from_utf8(from_u16(safe_name));
    if (!write_local_file_bytes(jar_path, bytes)) return;

    std::wstring index_path = recent_dir + L"\\index.txt";
    auto raw_lines = read_local_lines(index_path);
    std::vector<RecentJarEntry> kept;

    RecentJarEntry newest;
    newest.file_name = to_u16(file_name);
    newest.display_name = to_u16(display_name.empty() ? file_name : display_name);
    newest.stored_file = safe_name;
    newest.version = to_u16(version);
    kept.push_back(newest);

    std::string target_lower = file_name;
    std::transform(target_lower.begin(), target_lower.end(), target_lower.begin(), ::tolower);

    for (const auto& l : raw_lines) {
        auto parsed = microemu::shell::parse_recent_line(to_u16(l));
        if (!parsed.has_value()) continue;
        std::string existing = from_u16(parsed->file_name);
        std::transform(existing.begin(), existing.end(), existing.begin(), ::tolower);
        if (existing == target_lower) continue;
        kept.push_back(*parsed);
        if (kept.size() >= 20) break;
    }

    std::vector<std::string> out_lines;
    out_lines.reserve(kept.size());
    for (const auto& e : kept) {
        out_lines.push_back(from_u16(microemu::shell::format_recent_line(e)));
    }
    write_local_lines(index_path, out_lines);
    RefreshRecentJars();
}

void MainPage::OpenRecentJar(String^ stored_file, String^ display_name) {
    std::wstring path = local_root() + L"\\recent\\" + std::wstring(stored_file->Data());
    std::vector<std::uint8_t> bytes;
    if (!read_local_file_bytes(path, bytes) || bytes.empty()) {
        AppendLog(L"[Recent] could not read " + stored_file);
        RefreshRecentJars();
        return;
    }
    OpenJarBytes(to_utf8(display_name), std::move(bytes));
}

void MainPage::LoadJarSettingsIntoUi(const std::string& scope) {
    std::wstring settings_path = local_root() + L"\\settings\\" + from_utf8(sanitize_key(scope)) + L".cfg";
    auto s = microemu::shell::parse_jar_settings(read_local_lines(settings_path));

    if (s.midlet_index >= 0 && static_cast<unsigned int>(s.midlet_index) < CmbSettingsMidlet->Items->Size) {
        CmbSettingsMidlet->SelectedIndex = s.midlet_index;
    }

    // Match resolution preset or custom.
    std::string res_tag = std::to_string(s.width) + "x" + std::to_string(s.height);
    bool matched = false;
    for (unsigned int i = 0; i < CmbSettingsResolution->Items->Size; ++i) {
        auto item = dynamic_cast<ComboBoxItem^>(CmbSettingsResolution->Items->GetAt(i));
        if (item != nullptr && item->Tag != nullptr && to_utf8(safe_cast<String^>(item->Tag)) == res_tag) {
            CmbSettingsResolution->SelectedIndex = static_cast<int>(i);
            matched = true;
            break;
        }
    }
    if (!matched) {
        CmbSettingsResolution->SelectedIndex = static_cast<int>(CmbSettingsResolution->Items->Size) - 1;
        TxtCustomWidth->Text = s.width.ToString();
        TxtCustomHeight->Text = s.height.ToString();
    }

    // Match scale.
    int scale_idx = 0;
    if (s.scale >= 1.9) scale_idx = 2;
    else if (s.scale >= 1.4) scale_idx = 1;
    if (static_cast<unsigned int>(scale_idx) < CmbSettingsScale->Items->Size) {
        CmbSettingsScale->SelectedIndex = scale_idx;
    }

    // Match keypad preference.
    int kp_idx = 0;
    if (s.keypad == "show") kp_idx = 1;
    else if (s.keypad == "hide") kp_idx = 2;
    if (static_cast<unsigned int>(kp_idx) < CmbSettingsKeypad->Items->Size) {
        CmbSettingsKeypad->SelectedIndex = kp_idx;
    }

    ChkSettingsDualCore->IsChecked = s.dual_core;
}

void MainPage::SaveJarSettingsFromUi(const std::string& scope) {
    JarLaunchSettings s;
    s.midlet_index = (std::max)(0, CmbSettingsMidlet->SelectedIndex);
    ReadSelectedResolution(&s.width, &s.height);
    s.scale = ReadSelectedScale();
    s.keypad = ReadSelectedKeypad();
    s.dual_core = ChkSettingsDualCore->IsChecked != nullptr && ChkSettingsDualCore->IsChecked->Value;

    std::wstring settings_dir = local_root() + L"\\settings";
    CreateDirectoryW(settings_dir.c_str(), nullptr);
    std::wstring settings_path = settings_dir + L"\\" + from_utf8(sanitize_key(scope)) + L".cfg";
    write_local_lines(settings_path, microemu::shell::format_jar_settings(s));
}

// --- Virtual keypad & hardware keyboard ---

void MainPage::BuildKeypad() {
    KeypadPanel->Children->Clear();
    KeypadPanel->RowDefinitions->Clear();
    KeypadPanel->ColumnDefinitions->Clear();

    auto make_tile_button = [this](const KeySpec& spec) -> Button^ {
        auto btn = ref new Button();
        btn->Content = to_platform(spec.label);
        btn->HorizontalAlignment = Windows::UI::Xaml::HorizontalAlignment::Stretch;
        btn->VerticalAlignment = Windows::UI::Xaml::VerticalAlignment::Stretch;
        btn->MinWidth = 0;
        btn->MinHeight = spec.height;
        btn->Margin = Thickness(2);
        btn->Padding = Thickness(0);
        btn->FontSize = 13;
        btn->Foreground = ref new SolidColorBrush(Colors::White);
        btn->Background = ref new SolidColorBrush(role_color(spec.role));

        Platform::WeakReference weak_this(this);
        auto tile = std::make_shared<KeyTile>(spec.codes, [weak_this](int code, bool down) {
            auto self = weak_this.Resolve<MainPage>();
            if (self == nullptr) return;
            self->EnqueueInput([code, down]() {
                if (down) Javax::display().key_pressed(code);
                else Javax::display().key_released(code);
            });
        });

        btn->AddHandler(UIElement::PointerPressedEvent,
                        ref new PointerEventHandler([tile](Object^, PointerRoutedEventArgs^ e) {
                            tile->press();
                            e->Handled = true;
                        }),
                        true);
        btn->AddHandler(UIElement::PointerReleasedEvent,
                        ref new PointerEventHandler([tile](Object^, PointerRoutedEventArgs^ e) {
                            tile->release();
                            e->Handled = true;
                        }),
                        true);
        btn->AddHandler(UIElement::PointerCanceledEvent,
                        ref new PointerEventHandler([tile](Object^, PointerRoutedEventArgs^) {
                            tile->release();
                        }),
                        true);
        btn->AddHandler(UIElement::PointerCaptureLostEvent,
                        ref new PointerEventHandler([tile](Object^, PointerRoutedEventArgs^) {
                            tile->release();
                        }),
                        true);
        return btn;
    };

    auto stack = ref new StackPanel();
    stack->Margin = Thickness(0, 4, 0, 0);

    // Soft keys row.
    auto soft_grid = ref new Grid();
    auto soft_list = microemu::shell::soft_keys();
    for (std::size_t i = 0; i < soft_list.size(); ++i) {
        auto col = ref new ColumnDefinition();
        col->Width = GridLength(1, GridUnitType::Star);
        soft_grid->ColumnDefinitions->Append(col);
        auto btn = make_tile_button(soft_list[i]);
        Grid::SetColumn(btn, static_cast<int>(i));
        soft_grid->Children->Append(btn);
    }
    stack->Children->Append(soft_grid);

    // D-pad + Phone pad side-by-side.
    auto lower = ref new Grid();
    auto c0 = ref new ColumnDefinition();
    c0->Width = GridLength(1, GridUnitType::Star);
    auto c1 = ref new ColumnDefinition();
    c1->Width = GridLength(1, GridUnitType::Star);
    lower->ColumnDefinitions->Append(c0);
    lower->ColumnDefinitions->Append(c1);

    auto dpad_grid = ref new Grid();
    for (int i = 0; i < 3; ++i) {
        auto c = ref new ColumnDefinition();
        c->Width = GridLength(1, GridUnitType::Star);
        dpad_grid->ColumnDefinitions->Append(c);
        auto r = ref new RowDefinition();
        r->Height = GridLength(1, GridUnitType::Star);
        dpad_grid->RowDefinitions->Append(r);
    }
    auto dpad_list = microemu::shell::dpad_keys();
    for (std::size_t i = 0; i < dpad_list.size(); ++i) {
        auto btn = make_tile_button(dpad_list[i]);
        Grid::SetRow(btn, static_cast<int>(i / 3));
        Grid::SetColumn(btn, static_cast<int>(i % 3));
        dpad_grid->Children->Append(btn);
    }
    Grid::SetColumn(dpad_grid, 0);
    lower->Children->Append(dpad_grid);

    auto phone_grid = ref new Grid();
    for (int i = 0; i < 3; ++i) {
        auto c = ref new ColumnDefinition();
        c->Width = GridLength(1, GridUnitType::Star);
        phone_grid->ColumnDefinitions->Append(c);
    }
    for (int r_idx = 0; r_idx < 4; ++r_idx) {
        auto r = ref new RowDefinition();
        r->Height = GridLength(1, GridUnitType::Star);
        phone_grid->RowDefinitions->Append(r);
    }
    auto phone_list = microemu::shell::phone_keys();
    for (std::size_t i = 0; i < phone_list.size(); ++i) {
        auto btn = make_tile_button(phone_list[i]);
        Grid::SetRow(btn, static_cast<int>(i / 3));
        Grid::SetColumn(btn, static_cast<int>(i % 3));
        phone_grid->Children->Append(btn);
    }
    Grid::SetColumn(phone_grid, 1);
    lower->Children->Append(phone_grid);

    stack->Children->Append(lower);
    KeypadPanel->Children->Append(stack);
}

void MainPage::UpdateKeypadVisibility() {
    bool show = ChkKeypad->IsChecked != nullptr && ChkKeypad->IsChecked->Value;
    KeypadPanel->Visibility = show ? Windows::UI::Xaml::Visibility::Visible
                                   : Windows::UI::Xaml::Visibility::Collapsed;
}

void MainPage::ChkKeypad_Changed(Object^ sender, RoutedEventArgs^ e) {
    UpdateKeypadVisibility();
}

void MainPage::CoreWindow_KeyDown(CoreWindow^ sender, KeyEventArgs^ e) {
    if (EmulatorPanel->Visibility != Windows::UI::Xaml::Visibility::Visible || IsAnyOverlayOpen()) return;
    int code = KeyMap::lookup(static_cast<int>(e->VirtualKey));
    if (code == 0) return;
    e->Handled = true;
    EnqueueInput([code]() { Javax::display().key_pressed(code); });
}

void MainPage::CoreWindow_KeyUp(CoreWindow^ sender, KeyEventArgs^ e) {
    if (EmulatorPanel->Visibility != Windows::UI::Xaml::Visibility::Visible || IsAnyOverlayOpen()) return;
    int code = KeyMap::lookup(static_cast<int>(e->VirtualKey));
    if (code == 0) return;
    e->Handled = true;
    EnqueueInput([code]() { Javax::display().key_released(code); });
}

// --- JAR loading and launch ---

void MainPage::OpenJarFile(StorageFile^ file) {
    if (file == nullptr) return;
    String^ file_name = file->Name;
    AppendLog(L"[Open] reading " + file_name + L"...");

    Platform::WeakReference weak_this(this);
    concurrency::create_task(FileIO::ReadBufferAsync(file)).then([weak_this, file_name](concurrency::task<IBuffer^> t) {
        auto self = weak_this.Resolve<MainPage>();
        if (self == nullptr) return;
        try {
            IBuffer^ buf = t.get();
            auto bytes = buffer_to_bytes(buf);
            if (bytes.empty()) {
                self->ShowCrashLog(L"[Open] error: file is empty");
                return;
            }
            self->OpenJarBytes(to_utf8(file_name), std::move(bytes));
        } catch (Platform::Exception^ ex) {
            self->ShowCrashLog(L"[Open] read error: " + ref new String(format_platform_ex(ex).c_str()));
        } catch (const std::exception& ex) {
            self->ShowCrashLog(L"[Open] read error: " + to_platform(ex.what()));
        } catch (...) {
            self->ShowCrashLog(L"[Open] read error: unknown exception");
        }
    }, concurrency::task_continuation_context::use_current());
}

void MainPage::OpenJarBytes(const std::string& file_name, std::vector<std::uint8_t> bytes) {
    AppendLog(L"[Open] step 1: read_jar name=" + to_platform(file_name) + L" bytes=" + ref new String(std::to_wstring(bytes.size()).c_str()));
    try {
        auto info = microemu::jar::read_jar(bytes);
        AppendLog(L"[Open] step 2: session init");
        auto sess = std::make_shared<EmulatorSession>();
        sess->file_name = file_name;
        sess->scope = compute_jar_scope(info, file_name);
        sess->jar_bytes = std::move(bytes);
        sess->info = std::move(info);

        auto sh = safe_cast<SessionHolder^>(session_holder_);
        sh->session = sess;

        AppendLog(L"[Open] step 3: AddToRecentJars");
        AddToRecentJars(sess->file_name,
                        sess->info.name.value_or(sess->file_name),
                        sess->info.version.value_or(""),
                        sess->jar_bytes);

        AppendLog(to_platform(sess->info.describe(sess->file_name)));
        AppendLog(L"[Open] step 4: PopulateJarSettings");
        PopulateJarSettings();
        AppendLog(L"[Open] step 5: LoadJarSettingsIntoUi");
        LoadJarSettingsIntoUi(sess->scope);
        AppendLog(L"[Open] step 6: ShowOverlay(JarSettingsOverlay)");
        ShowOverlay(JarSettingsOverlay, true);
    } catch (Platform::Exception^ ex) {
        ShowCrashLog(L"[Open] failed: " + ref new String(format_platform_ex(ex).c_str()));
    } catch (const std::exception& ex) {
        ShowCrashLog(L"[Open] failed: " + to_platform(ex.what()));
    } catch (...) {
        ShowCrashLog(L"[Open] failed: unknown exception");
    }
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
    TxtSettingsStatus->Visibility = Windows::UI::Xaml::Visibility::Visible;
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
                if (cw >= 96 && cw <= 1080) w = cw;
                if (ch >= 96 && ch <= 1920) h = ch;
            } else {
                auto x_pos = t.find('x');
                if (x_pos != std::string::npos) {
                    int tw = std::atoi(t.substr(0, x_pos).c_str());
                    int th = std::atoi(t.substr(x_pos + 1).c_str());
                    if (tw >= 96 && th >= 96) {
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

double MainPage::ReadSelectedScale() {
    auto item = dynamic_cast<ComboBoxItem^>(CmbSettingsScale->SelectedItem);
    if (item != nullptr && item->Tag != nullptr) {
        double v = std::atof(to_utf8(safe_cast<String^>(item->Tag)).c_str());
        if (v >= 0.5 && v <= 4.0) return v;
    }
    return 1.0;
}

std::string MainPage::ReadSelectedKeypad() {
    auto item = dynamic_cast<ComboBoxItem^>(CmbSettingsKeypad->SelectedItem);
    if (item != nullptr && item->Tag != nullptr) {
        std::string t = to_utf8(safe_cast<String^>(item->Tag));
        if (t == "show" || t == "hide" || t == "keep") return t;
    }
    return "keep";
}

void MainPage::StopEmulator() {
    ++launch_generation_;
    if (render_timer_ != nullptr && render_timer_->IsEnabled) {
        render_timer_->Stop();
    }
    auto sess = get_session(session_holder_);
    if (sess) {
        sess->stop_requested.store(true);
        sess->input.stop();
        if (sess->vm) {
            sess->vm->stop();
        }
    }
    pointer_down_ = false;
    last_cmd_displayable_ = nullptr;
    last_cmd_sig_.clear();
    CommandButtonsPanel->Children->Clear();
}

void MainPage::LaunchCurrentJar() {
    auto sess = get_session(session_holder_);
    if (!sess || sess->jar_bytes.empty()) {
        TxtSettingsStatus->Text = L"No JAR loaded.";
        TxtSettingsStatus->Visibility = Windows::UI::Xaml::Visibility::Visible;
        return;
    }

    SaveJarSettingsFromUi(sess->scope);
    StopEmulator();
    const int gen = launch_generation_;
    sess->stop_requested.store(false);
    sess->startup_done.store(false);

    std::string main_class;
    auto mid_item = dynamic_cast<ComboBoxItem^>(CmbSettingsMidlet->SelectedItem);
    if (mid_item != nullptr && mid_item->Tag != nullptr) {
        main_class = to_utf8(safe_cast<String^>(mid_item->Tag));
    } else if (sess->info.midlet_main_class.has_value()) {
        main_class = *sess->info.midlet_main_class;
    }
    if (main_class.empty()) {
        TxtSettingsStatus->Text = L"No MIDlet-1 main class found in manifest.";
        TxtSettingsStatus->Visibility = Windows::UI::Xaml::Visibility::Visible;
        AppendLog(L"[Launch] error: no MIDlet main class in manifest");
        return;
    }

    ReadSelectedResolution(&frame_width_, &frame_height_);
    Displayable::screen_width = frame_width_;
    Displayable::screen_height = frame_height_;

    std::string kp_pref = ReadSelectedKeypad();
    if (kp_pref == "show") ChkKeypad->IsChecked = true;
    else if (kp_pref == "hide") ChkKeypad->IsChecked = false;
    UpdateKeypadVisibility();

    frame_bitmap_ = ref new WriteableBitmap(frame_width_, frame_height_);
    ScreenImage->Source = frame_bitmap_;

    TxtEmulatorTitle->Text = to_platform(sess->info.name.value_or(sess->file_name));
    TxtJitStatus->Text = L"VM: starting...";
    ShowOverlay(JarSettingsOverlay, false);
    ShowEmulatorPanel();

    // Load MIDlet classes directly in C++ without rt.jar.
    install_rms_persistence(sess->scope);
    Javax::set_app_properties(sess->info.attributes);
    Javax::set_resource_loader(JarClassLoader::resource_loader(sess->jar_bytes));
    Javax::display().reset();

    try {
        sess->classes = JarClassLoader::load(nullptr, sess->jar_bytes.data(), sess->jar_bytes.size());
        sess->host = std::make_shared<LibraryHost>();
        sess->vm = std::make_shared<Vm>(*sess->classes, *sess->host);
    } catch (Platform::Exception^ ex) {
        ShowCrashLog(L"[Load] class load failed: " + ref new String(format_platform_ex(ex).c_str()));
        TxtJitStatus->Text = L"VM: load failed";
        return;
    } catch (const std::exception& ex) {
        ShowCrashLog(L"[Load] class load failed: " + to_platform(ex.what()));
        TxtJitStatus->Text = L"VM: load failed";
        return;
    } catch (...) {
        ShowCrashLog(L"[Load] class load failed: unknown exception");
        TxtJitStatus->Text = L"VM: load failed";
        return;
    }

    Platform::WeakReference weak_this(this);
    sess->input.set_error_handler([weak_this](const std::wstring& msg) {
        auto self = weak_this.Resolve<MainPage>();
        if (self != nullptr) {
            self->ShowCrashLog(ref new String(msg.c_str()));
        }
    });
    sess->input.start();
    sess->last_tick = std::chrono::steady_clock::now();
    fps_frames_ = 0;
    fps_elapsed_ms_ = 0;
    render_timer_->Start();

    std::string internal_cls = class_to_internal(main_class);
    AppendLog(L"[Launch] starting " + to_platform(internal_cls) + L" (" +
              frame_width_.ToString() + L"x" + frame_height_.ToString() + L", gen=" + gen.ToString() + L")");
    // 15-second hang detection watchdog (matches C# StartFirstMidlet).
    concurrency::create_task([sess, internal_cls, gen, weak_this]() {
        std::this_thread::sleep_for(std::chrono::seconds(15));
        if (!sess->stop_requested.load() && !sess->startup_done.load()) {
            auto self = weak_this.Resolve<MainPage>();
            if (self != nullptr && self->launch_generation_ == gen) {
                self->AppendLog(L"[Load] HANG >15s in " + to_platform(internal_cls) + L" (gen=" + gen.ToString() + L")");
            }
        }
    });

    concurrency::create_task([sess, internal_cls, gen, weak_this]() {
        try {
            auto midlet = sess->vm->new_instance(internal_cls, "()V", {});
            if (!sess->stop_requested.load()) {
                sess->vm->invoke_virtual_internal(0xB6 /* invokevirtual */,
                                                  microemu::interp::Value(midlet),
                                                  internal_cls, "startApp", "()V", {});
            }
            sess->startup_done.store(true);
            auto self = weak_this.Resolve<MainPage>();
            if (self != nullptr && !sess->stop_requested.load() && self->launch_generation_ == gen) {
                if (Javax::display().current() == nullptr) {
                    self->AppendLog(L"[Load] warning: MIDlet did not set a current Displayable");
                    self->Dispatcher->RunAsync(
                        CoreDispatcherPriority::Normal,
                        ref new DispatchedHandler([weak_this]() {
                            auto s = weak_this.Resolve<MainPage>();
                            if (s != nullptr) s->TxtJitStatus->Text = L"VM: no screen set by MIDlet";
                        }));
                }
            }
        } catch (const microemu::interp::VmStoppedException&) {
            sess->startup_done.store(true);
        } catch (Platform::Exception^ ex) {
            sess->startup_done.store(true);
            auto self = weak_this.Resolve<MainPage>();
            if (self != nullptr && !sess->stop_requested.load() && self->launch_generation_ == gen) {
                self->ShowCrashLog(L"[VM] " + ref new String(format_platform_ex(ex).c_str()));
            }
        } catch (const std::exception& ex) {
            sess->startup_done.store(true);
            auto self = weak_this.Resolve<MainPage>();
            if (self != nullptr && !sess->stop_requested.load() && self->launch_generation_ == gen) {
                self->ShowCrashLog(L"[VM] " + to_platform(ex.what()));
            }
        } catch (...) {
            sess->startup_done.store(true);
            auto self = weak_this.Resolve<MainPage>();
            if (self != nullptr && !sess->stop_requested.load() && self->launch_generation_ == gen) {
                self->ShowCrashLog(L"[VM] unknown exception");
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

void MainPage::RefreshCommandButtons() {
    Displayable* cur = Javax::display().current();
    std::vector<const Command*> cmds;
    if (cur != nullptr) {
        cmds = cur->soft_key_commands();
    }
    std::string sig;
    for (const Command* c : cmds) {
        if (c == nullptr) continue;
        sig += from_u16(c->label());
        sig.push_back('|');
    }
    if (cur == last_cmd_displayable_ && sig == last_cmd_sig_) return;
    last_cmd_displayable_ = cur;
    last_cmd_sig_ = sig;

    CommandButtonsPanel->Children->Clear();
    if (cmds.empty() || cur == nullptr) return;

    Platform::WeakReference weak_this(this);
    for (const Command* c : cmds) {
        if (c == nullptr) continue;
        auto btn = ref new Button();
        std::u16string lbl = c->label();
        btn->Content = lbl.empty() ? L"Command" : to_platform(lbl);
        btn->MinWidth = 0;
        btn->Padding = Thickness(10, 4, 10, 4);
        btn->Margin = Thickness(0, 0, 6, 0);
        btn->Click += ref new RoutedEventHandler([weak_this, cur, c](Object^, RoutedEventArgs^) {
            auto self = weak_this.Resolve<MainPage>();
            if (self != nullptr) {
                self->EnqueueInput([cur, c]() {
                    if (Javax::display().current() == cur) {
                        cur->dispatch_command(*c);
                    }
                });
            }
        });
        CommandButtonsPanel->Children->Append(btn);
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
        RefreshCommandButtons();

        ++fps_frames_;
        fps_elapsed_ms_ += dt_ms;
        if (fps_elapsed_ms_ >= 1000) {
            double fps = fps_frames_ * 1000.0 / static_cast<double>(fps_elapsed_ms_);
            if (JitStatusOverlay->Visibility == Windows::UI::Xaml::Visibility::Visible) {
                wchar_t buf[96];
                swprintf_s(buf, L"VM: %.1f fps | %dx%d", fps, frame_width_, frame_height_);
                TxtJitStatus->Text = ref new String(buf);
            }
            fps_frames_ = 0;
            fps_elapsed_ms_ = 0;
        }
    } catch (Platform::Exception^ ex) {
        ShowCrashLog(L"[Render] " + ref new String(format_platform_ex(ex).c_str()));
    } catch (const std::exception& ex) {
        ShowCrashLog(L"[Render] " + to_platform(ex.what()));
    } catch (...) {
        ShowCrashLog(L"[Render] unknown exception");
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
    concurrency::create_task(picker->PickSingleFileAsync()).then([weak_this](concurrency::task<StorageFile^> t) {
        auto self = weak_this.Resolve<MainPage>();
        if (self == nullptr) return;
        try {
            StorageFile^ file = t.get();
            if (file != nullptr) {
                self->OpenJarFile(file);
            }
        } catch (const concurrency::task_canceled&) {
            // User cancelled picker; ignore.
        } catch (Platform::Exception^ ex) {
            self->ShowCrashLog(L"[Open] picker error: " + ref new String(format_platform_ex(ex).c_str()));
        } catch (const std::exception& ex) {
            self->ShowCrashLog(L"[Open] picker error: " + to_platform(ex.what()));
        } catch (...) {
            self->ShowCrashLog(L"[Open] picker error: unknown exception");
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
    EnqueueInput([x, y]() { Javax::display().pointer_pressed(x, y); });
}

void MainPage::ScreenImage_PointerMoved(Object^ sender, PointerRoutedEventArgs^ e) {
    if (!pointer_down_ || e->Pointer->PointerId != active_pointer_id_) return;
    int x = 0, y = 0;
    if (!MapPointerToScreen(e, &x, &y)) return;
    EnqueueInput([x, y]() { Javax::display().pointer_dragged(x, y); });
}

void MainPage::ScreenImage_PointerReleased(Object^ sender, PointerRoutedEventArgs^ e) {
    if (!pointer_down_ || e->Pointer->PointerId != active_pointer_id_) return;
    int x = 0, y = 0;
    if (MapPointerToScreen(e, &x, &y)) {
        EnqueueInput([x, y]() { Javax::display().pointer_released(x, y); });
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
    clear_persisted_logs();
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
    clear_rms_scope(sess->scope);
    TxtSettingsStatus->Text = L"Saved data (RMS) cleared.";
    TxtSettingsStatus->Visibility = Windows::UI::Xaml::Visibility::Visible;
    AppendLog(L"[RMS] cleared for " + to_platform(sess->file_name));
}

void MainPage::BtnSettingsSave_Click(Object^ sender, RoutedEventArgs^ e) {
    auto sess = get_session(session_holder_);
    if (!sess) return;
    SaveJarSettingsFromUi(sess->scope);
    int w = 240, h = 320;
    ReadSelectedResolution(&w, &h);
    TxtSettingsStatus->Text = L"Settings saved (" + w.ToString() + L"x" + h.ToString() + L").";
    TxtSettingsStatus->Visibility = Windows::UI::Xaml::Visibility::Visible;
}

void MainPage::BtnSettingsSaveLaunch_Click(Object^ sender, RoutedEventArgs^ e) {
    LaunchCurrentJar();
}
