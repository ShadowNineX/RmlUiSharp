cmake_minimum_required(VERSION 3.24)
# LuaJIT requires an explicit deployment target even for a native build.
# Keep Cargo, CMake and LuaJIT on the caller's target when one was supplied.
if(CMAKE_HOST_APPLE AND NOT CMAKE_OSX_DEPLOYMENT_TARGET AND NOT DEFINED ENV{MACOSX_DEPLOYMENT_TARGET})
    set(CMAKE_OSX_DEPLOYMENT_TARGET "12.0" CACHE STRING "Minimum macOS version")
endif()
project(RmlUiSharpNative LANGUAGES C CXX)

include(FetchContent)
set(BUILD_SHARED_LIBS OFF CACHE BOOL "" FORCE)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)
set(CMAKE_DISABLE_FIND_PACKAGE_Freetype ON)
foreach(dep ZLIB BZIP2 PNG HARFBUZZ BROTLI HVF)
    set(FT_DISABLE_${dep} ON CACHE BOOL "" FORCE)
endforeach()
FetchContent_Declare(freetype
    URL https://codeload.github.com/freetype/freetype/tar.gz/refs/tags/VER-2-15-0
    URL_HASH SHA256=87c7f1f8699b91e89f773f7dcfa505b044e1dae67f62a55d4e29c3afdcac4fb8)
FetchContent_MakeAvailable(freetype)
add_library(Freetype::Freetype ALIAS freetype)

option(SHARP_SVG "Build the SVG plugin" OFF)
option(SHARP_LOTTIE "Build the Lottie plugin" OFF)
option(SHARP_LUA "Build the Lua plugin" OFF)
# Build the plugins as separate modules. All modules use one RmlUi registry.
set(RMLUI_SVG_PLUGIN OFF CACHE BOOL "" FORCE)
set(RMLUI_LOTTIE_PLUGIN OFF CACHE BOOL "" FORCE)
set(RMLUI_LUA_BINDINGS ${SHARP_LUA} CACHE BOOL "" FORCE)

if(SHARP_SVG)
    set(LUNASVG_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)
    set(PLUTOVG_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)
    FetchContent_Declare(lunasvg
        URL https://codeload.github.com/sammycage/lunasvg/tar.gz/refs/tags/v3.5.0
        URL_HASH SHA256=1abf1472ee6c4d19797916e8cc3c2e4b628e0d81178ffac60bdb0d457e32c690)
    FetchContent_MakeAvailable(lunasvg)
endif()

if(SHARP_LOTTIE)
    # rlottie declares CMake 3.3, which CMake 4 no longer accepts by default.
    set(CMAKE_POLICY_VERSION_MINIMUM 3.5)
    set(LOTTIE_MODULE OFF CACHE BOOL "" FORCE)
    set(LOTTIE_TEST OFF CACHE BOOL "" FORCE)
    FetchContent_Declare(rlottie
        URL https://codeload.github.com/Samsung/rlottie/tar.gz/ea06d2f29ba01b8d06c00a838d107f5e484ae59b
        URL_HASH SHA256=a89e071a3455ccbf8f61af67aad0657259ae9aabdf3afe3a0670954370cdd37a)
    FetchContent_MakeAvailable(rlottie)
    # rlottie exports its own shared-library version script through the static
    # target. It would hide the C entry point of our Linux Lottie module.
    if(UNIX)
        get_target_property(rlottie_links rlottie INTERFACE_LINK_LIBRARIES)
        if(APPLE)
            # The upstream static target propagates a malformed linker option
            # with embedded spaces. The shared module uses the normal default.
            list(FILTER rlottie_links EXCLUDE REGEX "-undefined error")
            # Apple Clang defines __ARM_NEON__ on arm64. This revision of
            # rlottie uses that define to call its 32-bit ARM Pixman assembly.
            # Use its portable compositor on Apple Silicon instead.
            target_compile_options(rlottie PRIVATE "$<$<COMPILE_LANGUAGE:CXX>:-U__ARM_NEON__>")
        else()
            list(FILTER rlottie_links EXCLUDE REGEX "rlottie[.]expmap")
        endif()
        set_property(TARGET rlottie PROPERTY INTERFACE_LINK_LIBRARIES "${rlottie_links}")
    endif()
