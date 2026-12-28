# Read the checksum-pinned source without modifying FetchContent or source overrides.
function(sharp_read_pinned_rmlui_source file expected output)
    file(READ "${file}" source)
    string(REPLACE "\r\n" "\n" source "${source}")
    string(SHA256 actual "${source}")
    if(NOT actual STREQUAL expected)
        message(FATAL_ERROR "Unexpected RmlUi 6.3 source checksum for ${file}: ${actual}")
    endif()
    set(${output} "${source}" PARENT_SCOPE)
endfunction()

function(sharp_write_guarded_rmlui_source file source expected)
    string(SHA256 actual "${source}")
    if(NOT actual STREQUAL expected)
        message(FATAL_ERROR "The RmlUi 6.3 numeric guard produced unexpected output for ${file}: ${actual}")
    endif()
    if(EXISTS "${file}")
        # CMake may write CRLF on Windows. Compare the normalized source used for checksums.
        file(READ "${file}" existing)
        string(REPLACE "\r\n" "\n" existing "${existing}")
        if(existing STREQUAL source)
            return()
        endif()
    endif()
    file(WRITE "${file}" "${source}")
endfunction()

function(sharp_guard_rmlui_numbers source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/PropertyParserNumber.cpp"
        "adf810eb3664729b032c5cf21910dbf730e06fa72b10a507e9f1cbdf739e4c56" parser)
    sharp_read_pinned_rmlui_source("${source_core}/ElementEffects.cpp"
        "5d30fe6cdddc268eee82376a3c5fcd5a0d13bfcad4751f5c1e357e696fe8d597" effects)

    string(REPLACE "#include <stdlib.h>" "#include <cmath>\n#include <stdlib.h>" parser "${parser}")
    string(REPLACE "if (str_number.c_str() == str_end)"
        "if (str_number.c_str() == str_end || !std::isfinite(float_value))"
        parser "${parser}")

    string(REPLACE "#include \"ElementStyle.h\""
        "#include \"ElementStyle.h\"\n#include <algorithm>\n#include <cmath>"
        effects "${effects}")
    set(scissor_helper [=[static Rectanglei MakeFilterScissor(const Rectanglef& region, Vector2i viewport)
{
	if (std::isnan(region.Left()) || std::isnan(region.Top()) || std::isnan(region.Right()) || std::isnan(region.Bottom()))
		return Rectanglei::FromSize(Vector2i(0));
	if (!region.Valid())
		return Rectanglei::MakeInvalid();

	// The viewport limits are exact as doubles even when an int rounds up as a float.
	const auto coordinate = [](float value, int limit) {
		return int(std::clamp(double(value), 0.0, double(std::max(limit, 0))));
	};
	return Rectanglei::FromCorners({coordinate(region.Left(), viewport.x), coordinate(region.Top(), viewport.y)},
		{coordinate(region.Right(), viewport.x), coordinate(region.Bottom(), viewport.y)});
}

]=])
    string(REPLACE "void ElementEffects::RenderEffects(RenderStage render_stage)"
        "${scissor_helper}void ElementEffects::RenderEffects(RenderStage render_stage)"
        effects "${effects}")
    string(REPLACE "Rectanglei(filter_region)" "MakeFilterScissor(filter_region, render_manager->GetViewport())"
        effects "${effects}")

    sharp_write_guarded_rmlui_source("${output_core}/PropertyParserNumber.cpp" "${parser}"
        "0852141711c8b8e39d6038fb9183d766d3ed148db85a1784efb3bde9237552f4")
    sharp_write_guarded_rmlui_source("${output_core}/ElementEffects.cpp" "${effects}"
        "92f0787aff032fc9a235dc3e2ec8c1d01b435da7ca1f9b2a11c115c57b5fa454")
endfunction()
