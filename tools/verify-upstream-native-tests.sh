#!/usr/bin/env bash
set -euo pipefail

if (( $# != 3 )); then
    printf 'Usage: %s <Cargo native CMake build> <Linux x64 staged native directory> <reports directory>\n' "$0" >&2
    exit 2
fi

tools_dir=$(realpath -e "$(dirname "$0")")
native_build=$(realpath -e "$1")
stage=$(realpath -e "$2")
mkdir -p "$3"
reports=$(realpath -e "$3")
build="$reports/build"
cache="$native_build/CMakeCache.txt"

fail() { printf '%s\n' "$*" >&2; exit 1; }

cache_value() {
    local value
    value=$(sed -n "s/^$1:[^=]*=//p" "$cache")
    [[ -n "$value" ]] || fail "No $1 in producing CMake cache"
    printf '%s\n' "$value"
}

upstream=$(realpath -e "$native_build/sharp-rmlui-source")
include_stamp=$(<"$native_build/include-path.txt")
[[ "$(realpath -e "$include_stamp")" == "$upstream/Include" ]] || fail "Unexpected producing RmlUi include directory"
sdl_source=$(cache_value SDL3_SOURCE_DIR)
sdl_image_source=$(cache_value SDL3_image_SOURCE_DIR)
sdl_image_archive=$(realpath -e "$(cache_value SDL3_image_BINARY_DIR)/libSDL3_image.a")
[[ "$sdl_image_archive" == "$native_build/"* ]] || fail "SDL_image archive is outside the producing native build"
guarded_model=$(realpath -e "$native_build/guarded-rmlui/Source/Core/DataModel.cpp")
[[ "$guarded_model" == "$native_build/"* ]] || fail "Guarded DataModel.cpp is outside the producing native build"
bridge_include="$(cache_value CMAKE_HOME_DIRECTORY)/include"

libraries=(librmlui_engine.so librmlui_debugger.so libSDL3.so)
inputs=("$sdl_image_archive" "$guarded_model")
for name in "${libraries[@]}"; do
    [[ "$(realpath -e "$stage/$name")" == "$stage/$name" ]] || fail "Unexpected staged library path for $name"
    [[ "$(realpath -e "$native_build/lib/$name")" == "$native_build/lib/"* ]] || fail "$name resolved outside the producing native build"
    cmp -s "$native_build/lib/$name" "$stage/$name" || fail "$name differs from the producing native build"
    inputs+=("$native_build/lib/$name" "$stage/$name")
done
sha256sum "${inputs[@]}" > "$reports/input-sha256.txt"

unset LD_PRELOAD LD_AUDIT RMLUI_TESTS_USE_SHELL
export LD_LIBRARY_PATH="$stage"
cmake -S "$tools_dir/upstream-native-tests" -B "$build" -DCMAKE_BUILD_TYPE=Release \
    -DCMAKE_CXX_COMPILER="$(cache_value CMAKE_CXX_COMPILER)" \
    -DRMLUI_SOURCE_TREE="$upstream" -DRMLUI_STAGE_NATIVE="$stage" \
    -DRMLUI_SDL_INCLUDE="$sdl_source/include" -DRMLUI_SDL_IMAGE_INCLUDE="$sdl_image_source/include" \
    -DRMLUI_SDL_IMAGE_LIBRARY="$sdl_image_archive" -DRMLUI_GUARDED_DATA_MODEL="$guarded_model" \
    -DRMLUI_BRIDGE_INCLUDE="$bridge_include"
cmake --build "$build" --target rmlui_unit_tests rmlui_internal_unit_tests --parallel 2

runner="$build/bin/rmlui_unit_tests"
readelf -d "$runner" > "$reports/staged-dynamic.txt"
ldd -r "$runner" > "$reports/staged-loader.txt" 2>&1
for name in "${libraries[@]}"; do
    grep -Fq "Shared library: [$name]" "$reports/staged-dynamic.txt" || fail "$name is missing from ELF dependencies"
    grep -Fq "$name => $stage/$name (" "$reports/staged-loader.txt" || fail "Unexpected runtime owner for $name"
done
if grep -Eq 'not found|undefined symbol' "$reports/staged-loader.txt"; then
    fail "The staged runner has unresolved dependencies"
fi
map="$build/rmlui-unit-tests.map"
grep -F "$sdl_image_archive" "$map" > "$reports/staged-sdl-image-link.txt" ||
    fail "The staged runner did not link the producing SDL_image archive"
if grep -Eq '/(DataExpression|DataModel)\.cpp\.o([ )]|$)' "$map"; then
    fail "The staged runner contains an engine implementation test object"
fi

cd "$upstream/Samples"
run_suite() {
    local name=$1 executable=$2 expected_cases=$3
    local status=0
    "$executable" --no-colors > "$reports/$name.log" 2>&1 || status=1
    tail -n 4 "$reports/$name.log"
    "$executable" --reporters=junit --out="$reports/$name.xml" || status=1
    test -s "$reports/$name.xml" || status=1
    grep -Eq "test cases: +$expected_cases \| +$expected_cases passed \| +0 failed \| +0 skipped" \
        "$reports/$name.log" || status=1
    return "$status"
}

status=0
run_suite staged "$runner" 144 || status=1
run_suite internal "$build/bin/rmlui_internal_unit_tests" 2 || status=1
sha256sum -c "$reports/input-sha256.txt"
exit "$status"