endif()

if(SHARP_LUA)
    FetchContent_Declare(lua_source
        URL https://www.lua.org/ftp/lua-5.4.9.tar.gz
        URL_HASH SHA256=2335b6c582a52654f94612bf10d2f4672805d05329aa6568b1d8cd9e5c6fb8e6)
    FetchContent_MakeAvailable(lua_source)
    file(GLOB lua_sources CONFIGURE_DEPENDS "${lua_source_SOURCE_DIR}/src/*.c")
    list(FILTER lua_sources EXCLUDE REGEX "/(lua|luac)\\.c$")
    add_library(lua_static STATIC ${lua_sources})
    target_include_directories(lua_static PUBLIC "${lua_source_SOURCE_DIR}/src")
    add_library(Lua::Lua INTERFACE IMPORTED)
    set_target_properties(Lua::Lua PROPERTIES INTERFACE_LINK_LIBRARIES lua_static)
endif()

set(BUILD_SHARED_LIBS ON CACHE BOOL "" FORCE)
set(RMLUI_THIRDPARTY_CONTAINERS OFF CACHE BOOL "" FORCE)
set(CMAKE_BUILD_WITH_INSTALL_RPATH ON)
if(APPLE)
    set(CMAKE_MACOSX_RPATH ON)
    set(CMAKE_INSTALL_NAME_DIR "@rpath")
    set(CMAKE_INSTALL_RPATH "@loader_path")
elseif(UNIX)
    set(CMAKE_INSTALL_RPATH "$ORIGIN")
endif()
FetchContent_Declare(rmlui
    URL https://codeload.github.com/mikke89/RmlUi/tar.gz/refs/tags/6.3
    URL_HASH SHA256=d977298bb6147610e5984d5db85ddf284020d655a8713913f6982074f1dbdede
    SOURCE_SUBDIR sharp-populate-only)
FetchContent_MakeAvailable(rmlui)
file(WRITE "${CMAKE_BINARY_DIR}/upstream-include-path.txt" "${rmlui_SOURCE_DIR}/Include")
include(patches/GuardRmlUiNumbers.cmake)
include(patches/GuardRmlUiFloatingIntegerConversion.cmake)
include(patches/GuardRmlUiMediaQueries.cmake)
include(patches/GuardRmlUiTextureSource.cmake)
include(patches/GuardRmlUiTextareaImport.cmake)
include(patches/GuardRmlUiImeMaxLength.cmake)
include(patches/GuardRmlUiTextInputImport.cmake)
include(patches/GuardRmlUiDecoratorCache.cmake)
include(patches/GuardRmlUiLegacyRenderer.cmake)
include(patches/GuardRmlUiRendererRetirement.cmake)
sharp_stage_rmlui_media_query_access("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source"
    ${sharp_texture_source_files} ${sharp_rmlui_textarea_import_headers}
    Source/Core/Elements/WidgetTextInput.cpp
    ${sharp_rmlui_text_input_import_headers} ${sharp_decorator_cache_files}
    ${sharp_legacy_renderer_header} ${sharp_rmlui_renderer_retirement_files} ${sharp_rmlui_floating_integer_converter})
