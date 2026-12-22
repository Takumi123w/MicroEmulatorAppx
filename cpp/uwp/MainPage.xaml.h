// C++/CX start page and emulator shell. Port of uwp-template/MainPage.xaml.cs.
// Logic lives in the portable models under cpp/include/shell/; this file is the view.
#pragma once

#include "MainPage.g.h"

namespace LumiaApp {

public ref class MainPage sealed {
public:
    MainPage();

    // Called by App when the app is activated with a string argument or a file.
    void HandleActivationArgument(Platform::String^ argument);
    void HandleActivatedFile(Windows::Storage::StorageFile^ file);

private:
    // Full-log buffer, appended by AppendLog (the view side of the C# log).
    void AppendLog(Platform::String^ line);
    void ShowOverlay(Windows::UI::Xaml::UIElement^ overlay, bool visible);
    void ShowStartPage();
    void ShowEmulatorPanel();
    void NotPortedYet(Platform::String^ what);

    // Start page and emulator panel.
    void BtnOpenJar_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnViewLog_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnEmulatorSettings_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnBackToStart_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);
    void BtnSwitchCamera_Click(Platform::Object^ sender, Windows::UI::Xaml::RoutedEventArgs^ e);

    // Pointer input on the game screen. Mapped to MIDP pointer events by the input model (not yet ported).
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
};

}  // namespace LumiaApp
