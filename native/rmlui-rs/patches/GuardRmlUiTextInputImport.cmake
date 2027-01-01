set(sharp_rmlui_text_input_import_headers
    "Include/RmlUi/Core/Elements/ElementFormControlInput.h"
    "Source/Core/Elements/InputTypeText.h")

function(sharp_stage_rmlui_text_input_import original staged)
    list(GET sharp_rmlui_text_input_import_headers 0 control_header)
    list(GET sharp_rmlui_text_input_import_headers 1 type_header)
    sharp_stage_rmlui_textarea_import_header("${original}" "${staged}" "${control_header}"
        "082232282ad349326ace31682a8c789b3c23cca8056eb6f8208e434baf2a9f9f"
        "3354bee943711a5e917ab868a547696ac0f171b7d23b6ba290a0e4e729076aa2")
    sharp_stage_rmlui_textarea_import_header("${original}" "${staged}" "${type_header}"
        "65090d799ee882a89a8d137a674f031a8e18d407118d683de69967f0e2ae63b0"
        "cce3834a2df2019ff428edd085a64f91e134a61c55a2e077f39ad010973b37ce")
endfunction()