sharp_stage_rmlui_floating_integer_conversion("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
sharp_stage_rmlui_texture_source("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
sharp_stage_rmlui_textarea_import("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
sharp_stage_rmlui_ime_max_length("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
sharp_stage_rmlui_text_input_import("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
sharp_stage_rmlui_decorator_cache("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
sharp_stage_rmlui_legacy_renderer("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
sharp_stage_rmlui_renderer_retirement("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
set(rmlui_SOURCE_DIR "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-source")
add_subdirectory("${rmlui_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}/sharp-rmlui-build")
set_target_properties(rmlui_core PROPERTIES OUTPUT_NAME rmlui_engine)
set(modules rmlui_core rmlui_debugger)

# Build the guarded Core sources from the pinned 6.3 inputs in every native module build.
include(patches/GuardRmlUiDebugger.cmake)
include(patches/GuardRmlUiTemplates.cmake)
include(patches/GuardRmlUiDataTransforms.cmake)
include(patches/GuardRmlUiPerspective.cmake)
include(patches/GuardRmlUiDataViews.cmake)
include(patches/GuardRmlUiBindingApplication.cmake)
include(patches/GuardRmlUiEventDispatch.cmake)
include(patches/GuardRmlUiFontEffects.cmake)
include(patches/GuardRmlUiLuaEventBorrows.cmake)
include(patches/GuardRmlUiLuaElementBorrows.cmake)
include(patches/GuardRmlUiLuaTags.cmake)
include(patches/GuardRmlUiFormSubmission.cmake)
include(patches/GuardRmlUiSelectMarkup.cmake)
include(patches/GuardRmlUiFlexShorthand.cmake)
include(patches/GuardRmlUiVariableFontMetrics.cmake)
include(patches/GuardRmlUiRenderLayers.cmake)
include(patches/GuardRmlUiXmlHandlers.cmake)
set(rmlui_source_core "${rmlui_SOURCE_DIR}/Source/Core")
set(rmlui_guarded_core "${CMAKE_CURRENT_BINARY_DIR}/guarded-rmlui/Source/Core")
sharp_guard_rmlui_numbers("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_animation_iterations("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_templates("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_data_transforms("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_perspective("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_data_views("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_binding_application("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_event_dispatch("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_drag_source("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_font_effects("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_form_submission("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_select_markup("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_flex_shorthand("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_variable_font_metrics("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_render_layers("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_legacy_renderer("${rmlui_source_core}" "${rmlui_guarded_core}")
sharp_guard_rmlui_xml_handlers("${rmlui_source_core}" "${rmlui_guarded_core}")
if(SHARP_LUA)
    sharp_guard_rmlui_core_event_borrows("${rmlui_source_core}" "${rmlui_guarded_core}")
    sharp_guard_rmlui_lua_element_shutdown("${rmlui_source_core}" "${rmlui_guarded_core}")
    sharp_guard_rmlui_core_lua_tags("${rmlui_source_core}" "${rmlui_guarded_core}")
    set(lua_borrow_sources Event.cpp)
else()
    # Factory instantiates DataViewFor. Both translation units must see the
    # guarded private header, including builds without the Lua factory overlay.
    set(factory_checksum "45d38ab60bfee8e23f59655b2d9674880abeaf391d42e7e16637e09af60f0000")
    sharp_read_pinned_rmlui_source("${rmlui_source_core}/Factory.cpp" "${factory_checksum}" factory_source)
    sharp_guard_rmlui_document_factory(factory_source)
    sharp_write_guarded_rmlui_source("${rmlui_guarded_core}/Factory.cpp" "${factory_source}"
        "c0c0e266d5d332a0b516aa6a4e5abaff78deceb11521cd447a83530a1d3ef719")
endif()
sharp_guard_rmlui_renderer_retirement("${rmlui_source_core}" "${rmlui_guarded_core}")
set_source_files_properties("${rmlui_source_core}/FontEngineDefault/FontProvider.cpp" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
include(patches/GuardRmlUiDocumentRootAliases.cmake)
set(document_root_guarded_core "${rmlui_guarded_core}/document-roots")
sharp_guard_rmlui_document_root_aliases("${rmlui_guarded_core}" "${document_root_guarded_core}")
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${rmlui_source_core}/DataViewDefault.h" "${rmlui_source_core}/FontEffect.cpp")
foreach(source PropertyParserNumber.cpp ElementEffects.cpp ElementDocument.cpp DataTypeRegister.cpp TransformUtilities.cpp Element.cpp DataView.cpp ElementUtilities.cpp DataModel.cpp
               Context.cpp EventDispatcher.cpp Elements/ElementForm.cpp FontEngineDefault/FontFaceHandleDefault.cpp StyleSheetParser.cpp PropertyParserColour.cpp PropertyParserAnimation.cpp PropertySpecification.cpp
               DataViewDefault.cpp ElementText.cpp PropertyParserFontEffect.cpp ElementStyle.cpp Factory.cpp RenderManager.cpp RenderInterfaceCompatibility.cpp
               XMLParser.cpp Core.cpp Elements/WidgetDropDown.cpp ${lua_borrow_sources})
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${rmlui_source_core}/${source}")
    set_source_files_properties("${rmlui_source_core}/${source}" TARGET_DIRECTORY rmlui_core PROPERTIES HEADER_FILE_ONLY TRUE)
    get_filename_component(original_source_dir "${rmlui_source_core}/${source}" DIRECTORY)
    if(source STREQUAL "Context.cpp" OR source STREQUAL "Factory.cpp")
        set(guarded_source "${document_root_guarded_core}/${source}")
        # Preserve the guarded private headers seen by these translation units before the overlay.
        list(PREPEND original_source_dir "${rmlui_guarded_core}")
        list(APPEND original_source_dir "${CMAKE_CURRENT_SOURCE_DIR}/include")
    else()
        set(guarded_source "${rmlui_guarded_core}/${source}")
    endif()
    set_source_files_properties("${guarded_source}" TARGET_DIRECTORY rmlui_core PROPERTIES INCLUDE_DIRECTORIES "${original_source_dir}")
    target_sources(rmlui_core PRIVATE "${guarded_source}")
endforeach()
foreach(source Core.cpp EventDispatcher.cpp Element.cpp ElementDocument.cpp ElementUtilities.cpp DataModel.cpp DataViewDefault.cpp ElementText.cpp Elements/ElementForm.cpp Elements/WidgetDropDown.cpp PropertySpecification.cpp RenderManager.cpp XMLParser.cpp)
    set_property(SOURCE "${rmlui_guarded_core}/${source}" TARGET_DIRECTORY rmlui_core APPEND PROPERTY
        INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
endforeach()

set(document_scripting_source "${CMAKE_CURRENT_SOURCE_DIR}/patches/document_scripting.cpp")
set_source_files_properties("${document_scripting_source}" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
target_sources(rmlui_core PRIVATE "${document_scripting_source}")

set(document_roots_source "${CMAKE_CURRENT_SOURCE_DIR}/patches/document_root_aliases.cpp")
set_source_files_properties("${document_roots_source}" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
target_sources(rmlui_core PRIVATE "${document_roots_source}")

set(layer_scope_source "${CMAKE_CURRENT_SOURCE_DIR}/patches/render_layer_scope.cpp")
set_source_files_properties("${layer_scope_source}" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
target_sources(rmlui_core PRIVATE "${layer_scope_source}")

set(element_targets_source "${CMAKE_CURRENT_SOURCE_DIR}/patches/render_element_targets.cpp")
set_source_files_properties("${element_targets_source}" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
target_sources(rmlui_core PRIVATE "${element_targets_source}")

set(drag_event_source "${CMAKE_CURRENT_SOURCE_DIR}/patches/drag_event_core.cpp")
set_source_files_properties("${drag_event_source}" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
target_sources(rmlui_core PRIVATE "${drag_event_source}")

if(SHARP_LUA)
    foreach(source Event.cpp)
        set_property(SOURCE "${rmlui_guarded_core}/${source}" TARGET_DIRECTORY rmlui_core APPEND PROPERTY
            INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
    endforeach()
    set(lua_element_borrow_core "${CMAKE_CURRENT_SOURCE_DIR}/patches/lua_element_borrow_core.cpp")
    set_source_files_properties("${lua_element_borrow_core}" TARGET_DIRECTORY rmlui_core PROPERTIES
        INCLUDE_DIRECTORIES "${CMAKE_CURRENT_SOURCE_DIR}/include")
    target_sources(rmlui_core PRIVATE "${lua_element_borrow_core}")
endif()

# A former inspection target can release its hook after debugger shutdown.
set(debugger_source "${rmlui_SOURCE_DIR}/Source/Debugger/DebuggerPlugin.cpp")
set(debugger_guarded "${CMAKE_CURRENT_BINARY_DIR}/guarded-rmlui/Source/Debugger/DebuggerPlugin.cpp")
sharp_guard_rmlui_debugger("${debugger_source}" "${debugger_guarded}")
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${debugger_source}")
set_source_files_properties("${debugger_source}" TARGET_DIRECTORY rmlui_debugger PROPERTIES HEADER_FILE_ONLY TRUE)
set_source_files_properties("${debugger_guarded}" TARGET_DIRECTORY rmlui_debugger PROPERTIES
    INCLUDE_DIRECTORIES "${rmlui_SOURCE_DIR}/Source/Debugger")
target_sources(rmlui_debugger PRIVATE "${debugger_guarded}")

# A host can close the log beacon independently of the debugger's log document.
set(debugger_log_source "${rmlui_SOURCE_DIR}/Source/Debugger/ElementLog.cpp")
set(debugger_log_guarded "${CMAKE_CURRENT_BINARY_DIR}/guarded-rmlui/Source/Debugger/ElementLog.cpp")
sharp_guard_rmlui_debugger_log("${debugger_log_source}" "${debugger_log_guarded}")
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${debugger_log_source}")
set_source_files_properties("${debugger_log_source}" TARGET_DIRECTORY rmlui_debugger PROPERTIES HEADER_FILE_ONLY TRUE)
set_source_files_properties("${debugger_log_guarded}" TARGET_DIRECTORY rmlui_debugger PROPERTIES
    INCLUDE_DIRECTORIES "${rmlui_SOURCE_DIR}/Source/Debugger")
target_sources(rmlui_debugger PRIVATE "${debugger_log_guarded}")

# StyleSheetContainer is part of the public headers but not exported by the shared library.
# Build the small C++ adapter in Core so it can also use its internal StreamFile and ElementDefinition.
set(sheet_entry "${CMAKE_CURRENT_BINARY_DIR}/stylesheet_core.cpp")
file(GENERATE OUTPUT "${sheet_entry}" CONTENT
"#define SHARP_STYLESHEET_IMPLEMENTATION
#include \"${rmlui_SOURCE_DIR}/Source/Core/StreamFile.h\"
#include \"${rmlui_SOURCE_DIR}/Source/Core/ElementDefinition.h\"
#include \"${CMAKE_CURRENT_SOURCE_DIR}/include/stylesheet_core.hpp\"
")
target_sources(rmlui_core PRIVATE "${sheet_entry}")

# ComputedValues has non-exported getters; take the snapshot inside Core, not in the Rust bridge.
set(computed_entry "${CMAKE_CURRENT_BINARY_DIR}/computed_styles.cpp")
file(GENERATE OUTPUT "${computed_entry}" CONTENT
"#define SHARP_COMPUTED_STYLE_IMPLEMENTATION
#include \"${CMAKE_CURRENT_SOURCE_DIR}/include/computed_styles.hpp\"
")
target_sources(rmlui_core PRIVATE "${computed_entry}")

# Data view and controller base classes and the expression evaluator are private to Core.
set(data_binding_entry "${CMAKE_CURRENT_SOURCE_DIR}/patches/data_instancer_core.cpp")
set_source_files_properties("${data_binding_entry}" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${rmlui_source_core};${CMAKE_CURRENT_SOURCE_DIR}/include")
target_sources(rmlui_core PRIVATE "${data_binding_entry}")

# Event specifications are private to Core. Use them without modifying the registry.
set(event_projection_entry "${CMAKE_CURRENT_SOURCE_DIR}/patches/event_projection.cpp")
set_source_files_properties("${event_projection_entry}" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${rmlui_source_core};${CMAKE_CURRENT_SOURCE_DIR}/include")
target_sources(rmlui_core PRIVATE "${event_projection_entry}")

# ElementStyle is private to Core. Expose read access through a narrow adapter.
set(element_style_entry "${CMAKE_CURRENT_SOURCE_DIR}/patches/element_style_view.cpp")
set_source_files_properties("${element_style_entry}" TARGET_DIRECTORY rmlui_core PROPERTIES
    INCLUDE_DIRECTORIES "${rmlui_source_core};${CMAKE_CURRENT_SOURCE_DIR}/include")
target_sources(rmlui_core PRIVATE "${element_style_entry}")

# The upstream SVG and Lottie modules normally live inside Core. When separated
# on Windows only their own element types must lose the Core dllimport attribute.
function(sharp_element_plugin target name dependency)
    file(GLOB sources CONFIGURE_DEPENDS "${rmlui_SOURCE_DIR}/Source/${name}/*.cpp")
    add_library(${target} SHARED ${sources})
    target_link_libraries(${target} PRIVATE rmlui_core ${dependency})
    if(MSVC)
        set(prefix "${CMAKE_CURRENT_BINARY_DIR}/${target}_import.hpp")
        file(GENERATE OUTPUT "${prefix}" CONTENT "#include <RmlUi/Core.h>\n#undef RMLUICORE_API\n#define RMLUICORE_API\n#include <RmlUi/${name}/Element${name}.h>\n")
        target_compile_options(${target} PRIVATE "/FI${prefix}")
    endif()
endfunction()

if(SHARP_SVG)
    sharp_element_plugin(rmlui_svg SVG lunasvg)
    include(patches/GuardRmlUiSvgCache.cmake)
    set(svg_source_dir "${rmlui_SOURCE_DIR}/Source/SVG")
    set(svg_cache_source "${svg_source_dir}/SVGCache.cpp")
    set(svg_guarded_cache "${CMAKE_CURRENT_BINARY_DIR}/guarded-rmlui/Source/SVG/SVGCache.cpp")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${svg_cache_source}")
    sharp_guard_rmlui_svg_cache("${svg_cache_source}" "${svg_guarded_cache}")
    set_source_files_properties("${svg_cache_source}" PROPERTIES HEADER_FILE_ONLY TRUE)
    set_source_files_properties("${svg_guarded_cache}" PROPERTIES INCLUDE_DIRECTORIES "${svg_source_dir}")
    target_sources(rmlui_svg PRIVATE "${svg_guarded_cache}" "${rmlui_SOURCE_DIR}/Source/Core/XMLNodeHandlerDefault.cpp")
    list(APPEND modules rmlui_svg)
endif()
if(SHARP_LOTTIE)
    include(patches/GuardRlottieExternalImages.cmake)
    set(rlottie_parser_dir "${rlottie_SOURCE_DIR}/src/lottie")
    set(rlottie_parser "${rlottie_parser_dir}/lottieparser.cpp")
    set(rlottie_guarded_parser "${CMAKE_CURRENT_BINARY_DIR}/guarded-rlottie/lottieparser.cpp")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${rlottie_parser}")
    sharp_guard_rlottie_external_images("${rlottie_parser}" "${rlottie_guarded_parser}")
    set_source_files_properties("${rlottie_parser}" TARGET_DIRECTORY rlottie PROPERTIES HEADER_FILE_ONLY TRUE)
    set_source_files_properties("${rlottie_guarded_parser}" TARGET_DIRECTORY rlottie PROPERTIES
        INCLUDE_DIRECTORIES "${rlottie_parser_dir};${CMAKE_CURRENT_SOURCE_DIR}/include")
    target_sources(rlottie PRIVATE "${rlottie_guarded_parser}")

    sharp_element_plugin(rmlui_lottie Lottie rlottie)
    include(patches/GuardRmlUiLottieSource.cmake)
    set(lottie_source_dir "${rmlui_SOURCE_DIR}/Source/Lottie")
    set(lottie_source "${lottie_source_dir}/ElementLottie.cpp")
    set(lottie_guarded_source "${CMAKE_CURRENT_BINARY_DIR}/guarded-rmlui/Source/Lottie/ElementLottie.cpp")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${lottie_source}")
    sharp_guard_rmlui_lottie_source("${lottie_source}" "${lottie_guarded_source}")
    set_source_files_properties("${lottie_source}" PROPERTIES HEADER_FILE_ONLY TRUE)
    set_source_files_properties("${lottie_guarded_source}" PROPERTIES INCLUDE_DIRECTORIES "${lottie_source_dir}")
    target_sources(rmlui_lottie PRIVATE "${lottie_guarded_source}")
    list(APPEND modules rmlui_lottie)
endif()
if(SHARP_LUA)
    list(APPEND modules rmlui_lua)
endif()
foreach(plugin rmlui_svg rmlui_lottie rmlui_lua)
    if(TARGET ${plugin})
        set(entry "${CMAKE_CURRENT_BINARY_DIR}/${plugin}_entry.cpp")
        file(GENERATE OUTPUT "${entry}" CONTENT "#define ${plugin}_entry\n#include \"extensions.hpp\"\n")
        target_sources(${plugin} PRIVATE "${entry}")
        target_include_directories(${plugin} PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}/include" "${rmlui_SOURCE_DIR}/Source")
    endif()
endforeach()
set_target_properties(${modules} PROPERTIES
    ARCHIVE_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib"
    LIBRARY_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib"
    RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib")
add_custom_target(sharp_modules DEPENDS ${modules})
add_executable(sharp_texture_source_lifetime_test EXCLUDE_FROM_ALL tests/texture_source_lifetime.cpp)
target_link_libraries(sharp_texture_source_lifetime_test PRIVATE rmlui_core)
set_target_properties(sharp_texture_source_lifetime_test PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib")
add_custom_target(sharp_texture_source_lifetime
    COMMAND "$<TARGET_FILE:sharp_texture_source_lifetime_test>"
    DEPENDS sharp_texture_source_lifetime_test VERBATIM)

add_custom_target(sharp_native_parity)
function(sharp_add_parity_fixture target source)
    add_executable(${target} EXCLUDE_FROM_ALL "${source}" ${ARGN})
    target_compile_features(${target} PRIVATE cxx_std_17)
    target_link_libraries(${target} PRIVATE rmlui_core)
    set_target_properties(${target} PROPERTIES RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib")
    add_custom_target(${target}_run
        COMMAND "$<TARGET_FILE:${target}>"
        DEPENDS ${target} VERBATIM)
    add_dependencies(sharp_native_parity ${target}_run)
endfunction()

sharp_add_parity_fixture(sharp_foundation_parity tests/foundation_parity.cpp)
sharp_add_parity_fixture(sharp_data_binding_exact tests/data_binding_exact.cpp)
sharp_add_parity_fixture(sharp_core_value_exact tests/core_value_exact.cpp)
sharp_add_parity_fixture(sharp_core_value_no_rtti tests/core_value_exact.cpp)
if(MSVC)
    target_compile_options(sharp_core_value_no_rtti PRIVATE /GR-)
else()
    target_compile_options(sharp_core_value_no_rtti PRIVATE -fno-rtti)
endif()

# The verification workflow checks that this target is rejected by the compiler.
add_executable(sharp_unsupported_type_converter EXCLUDE_FROM_ALL tests/unsupported_type_converter.cpp)
target_compile_features(sharp_unsupported_type_converter PRIVATE cxx_std_17)
target_link_libraries(sharp_unsupported_type_converter PRIVATE rmlui_core)

file(WRITE "${CMAKE_BINARY_DIR}/include-path.txt" "${rmlui_SOURCE_DIR}/Include")
if(SHARP_RENDERERS)
    add_subdirectory(renderers)
endif()
if(SHARP_SDLGPU)
    add_subdirectory(sdlgpu)
endif()
if(SHARP_LUA)
    add_subdirectory(lua)
endif()
