cmake_minimum_required(VERSION 3.20)
project(MicroEmulatorAppxCpp LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

add_library(microemu_core STATIC
    src/jar_reader.cpp
    src/rms_store.cpp
    src/lcdui_canvas.cpp
    src/m3g_rasterizer.cpp
    src/media_audio.cpp
    src/midlet_runtime.cpp
    src/vm_interp.cpp
    src/cxx_bridge.cpp
)

target_include_directories(microemu_core
    PUBLIC
        ${CMAKE_CURRENT_SOURCE_DIR}/include
)

if (MSVC)
    target_compile_options(microemu_core PRIVATE /W4 /permissive-)
else()
    target_compile_options(microemu_core PRIVATE -Wall -Wextra -Wpedantic)
endif()

add_executable(microemu_tests
    tests/main.cpp
)

target_link_libraries(microemu_tests PRIVATE microemu_core)

add_executable(microemu_lcdui_leaf_tests
    tests/lcdui_leaf_test.cpp
)

target_include_directories(microemu_lcdui_leaf_tests PRIVATE ${CMAKE_CURRENT_SOURCE_DIR}/include)

enable_testing()
add_test(NAME microemu_smoke COMMAND microemu_tests)
add_test(NAME microemu_lcdui_leaf COMMAND microemu_lcdui_leaf_tests)
