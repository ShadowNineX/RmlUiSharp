cmake_minimum_required(VERSION 3.24)
project(RmlUiStagedUnitTests LANGUAGES CXX)

# Only the upstream shell and unit targets compile here. Core and Debugger come from the stage.
add_library(rmlui_core SHARED IMPORTED)
set_target_properties(rmlui_core PROPERTIES
    IMPORTED_LOCATION "${RMLUI_STAGE_NATIVE}/librmlui_engine.so"
    INTERFACE_INCLUDE_DIRECTORIES "${RMLUI_SOURCE_TREE}/Include"
    INTERFACE_COMPILE_DEFINITIONS RMLUI_NO_THIRDPARTY_CONTAINERS)
add_library(rmlui_debugger SHARED IMPORTED)
set_target_properties(rmlui_debugger PROPERTIES
    IMPORTED_LOCATION "${RMLUI_STAGE_NATIVE}/librmlui_debugger.so"
    INTERFACE_LINK_LIBRARIES rmlui_core)

add_library(SDL::SDL SHARED IMPORTED)
set_target_properties(SDL::SDL PROPERTIES
    IMPORTED_LOCATION "${RMLUI_STAGE_NATIVE}/libSDL3.so"
    INTERFACE_INCLUDE_DIRECTORIES "${RMLUI_SDL_INCLUDE}"
    INTERFACE_COMPILE_DEFINITIONS RMLUI_SDL_VERSION_MAJOR=3)
add_library(SDL_image::SDL_image STATIC IMPORTED)
set_target_properties(SDL_image::SDL_image PROPERTIES
    IMPORTED_LOCATION "${RMLUI_SDL_IMAGE_LIBRARY}"
    INTERFACE_INCLUDE_DIRECTORIES "${RMLUI_SDL_IMAGE_INCLUDE}"
    INTERFACE_LINK_LIBRARIES SDL::SDL)
set(RMLUI_BACKEND SDL_SDLrenderer)

# The upstream shell and test dependency modules resolve inputs from PROJECT_SOURCE_DIR.
set(PROJECT_SOURCE_DIR "${RMLUI_SOURCE_TREE}")
include("${RMLUI_SOURCE_TREE}/CMake/Utilities.cmake")
include("${RMLUI_SOURCE_TREE}/CMake/DependenciesForTests.cmake")
add_subdirectory("${RMLUI_SOURCE_TREE}/Backends" backends)
add_subdirectory("${RMLUI_SOURCE_TREE}/Samples/shell" shell)
add_subdirectory("${RMLUI_SOURCE_TREE}/Tests/Source/Common" common)
set(unit_sources "${RMLUI_SOURCE_TREE}/Tests/Source/UnitTests")
add_subdirectory("${unit_sources}" unit)

# Runtime filtering would leave these engine definitions linked into the staged runner.
foreach(source IN ITEMS DataExpression.cpp DataModel.cpp)
    set_source_files_properties("${unit_sources}/${source}"
        TARGET_DIRECTORY rmlui_unit_tests PROPERTIES HEADER_FILE_ONLY TRUE)
endforeach()
target_link_options(rmlui_unit_tests PRIVATE "-Wl,-Map,${CMAKE_BINARY_DIR}/rmlui-unit-tests.map")

# Run the two implementation-including tests separately. Replace only the stock
# DataModel include so the supplemental test exercises the producing build's guard.
file(STRINGS "${unit_sources}/DataModel.cpp" model_first_line LIMIT_COUNT 1)
set(expected_include "#include \"../../../Source/Core/DataModel.cpp\"")
if(NOT model_first_line STREQUAL expected_include)
    message(FATAL_ERROR "Unexpected upstream DataModel unit test include")
endif()
file(READ "${unit_sources}/DataModel.cpp" model_test)
string(LENGTH "${expected_include}" include_length)
string(SUBSTRING "${model_test}" ${include_length} -1 model_body)
file(CONFIGURE OUTPUT DataModel.cpp
    CONTENT "#include \"${RMLUI_GUARDED_DATA_MODEL}\"${model_body}" @ONLY)
file(CONFIGURE OUTPUT internal-main.cpp
    CONTENT "#define DOCTEST_CONFIG_IMPLEMENT_WITH_MAIN\n#include <doctest.h>\n")
add_executable(rmlui_internal_unit_tests
    "${CMAKE_BINARY_DIR}/internal-main.cpp"
    "${CMAKE_BINARY_DIR}/DataModel.cpp"
    "${unit_sources}/DataExpression.cpp")
set_common_target_options(rmlui_internal_unit_tests)
target_include_directories(rmlui_internal_unit_tests PRIVATE
    "${RMLUI_SOURCE_TREE}/Source/Core" "${RMLUI_BRIDGE_INCLUDE}")
target_link_libraries(rmlui_internal_unit_tests PRIVATE rmlui_core doctest::doctest)

set_target_properties(rmlui_unit_tests rmlui_internal_unit_tests PROPERTIES
    BUILD_RPATH "${RMLUI_STAGE_NATIVE}"
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/bin")
