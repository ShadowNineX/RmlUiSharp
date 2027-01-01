set(sharp_rmlui_floating_integer_converter Include/RmlUi/Core/TypeConverter.inl)

function(sharp_stage_rmlui_floating_integer_conversion original staged)
    set(header "${sharp_rmlui_floating_integer_converter}")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${original}/${header}")
    sharp_read_pinned_rmlui_source("${original}/${header}"
        "f7f1047095dd2a5688f0f286a6d281ea6bbc4e22fa8253304a3c7dd94250a131" source)

    string(PREPEND source "#include <cmath>\n#include <limits>\n\n")
    string(REPLACE [[BASIC_CONVERTER_BOOL(float, bool);]] [=[namespace Detail {

template <typename Source, typename Destination>
struct CheckedFloatToInteger {
	static bool Convert(const Source& src, Destination& dest)
	{
		const Source truncated = std::trunc(src);
		// The first out-of-range positive integer is exactly representable even when max() is rounded.
		const Source upper = std::ldexp(Source(1), std::numeric_limits<Destination>::digits);
		const Source lower = std::numeric_limits<Destination>::is_signed ? -upper : Source(0);
		if (!(truncated >= lower && truncated < upper))
			return false;

		dest = static_cast<Destination>(truncated);
		return true;
	}
};

} // namespace Detail

BASIC_CONVERTER_BOOL(float, bool);]=] source "${source}")
    string(REGEX REPLACE
        "BASIC_CONVERTER\\((float|double), ((unsigned )?(int|long long|long))\\);"
        [=[template <>
class TypeConverter<\1, \2> {
public:
	static bool Convert(const \1& src, \2& dest)
	{
		return Detail::CheckedFloatToInteger<\1, \2>::Convert(src, dest);
	}
};]=]
        source "${source}")

    sharp_write_guarded_rmlui_source("${staged}/${header}" "${source}"
        "550034f4ba86b9100ce64ac285ff450f3d30ddd7d8c4872d6691d879d5bb1e77")
endfunction()
