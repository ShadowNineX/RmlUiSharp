function(sharp_guard_rmlui_data_transforms source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/DataTypeRegister.cpp"
        "02c663f37bed7630c72b960604999d604c5fcf1a91c6184c53bf988590c61f80" transforms)

    set(variant_include [=[#include "../../Include/RmlUi/Core/Variant.h"]=])
    string(REPLACE "${variant_include}"
        "${variant_include}\n#include <cmath>\n#include <cstdlib>"
        transforms "${transforms}")
    set(number_helper [=[
// Validate the full numeric string before the built-in transform can narrow or format it.
static bool TryReadTransformNumber(const Variant& argument, double& value)
{
	if (argument.GetType() == Variant::STRING)
	{
		const String& text = argument.GetReference<String>();
		char* end = nullptr;
		value = std::strtod(text.c_str(), &end);
		if (end == text.c_str())
			return false;
		const char* limit = text.c_str() + text.size();
		while (end != limit && (*end == ' ' || *end == '\t' || *end == '\r' || *end == '\n' || *end == '\f' || *end == '\v'))
			++end;
		if (end != limit)
			return false;
	}
	else if (!argument.GetInto(value))
		return false;
	return std::isfinite(value);
}

]=])
    string(REPLACE "DataTypeRegister::DataTypeRegister()"
        "${number_helper}DataTypeRegister::DataTypeRegister()" transforms "${transforms}")
    string(REPLACE "int precision = 0;\n\t\tif (!arguments[1].GetInto(precision) || precision < 0 || precision > 32)"
        "double precision_number = 0;\n\t\tif (!TryReadTransformNumber(arguments[1], precision_number) || precision_number < 0 ||\n\t\t\tprecision_number > 32 || std::trunc(precision_number) != precision_number)"
        transforms "${transforms}")
    string(REPLACE "bool remove_trailing_zeros = false;"
        "const int precision = static_cast<int>(precision_number);\n\t\tbool remove_trailing_zeros = false;"
        transforms "${transforms}")
    string(REPLACE "if (!arguments[0].GetInto(value))\n\t\t\treturn {};\n\n\t\tString format_specifier"
        "if (!TryReadTransformNumber(arguments[0], value))\n\t\t\treturn {};\n\n\t\tString format_specifier"
        transforms "${transforms}")
    string(REPLACE "if (!arguments[0].GetInto(value))\n\t\t\treturn {};\n\t\treturn Variant(Math::Round(value));"
        "if (!TryReadTransformNumber(arguments[0], value))\n\t\t\treturn {};\n\t\treturn Variant(Math::Round(value));"
        transforms "${transforms}")

    sharp_write_guarded_rmlui_source("${output_core}/DataTypeRegister.cpp" "${transforms}"
        "ce4b8989f481031176c746e67477c2ff36c80c0ac8fbd8f7f20712a1a28d1543")
endfunction()
