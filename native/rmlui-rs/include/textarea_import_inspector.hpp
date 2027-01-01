#pragma once

#include <RmlUi/Core/ElementText.h>
#include <RmlUi/Core/Elements/ElementFormControlInput.h>
#include <RmlUi/Core/Elements/ElementFormControlTextArea.h>
#include <Core/Elements/InputTypeText.h>
#include <Core/Elements/WidgetTextInputMultiLine.h>
#include <stdexcept>

namespace Rml {

class SharpTextareaImportInspector {
public:
    static bool has_composition(const ElementFormControlTextArea& textarea) {
        const auto& widget = *textarea.widget;
        return widget.ime_composition_end_index > widget.ime_composition_begin_index;
    }

    static String snapshot_plain_input(const ElementFormControlInput& input) {
        // The pinned control sets its cached type name to "text" only for a visible InputTypeText.
        if (!input.type || input.type_name != "text")
            throw std::invalid_argument("Import requires an initialized native plain-text input.");
        const auto& type = static_cast<const InputTypeText&>(*input.type);
        const auto& widget = *type.widget;
        const int children = input.GetNumChildren(true);
        // Verify the live children by identity before reading the widget's display text.
        if (input.GetNumChildren() != 0 || children != 3 ||
            input.GetChild(0) != widget.text_element || input.GetChild(1) != widget.selected_text_element ||
            input.GetChild(2) != widget.selection_element)
            throw std::invalid_argument("Import requires a plain-text input with only its native editor children.");
        if (widget.ime_composition_begin_index != 0 || widget.ime_composition_end_index != 0)
            throw std::invalid_argument("Import cannot restore plain-text input composition state.");
        if (widget.absolute_cursor_index != 0 || widget.selection_anchor_index != 0 ||
            widget.selection_begin_index != 0 || widget.selection_length != 0 || widget.cancel_next_drag ||
            widget.cursor_visible || widget.keyboard_showed)
            throw std::invalid_argument("Import requires a plain-text input with default caret and selection.");
        if (type.size != input.GetAttribute("size", 20) || widget.max_length != input.GetAttribute("maxlength", -1))
            throw std::invalid_argument("Import cannot restore plain-text input settings that differ from its attributes.");

        auto value = input.GetValue();
        const auto placeholder = input.GetAttribute<String>("placeholder", "");
        const bool shows_placeholder = value.empty() && !placeholder.empty();
        if (shows_placeholder != input.IsPseudoClassSet("placeholder-shown") ||
            widget.text_element->GetText() != (shows_placeholder ? placeholder : value))
            throw std::invalid_argument("Import cannot restore a plain-text input display that differs from its attributes.");
        return value;
    }
};

} // namespace Rml
