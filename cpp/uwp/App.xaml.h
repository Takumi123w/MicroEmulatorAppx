// C++/CX application shell. Port of uwp-template/App.xaml.cs.
#pragma once

#include "App.g.h"

namespace LumiaApp {

ref class App sealed {
public:
    App();

protected:
    virtual void OnLaunched(Windows::ApplicationModel::Activation::LaunchActivatedEventArgs^ e) override;
    virtual void OnFileActivated(Windows::ApplicationModel::Activation::FileActivatedEventArgs^ args) override;

private:
    Windows::UI::Xaml::Controls::Frame^ EnsureRootFrame();
    void OnUnhandledException(Platform::Object^ sender, Windows::UI::Xaml::UnhandledExceptionEventArgs^ e);
};

}  // namespace LumiaApp
