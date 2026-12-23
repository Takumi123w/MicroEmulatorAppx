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
    src/lcdui/font.cpp
    src/lcdui/graphics.cpp
    src/lcdui/png.cpp
    src/lcdui/text_layout.cpp
    src/lcdui/spacer.cpp
    src/lcdui/item.cpp
    src/lcdui/displayable.cpp
    src/lcdui/form.cpp
    src/lcdui/alert.cpp
    src/lcdui/canvas.cpp
    src/lcdui/display.cpp
    src/lcdui/gauge.cpp
    src/lcdui/image_item.cpp
    src/lcdui/custom_item.cpp
    src/lcdui/text_editor.cpp
    src/lcdui/text_field.cpp
    src/lcdui/text_box.cpp
    src/lcdui/choice_group.cpp
    src/lcdui/date_field.cpp
    src/lcdui/image.cpp
    src/lcdui/list.cpp
    src/lcdui/game_canvas.cpp
    src/lcdui/font_atlas.cpp
    src/lcdui/glyph_font_renderer.cpp
    src/jar/inflate.cpp
    src/jar/jar_reader.cpp
    src/interp/rms.cpp
    src/interp/java_format.cpp
    src/interp/host_sig.cpp
    src/interp/class_model.cpp
    src/interp/java_throw.cpp
    src/interp/object_model.cpp
    src/interp/vm.cpp
    src/interp/exec.cpp
    src/interp/monitors.cpp
    src/media/vorbis/utils.cpp
    src/media/vorbis/ring_buffer.cpp
    src/media/vorbis/huffman.cpp
    src/media/vorbis/mdct.cpp
    src/shell/key_map.cpp
    src/shell/keypad_model.cpp
    src/shell/soft_keyboard_model.cpp
    src/shell/jar_settings.cpp
    src/shell/recent_jars.cpp
    src/shell/text_key_map.cpp
    src/interp/runtime_objects.cpp
    src/interp/java_collections.cpp
    src/interp/java_util.cpp
    src/interp/jar_class_loader.cpp
    src/interp/libraries.cpp
    src/interp/java_filter_stream.cpp
    src/interp/javax.cpp
    src/interp/host_bridge.cpp
    src/lcdui/game/layer.cpp
    src/lcdui/game/layer_manager.cpp
    src/lcdui/game/sprite.cpp
    src/lcdui/game/tiled_layer.cpp
    src/interp/thumb2_assembler.cpp
    src/interp/thumb2_disasm.cpp
    src/media/audio_format_scanner.cpp
    src/media/amr_3gp_muxer.cpp
    src/media/wav_writer.cpp
    src/media/adts_mp4_muxer.cpp
    src/media/midi_stream.cpp
    src/media/media_common.cpp
    src/media/audio_converter.cpp
    src/media/midi_synth.cpp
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

add_executable(microemu_jar_runner
    tools/jar_runner.cpp
)

target_link_libraries(microemu_jar_runner PRIVATE microemu_core)

add_executable(microemu_lcdui_leaf_tests
    tests/lcdui_leaf_test.cpp
)

target_include_directories(microemu_lcdui_leaf_tests PRIVATE ${CMAKE_CURRENT_SOURCE_DIR}/include)

enable_testing()
add_test(NAME microemu_smoke COMMAND microemu_tests)
add_test(NAME microemu_lcdui_leaf COMMAND microemu_lcdui_leaf_tests)

foreach(t lcdui_leaf_test:tests/lcdui_leaf_test.cpp png_test:tests/png_test.cpp thumb2_test:tests/thumb2_test.cpp media_test:tests/media_test.cpp lcdui_core_test:tests/lcdui_core_test.cpp lcdui_items_test:tests/lcdui_items_test.cpp lcdui_input_test:tests/lcdui_input_test.cpp lcdui_game_test:tests/lcdui_game_test.cpp glyph_font_test:tests/glyph_font_test.cpp jar_reader_test:tests/jar_reader_test.cpp rms_test:tests/rms_test.cpp interp_format_test:tests/interp_format_test.cpp class_model_test:tests/class_model_test.cpp vm_test:tests/vm_test.cpp monitors_test:tests/monitors_test.cpp media_vorbis_foundation_test:tests/media_vorbis_foundation_test.cpp library_vm_test:tests/library_vm_test.cpp library_coverage_test:tests/library_coverage_test.cpp rt_classes_test:tests/rt_classes_test.cpp rt_interp_test:tests/rt_interp_test.cpp shell_key_map_test:tests/shell_key_map_test.cpp shell_keyboard_test:tests/shell_keyboard_test.cpp shell_jar_settings_test:tests/shell_jar_settings_test.cpp shell_recent_jars_test:tests/shell_recent_jars_test.cpp shell_text_key_map_test:tests/shell_text_key_map_test.cpp)
    string(REPLACE ":" ";" parts ${t})
    list(GET parts 0 name)
    list(GET parts 1 src)
    add_executable(microemu_${name} ${src})
    target_include_directories(microemu_${name} PRIVATE ${CMAKE_CURRENT_SOURCE_DIR}/include)
    target_link_libraries(microemu_${name} PRIVATE microemu_core)
    add_test(NAME microemu_${name} COMMAND microemu_${name})
endforeach()
