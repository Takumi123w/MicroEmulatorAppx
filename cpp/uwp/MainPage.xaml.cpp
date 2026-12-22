// C++/CX start page and emulator shell. Port of uwp-template/MainPage.xaml.cs.
// Handlers that need file access, the JAR launcher or device bridges log "not yet ported"
// until their portable model and view code land (see cpp/PORTING.md).
#include "pch.h"
#if __has_include("MainPage.g.hpp")
#pragma message("DIAG: MainPage.g.hpp found")
#else
#pragma message("DIAG: MainPage.g.hpp NOT found")
#endif
#if __has_include("MainPage.g.hpp")
#include "MainPage.g.hpp"
#endif
#include "MainPage.xaml.h"

#include <string>

using namespace LumiaApp;
using namespace Platform;
using namespace Windows::ApplicationModel::DataTransfer;
using namespace Windows::UI::Xaml;
using namespace Windows::UI::Xaml::Controls;
using namespace Windows::UI::Xaml::Input;

MainPage::MainPage() : log_text_(ref new String(L"")) {
    InitializeComponent();
    ShowStartPage();
}

void MainPage::AppendLog(String^ line) {
    std::wstring text = log_text_->Data();
    if (!text.empty()) {
        text += L"\n";
    }
    text += line->Data();
    log_text_ = ref new String(text.c_str());
    if (LogOverlay->Visibility == Windows::UI::Xaml::Visibility::Visible) {
        TxtFullLog->Text = log_text_;
    }
}

void MainPage::ShowOverlay(UIElement^ overlay, bool visible) {
    overlay->Visibility = visible ? Windows::UI::Xaml::Visibility::Visible : Windows::UI::Xaml::Visibility::Collapsed;
}

void MainPage::ShowStartPage() {
    StartPagePanel->Visibility = Windows::UI::Xaml::Visibility::Visible;
    EmulatorPanel->Visibility = Windows::UI::Xaml::Visibility::Collapsed;
}

void MainPage::ShowEmulatorPanel() {
    StartPagePanel->Visibility = Windows::UI::Xaml::Visibility::Collapsed;
    EmulatorPanel->Visibility = Windows::UI::Xaml::Visibility::Visible;
}

void MainPage::NotPortedYet(String^ what) {
    std::wstring line = L"not yet ported: ";
    line += what->Data();
    AppendLog(ref new String(line.c_str()));
}

void MainPage::HandleActivationArgument(String^ argument) {
    NotPortedYet(L"launch from activation argument");
}

void MainPage::HandleActivatedFile(Windows::Storage::StorageFile^ file) {
    NotPortedYet(L"open .jar from file activation");
}

// --- Start page and emulator panel ---

void MainPage::BtnOpenJar_Click(Object^ sender, RoutedEventArgs^ e) {
    NotPortedYet(L"Open .jar (file picker)");
}

void MainPage::BtnViewLog_Click(Object^ sender, RoutedEventArgs^ e) {
    TxtFullLog->Text = log_text_;
    ShowOverlay(LogOverlay, true);
}

void MainPage::BtnEmulatorSettings_Click(Object^ sender, RoutedEventArgs^ e) {
    ShowOverlay(EmulatorSettingsOverlay, true);
}

void MainPage::BtnBackToStart_Click(Object^ sender, RoutedEventArgs^ e) {
    ShowStartPage();
}

void MainPage::BtnSwitchCamera_Click(Object^ sender, RoutedEventArgs^ e) {
    NotPortedYet(L"switch camera");
}

// Game-screen pointer input is mapped by the input model, which is not ported yet.
void MainPage::ScreenImage_PointerPressed(Object^ sender, PointerRoutedEventArgs^ e) {}
void MainPage::ScreenImage_PointerMoved(Object^ sender, PointerRoutedEventArgs^ e) {}
void MainPage::ScreenImage_PointerReleased(Object^ sender, PointerRoutedEventArgs^ e) {}
void MainPage::ScreenImage_PointerCanceled(Object^ sender, PointerRoutedEventArgs^ e) {}
void MainPage::ScreenImage_PointerCaptureLost(Object^ sender, PointerRoutedEventArgs^ e) {}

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
    CustomResolutionPanel->Visibility = custom ? Windows::UI::Xaml::Visibility::Visible : Windows::UI::Xaml::Visibility::Collapsed;
}

void MainPage::BtnSettingsClearRms_Click(Object^ sender, RoutedEventArgs^ e) {
    NotPortedYet(L"Clear saved data (RMS)");
}

void MainPage::BtnSettingsSave_Click(Object^ sender, RoutedEventArgs^ e) {
    NotPortedYet(L"Save JAR settings");
}

void MainPage::BtnSettingsSaveLaunch_Click(Object^ sender, RoutedEventArgs^ e) {
    NotPortedYet(L"Save & launch");
}
