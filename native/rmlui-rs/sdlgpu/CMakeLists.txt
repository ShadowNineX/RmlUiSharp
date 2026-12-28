include(FetchContent)

set(SDL_SHARED ON CACHE BOOL "" FORCE)
set(SDL_STATIC OFF CACHE BOOL "" FORCE)
set(SDL_TESTS OFF CACHE BOOL "" FORCE)
set(SDL_TEST_LIBRARY OFF CACHE BOOL "" FORCE)
set(SDL_EXAMPLES OFF CACHE BOOL "" FORCE)
# SDL treats a missing optional X11 extension as a configuration error. Disable
# only extensions whose development package is unavailable on the build host.
if(UNIX AND NOT APPLE)
    find_package(PkgConfig QUIET)
    foreach(pair "XCURSOR;xcursor" "XDBE;xext" "XINPUT;xi" "XFIXES;xfixes" "XRANDR;xrandr" "XSCRNSAVER;xscrnsaver" "XSHAPE;xext" "XTEST;xtst")
        list(GET pair 0 option)
        list(GET pair 1 package)
        if(PKG_CONFIG_FOUND)
            pkg_check_modules(SDL_CHECK_${option} QUIET ${package})
        endif()
        if(NOT SDL_CHECK_${option}_FOUND)
            set(SDL_X11_${option} OFF CACHE BOOL "" FORCE)
        endif()
    endforeach()
endif()
FetchContent_Declare(sdl3
    URL https://codeload.github.com/libsdl-org/SDL/tar.gz/refs/tags/release-3.4.22
    URL_HASH SHA256=57f2e10625fcc9190e3393d1c28dc9162e86c72414c50fff679d3e3c3519c349)
FetchContent_MakeAvailable(sdl3)

set(SDLIMAGE_SAMPLES OFF CACHE BOOL "" FORCE)
set(SDLIMAGE_TESTS OFF CACHE BOOL "" FORCE)
set(SDLIMAGE_VENDORED OFF CACHE BOOL "" FORCE)
set(SDLIMAGE_BACKEND_STB ON CACHE BOOL "" FORCE)
set(SDLIMAGE_PNG_LIBPNG OFF CACHE BOOL "" FORCE)
foreach(format AVIF JXL TIF WEBP)
    set(SDLIMAGE_${format} OFF CACHE BOOL "" FORCE)
endforeach()
set(BUILD_SHARED_LIBS OFF)
FetchContent_Declare(sdl3_image
    URL https://codeload.github.com/libsdl-org/SDL_image/tar.gz/refs/tags/release-3.4.10
    URL_HASH SHA256=c7e91e0ab75b8f7dd47b55a269bc5991b13543df8af73adaed8d640dde315411)
FetchContent_MakeAvailable(sdl3_image)
set(BUILD_SHARED_LIBS ON)

include(prepare_sdlgpu.cmake)
set(sdlgpu_backend "${CMAKE_CURRENT_BINARY_DIR}/backend")
rmlui_prepare_sdlgpu("${rmlui_SOURCE_DIR}/Backends" "${sdlgpu_backend}")
file(GENERATE OUTPUT "${CMAKE_CURRENT_BINARY_DIR}/sdlgpu_entry.cpp" CONTENT "#include \"sdlgpu.hpp\"\n")
add_library(rmlui_sdlgpu SHARED
    "${CMAKE_CURRENT_BINARY_DIR}/sdlgpu_entry.cpp"
    "${sdlgpu_backend}/RmlUi_Renderer_SDL_GPU.cpp")
target_include_directories(rmlui_sdlgpu PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}" "${sdlgpu_backend}" "${rmlui_SOURCE_DIR}/Backends")
# The upstream backend relies on transitive C++ standard includes on MSVC.
target_precompile_headers(rmlui_sdlgpu PRIVATE <cstring> <algorithm>)
target_link_libraries(rmlui_sdlgpu PRIVATE rmlui_core SDL3::SDL3 SDL3_image::SDL3_image)
set_target_properties(rmlui_sdlgpu SDL3-shared PROPERTIES
    ARCHIVE_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib"
    LIBRARY_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib"
    RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib")
set_target_properties(SDL3-shared PROPERTIES NO_SONAME OFF INSTALL_NAME_DIR "@rpath")
set_property(TARGET SDL3-shared PROPERTY VERSION)
set_property(TARGET SDL3-shared PROPERTY SOVERSION)
add_dependencies(sharp_modules rmlui_sdlgpu)

# This hardware test runs only when explicitly built and launched.
add_executable(rmlui_sdlgpu_tests EXCLUDE_FROM_ALL tests/renderer_tests.cpp)
target_include_directories(rmlui_sdlgpu_tests PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}" "${sdlgpu_backend}")
target_link_libraries(rmlui_sdlgpu_tests PRIVATE rmlui_sdlgpu rmlui_core SDL3::SDL3)
set_target_properties(rmlui_sdlgpu_tests PROPERTIES RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_BINARY_DIR}/lib")
