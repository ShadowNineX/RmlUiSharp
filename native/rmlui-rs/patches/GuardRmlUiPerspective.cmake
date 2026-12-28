# Use the pinned-source helpers in GuardRmlUiNumbers.cmake.
function(sharp_guard_rmlui_perspective source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/TransformUtilities.cpp"
        "ab90059611078473f9100175d8f59a0bcb10b2c81ce42db543458c9241b9d62b" transform)
    string(REPLACE "#include \"TransformUtilities.h\"" "#include \"TransformUtilities.h\"\n#include <cmath>\n#include <limits>"
        transform "${transform}")
    set(transform_before [=[	void operator()(const Transforms::Perspective& p) { m = Matrix4f::Perspective(ResolveLength(p.values[0], e)); }]=])
    set(transform_guarded [=[	void operator()(const Transforms::Perspective& p)
	{
		const float distance = ResolveLength(p.values[0], e);
		constexpr double max_coefficient = (std::numeric_limits<float>::max)();
		const bool valid = std::isfinite(distance) && std::abs(double(distance)) * max_coefficient >= 1.0;
		m = valid ? Matrix4f::Perspective(distance) : Matrix4f::Identity();
	}]=])
    string(REPLACE "${transform_before}" "${transform_guarded}" transform "${transform}")
    sharp_write_guarded_rmlui_source("${output_core}/TransformUtilities.cpp" "${transform}"
        "7d5a51aa63b2e465ea6b6fdf744aa84ecc3c3fdc78b6c67a6a56070f2625f50b")

    sharp_read_pinned_rmlui_source("${source_core}/Element.cpp"
        "bfd84b10bd476d926cfe741ef984998ae3f1f910ea099c834aecb0fa05798f65" element)
    string(REPLACE "#include <cmath>" "#include <cmath>\n#include <limits>"
        element "${element}")
    set(element_before [=[			else
				vanish.y = pos.y + computed.perspective_origin_y().value;
		}]=])
    set(element_guarded [=[			else
				vanish.y = pos.y + computed.perspective_origin_y().value;

			// Check the projection coefficients before dividing in float.
			const double limit = double(distance) * (std::numeric_limits<float>::max)();
			have_perspective = std::isfinite(distance) && limit >= 1.0 &&
				std::abs(double(vanish.x)) <= limit && std::abs(double(vanish.y)) <= limit;
		}]=])
    string(REPLACE "${element_before}" "${element_guarded}" element "${element}")
    string(REPLACE "\t\t\thave_perspective = true;\n" "" element "${element}")
    sharp_write_guarded_rmlui_source("${output_core}/Element.cpp" "${element}"
        "451a679c4ce2ca7551fdccba8bd959a0eeabfcbb43e83192e0614b9cd8dcd028")
endfunction()
