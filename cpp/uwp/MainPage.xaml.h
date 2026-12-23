// C++/CX start page and emulator shell. Port of uwp-template/MainPage.xaml.cs.
#pragma once

#include "MainPage.g.h"

#include <cstdint>
#include <functional>
#include <memory>
#include <string>
#include <vector>

namespace LumiaApp {

struct EmulatorSession;

public ref class MainPage sealed {
public:
    MainPage();

    // Called by App when the app is activated with a string argument or a file.
    void HandleActivationArgument(Platform::String^ argument);
    void HandleActivatedFile(Windows::Storage::StorageFile^ file);
    // Called on crash or unhandled exception to persist and immediately show the log overlay.
    void ShowCrashLog(Platform::String^ line);

private:
    // Full-log buffer, appended by AppendLog (thread-safe via UI dispatcher).
    void AppendLog(Platform::String^ line);
    void AppendLogInternal(Platform::String^ line, bool persist, bool show_overlay, bool is_crash);
    void ShowOverlay(Windows::UI::Xaml::UIElement^ overlay, bool visible);
    void ShowStartPage();
    void ShowEmulatorPanel();
    void NotPortedYet(Platform::String^ what);
    bool IsAnyOverlayOpen();

    // Recent JARs list and per-JAR settings persistence.
    void RefreshRecentJars();
    void AddToRecentJars(const std::string& file_name, const std::string& display_name,
                         const std::string& version, const std::vector<std::uint8_t>& bytes);
    void OpenRecentJar(Platform::String^ stored_file, Platform::String^ display_name);
    void LoadJarSettingsIntoUi(const std::string& scope);
    void SaveJarSettingsFromUi(const std::string& scope);

    // JAR loading and MIDlet execution.
    void OpenJarFile(Windows::Storage::StorageFile^ file);
    void OpenJarBytes(const std::string& file_name, std::vector<std::uint8_t> bytes);
    void PopulateJarSettings();
    void LaunchCurrentJar();
    void StopEmulator();
    void ReadSelectedResolution(int* out_w, int* out_h);
    double ReadSelectedScale();
    std::string ReadSelectedKeypad();
    bool MapPointerToScreen(Windows::UI::Xaml::Input::PointerRoutedEventArgs^ e, int* out_x, int* out_y);
    void EnqueueInput(std::function<void()> action);
    void PresentFramebuffer();
    void RefreshCommandButtons();
    void OnRenderTick(Platform::Object^ sender, Platform::Object^ e);

    // Virtual keypad and hardware keyboard.
    void BuildKeypad();
    void UpdateKeypadVisibility();
    void ChkKeypad_Changed(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void CoreWindow_KeyDown(Windows::UI::Core::CoreWindow^ sender, Windows::UI::Core::KeyEventArgs^ e);
    void CoreWindow_KeyUp(Windows::UI::Core::CoreWindow^ sender, Windows::UI::Core::KeyEventArgs^ e);

    // Start page and emulator panel.
    void BtnOpenJar_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnViewLog_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnEmulatorSettings_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnBackToStart_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnSwitchCamera_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);

    // Pointer input on the game screen.
    void ScreenImage_PointerPressed(Platform::Object^ sender, Windows::UI::Xaml::Input::PointerRoutedEventArgs^ e);
    void ScreenImage_PointerMoved(Platform::Object^ sender, Windows::UI::Xaml::Input::PointerRoutedEventArgs^ e);
    void ScreenImage_PointerReleased(Platform::Object^ sender, Windows::UI::Xaml::Input::PointerRoutedEventArgs^ e);
    void ScreenImage_PointerCanceled(Platform::Object^ sender, Windows::UI::Xaml::Input::PointerRoutedEventArgs^ e);
    void ScreenImage_PointerCaptureLost(Platform::Object^ sender, Windows::UI::Xaml::Input::PointerRoutedEventArgs^ e);

    // Full log overlay.
    void BtnCopyLog_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnClearLog_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnCloseLog_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);

    // Emulator settings overlay (device diagnostics and file storage roots).
    void BtnCloseEmulatorSettings_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void TglJitOverlay_Toggled(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnSetRootE_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnSetRootF_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);

    // JAR settings overlay.
    void BtnCloseSettings_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void CmbSettingsResolution_SelectionChanged(Platform::Object^ sender, Windows::UI::Xaml::Controls::SelectionChangedEventArgs^ e);
    void BtnSettingsClearRms_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnSettingsSave_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnSettingsSaveLaunch_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);

    Platform::String^ log_text_;
    Windows::UI::Xaml::Media::Imaging::WriteableBitmap^ frame_bitmap_;
    Windows::UI::Xaml::DispatcherTimer^ render_timer_;
    int frame_width_;
    int frame_height_;
    int launch_generation_;
    bool pointer_down_;
    unsigned int active_pointer_id_;
    int fps_frames_;
    long long fps_elapsed_ms_;
    void* last_cmd_displayable_;
    std::string last_cmd_sig_;
    Platform::Object^ session_holder_;
};

}  // namespace LumiaApp
