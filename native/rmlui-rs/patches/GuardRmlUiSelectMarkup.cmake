# Keep the selected display and its aliases until the option serializes successfully.
function(sharp_guard_rmlui_select_markup source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/Elements/WidgetDropDown.cpp"
        "9fdcf21e89e62e3915e343d79ae4c1e3b4058d065ae174ef6497c2e4abfb70c4" source)
    string(REPLACE "#include \"WidgetDropDown.h\"" "#include \"WidgetDropDown.h\"\n#include \"inner_markup_core.hpp\""
        source "${source}")
    string(REPLACE [=[			option->GetInnerRML(value_rml);]=]
        [=[			if (!sharp::try_read_inner_markup(*option, value_rml))
				return;]=] source "${source}")
    sharp_write_guarded_rmlui_source("${output_core}/Elements/WidgetDropDown.cpp" "${source}"
        "1a92eedefc8ae870949d9662485e684779c6dcf03e0602458d8f82282f723f3e")
endfunction()
