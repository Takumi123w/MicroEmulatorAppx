// C++/CX start page and emulator shell. Port of uwp-template/MainPage.xaml.cs.
#pragma once

#include "MainPage.g.h"

#include <memory>

namespace LumiaApp {

struct EmulatorSession;

public ref class MainPage sealed {
public:
    MainPage();

    // Called by App when the app is activated with a string argument or a file.
    void HandleActivationArgument(Platform::String^ argument);
    void HandleActivatedFile(Windows::Storage::StorageFile^ file);

private:
    // Full-log buffer, appended by AppendLog (thread-safe via UI dispatcher).
    void AppendLog(Platform::String^ line);
    void ShowOverlay(Windows::UI::Xaml::UIElement^ overlay, bool visible);
    void ShowStartPage();
    void ShowEmulatorPanel();
    void NotPortedYet(Platform::String^ what);

    // JAR loading and MIDlet execution.
    void OpenJarFile(Windows::Storage::StorageFile^ file);
    void PopulateJarSettings();
    void LaunchCurrentJar();
    void StopEmulator();
    void ReadSelectedResolution(int* out_w, int* out_h);
    bool MapPointerToScreen(Windows::UI::Xaml::Input::PointerRoutedEventArgs^ e, int* out_x, int* out_y);
    void PresentFramebuffer();
    void OnRenderTick(Platform::Object^ sender, Platform::Object^ e);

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
    bool pointer_down_;
    unsigned int active_pointer_id_;
    Platform::Object^ session_holder_;
};

}  // namespace LumiaApp
