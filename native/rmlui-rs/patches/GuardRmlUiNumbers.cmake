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

    # A glyph's advance and kerning are font-dependent. Widen the additions and
    # bound the subtotal after each glyph in both measurement and geometry generation.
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
    string(REPLACE "long long width = 0;" "long long line_width = 0;" geometry_setup "${width_setup}")
    string(REPLACE "int line_width = 0;" "${geometry_setup}" face "${face}")
    string(REPLACE "\t\t\tline_width += (int)text_shaping_context.letter_spacing;"
        "\t\t\tline_width = std::clamp<long long>(line_width + letter_spacing, INT_MIN, INT_MAX);" face "${face}")
    string(REPLACE "return Math::Max(line_width, 0);" "return int(std::clamp<long long>(line_width, 0, INT_MAX));" face "${face}")
    sharp_write_guarded_rmlui_source("${output_core}/FontEngineDefault/FontFaceHandleDefault.cpp" "${face}"
        "6b8e621906f150aea2fcc584a2fbeb05625b13eece0cb75cb6896ffddebe882e")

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

    # Clamp colour channels before narrowing. Leave the colour-space conversion
    # and shared colour-stop and shadow parsers in the pinned implementation.
    sharp_read_pinned_rmlui_source("${source_core}/PropertyParserColour.cpp"
        "ddf5a0e767889cb8c25a24d1c0aa648c20d10855f95dc20052f37fffe68d699e" colour)
    string(REPLACE "#include <cmath>" "#include <cmath>\n#include <cstdlib>\n#include <limits>" colour "${colour}")
    set(colour_helpers [=[// Preserve the native numeric prefix and float precision without relying on
// atof or a double-to-float conversion outside the finite float range.
static float ReadColourFloat(const char* text)
{
	const double value = std::strtod(text, nullptr);
	constexpr double limit = (std::numeric_limits<float>::max)();
	if (std::isnan(value))
		return std::numeric_limits<float>::quiet_NaN();
	if (value > limit)
		return std::numeric_limits<float>::infinity();
	if (value < -limit)
		return -std::numeric_limits<float>::infinity();
	return (float)value;
}

static bool StoreColourByte(byte& component, float scaled_value)
{
	if (std::isnan(scaled_value))
		return false;
	component = (byte)Math::Clamp(scaled_value, 0.0f, 255.0f);
	return true;
}

// Helper function for hsl->rgb conversion.]=])
    string(REPLACE "// Helper function for hsl->rgb conversion." "${colour_helpers}" colour "${colour}")
    set(rgb_before [=[		int component;

		// We're parsing a percentage value.
		if (values[i].size() > 0 && values[i][values[i].size() - 1] == '%')
			component = int((float)atof(values[i].substr(0, values[i].size() - 1).c_str()) * (255.0f / 100.0f));
		// We're parsing a 0 -> 255 integer value.
		else
			component = atoi(values[i].c_str());

		colour[i] = (byte)(Math::Clamp(component, 0, 255));]=])
    set(rgb_after [=[		// Preserve the native percentage scaling and integer-prefix syntax.
		if (!values[i].empty() && values[i].back() == '%')
		{
			const float scaled = ReadColourFloat(values[i].substr(0, values[i].size() - 1).c_str()) * (255.0f / 100.0f);
			if (!StoreColourByte(colour[i], scaled))
				return false;
		}
		else
		{
			const long component = std::strtol(values[i].c_str(), nullptr, 10);
			colour[i] = (byte)Math::Clamp(component, 0L, 255L);
		}]=])
    string(REPLACE "${rgb_before}" "${rgb_after}" colour "${colour}")
    string(REPLACE "(float)atof(" "ReadColourFloat(" colour "${colour}")
    foreach(channels vals lab_values oklab_values)
        string(REPLACE "		colour[i] = (byte)(Math::Clamp((int)(${channels}[i] * 255.0f), 0, 255));"
            "		if (!StoreColourByte(colour[i], ${channels}[i] * 255.0f))\n			return false;"
            colour "${colour}")
    endforeach()
    sharp_write_guarded_rmlui_source("${output_core}/PropertyParserColour.cpp" "${colour}"
        "c222307a981c9bab15d8fae718502b9b719379004fd1b25afd2ae3f047a307a1")
endfunction()

# Preserve the native float rounding while rejecting values that cannot be narrowed to int.
function(sharp_guard_rmlui_animation_iterations source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/PropertyParserAnimation.cpp"
        "e45e4be7cde8cf708f8bd479f42a64f73b7a600d788925f503a744e2021ff0bb" animation)
    string(REPLACE [=[#include "PropertyShorthandDefinition.h"]=] [=[#include "PropertyShorthandDefinition.h"
#include <cmath>
#include <limits>]=] animation "${animation}")
    string(REPLACE [=[							animation.num_iterations = Math::RoundToInteger(number);]=] [=[							// Validate the truncation of the same float bias used by RoundToInteger.
							const float biased = number > 0.0f ? number + 0.5f : number - 0.5f;
							const double rounded = std::trunc(double(biased));
							if (!(rounded >= double(std::numeric_limits<int>::min()) &&
								rounded <= double(std::numeric_limits<int>::max())))
								return false;
							animation.num_iterations = Math::RoundToInteger(number);]=] animation "${animation}")
    sharp_write_guarded_rmlui_source("${output_core}/PropertyParserAnimation.cpp" "${animation}"
        "bbfeb3823c28eb784bce256afaa65f14ef7d4f2d7c1d618edb6b2b3eba97638c")
endfunction()
