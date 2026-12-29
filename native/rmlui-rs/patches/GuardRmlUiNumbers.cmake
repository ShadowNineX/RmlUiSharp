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
        message(FATAL_ERROR "The RmlUi 6.3 source guard produced unexpected output for ${file}: ${actual}")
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

    # A glyph's advance and kerning are font-dependent. Widen all three additions in
    # GetStringWidth and bound the subtotal after each glyph, even for long runs.
    sharp_read_pinned_rmlui_source("${source_core}/FontEngineDefault/FontFaceHandleDefault.cpp"
        "ba935cc21d8484d7c2a67057bdef89e13562b970b639fedf995d6cde7b55c332" face)
    string(REPLACE "#include <numeric>" "#include <climits>\n#include <cmath>\n#include <numeric>" face "${face}")
    set(width_setup [=[const double spacing = text_shaping_context.letter_spacing;
	const int letter_spacing = std::isfinite(spacing) ? int(std::clamp(spacing, double(INT_MIN), double(INT_MAX))) : 0;
	long long width = 0;]=])
    string(REPLACE "int width = 0;" "${width_setup}" face "${face}")
    string(REPLACE "\t\twidth += (int)text_shaping_context.letter_spacing;"
        "\t\twidth = std::clamp<long long>(width + letter_spacing, INT_MIN, INT_MAX);" face "${face}")
    string(REPLACE "return Math::Max(width, 0);" "return int(std::clamp<long long>(width, 0, INT_MAX));" face "${face}")
    sharp_write_guarded_rmlui_source("${output_core}/FontEngineDefault/FontFaceHandleDefault.cpp" "${face}"
        "fe0e07e01a03c5edbba49b9e0d724e4ff3a5e44bd0a41c68d0b7d7c00b8180f3")

    # RCSS source metadata and diagnostics use signed int line numbers. Keep
    # parsing beyond INT_MAX while retaining the last representable line.
    sharp_read_pinned_rmlui_source("${source_core}/StyleSheetParser.cpp"
        "c047b32e50566db6c98a2562c46a44e8e8765567e6fdf204f436b0a96610ae78" sheet)
    string(REPLACE "#include <algorithm>" "#include <algorithm>\n#include <climits>" sheet "${sheet}")
    set(line_increment [=[if (parse_buffer[parse_buffer_pos] == '\n')
				line_number++;]=])
    set(guarded_line_increment [=[if (parse_buffer[parse_buffer_pos] == '\n')
			{
				if (line_number < INT_MAX)
					line_number++;
			}]=])
    string(REPLACE "${line_increment}" "${guarded_line_increment}" sheet "${sheet}")
    sharp_write_guarded_rmlui_source("${output_core}/StyleSheetParser.cpp" "${sheet}"
        "e4bc2e36273819913bbb1753c97305e636fedc6494e12d52e5fea2fb4c755774")
endfunction()
