// Compiles the XAML-generated definitions (InitializeComponent, Connect,
// GetXamlType and friends) into one object. The XAML markup pass writes
// App.g.hpp and MainPage.g.hpp after the C++ sources compile, so this file is
// built by a target in LumiaAppCxx.vcxproj that runs after that pass.
#include "pch.h"
#include "App.g.hpp"
#include "MainPage.g.hpp"
