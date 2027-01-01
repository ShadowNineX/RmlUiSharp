set(sharp_rmlui_textarea_import_headers
    "Include/RmlUi/Core/Elements/ElementFormControlTextArea.h"
    "Source/Core/Elements/WidgetTextInput.h")

function(sharp_stage_rmlui_textarea_import_header original staged header expected_input expected_output)
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${original}/${header}")
    sharp_read_pinned_rmlui_source("${original}/${header}" "${expected_input}" source)
    string(REPLACE "private:\n" "private:\n\tfriend class SharpTextareaImportInspector;\n" source "${source}")
    if(header STREQUAL "Source/Core/Elements/WidgetTextInput.h")
        string(REPLACE "\tvoid GetCompositionRange(int& range_start, int& range_end) const;"
            "\tvoid GetCompositionRange(int& range_start, int& range_end) const;\n\tvoid CommitComposition(StringView composition);"
            source "${source}")
    endif()
    sharp_write_guarded_rmlui_source("${staged}/${header}" "${source}" "${expected_output}")
endfunction()

function(sharp_stage_rmlui_textarea_import original staged)
    list(GET sharp_rmlui_textarea_import_headers 0 textarea_header)
    list(GET sharp_rmlui_textarea_import_headers 1 widget_header)
    sharp_stage_rmlui_textarea_import_header("${original}" "${staged}" "${textarea_header}"
        "f7f5fe96bb34d5ed64f1a9961cbb8229bad7945cfb6113eb3684b52e8eab0ce5"
        "14d76fa1e9db03b7f7b4dbf7d917fd28cda368370dbad4ac8302258bc75585d1")
    sharp_stage_rmlui_textarea_import_header("${original}" "${staged}" "${widget_header}"
        "f16397a58c2b4f23147e7c01fa49d246a1d01ce51a128c9cb322577e368089ba"
        "3dd41007c53fff56e4c74b4078b971489d62d125154fa1e567c8e7e61a030fd2")
endfunction()
