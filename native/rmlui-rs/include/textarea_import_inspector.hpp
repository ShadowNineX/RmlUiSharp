#pragma once

#include <RmlUi/Core/Elements/ElementFormControlTextArea.h>
#include <Core/Elements/WidgetTextInputMultiLine.h>

namespace Rml {

class SharpTextareaImportInspector {
public:
    static bool has_composition(const ElementFormControlTextArea& textarea) {
        const auto& widget = *textarea.widget;
        return widget.ime_composition_end_index > widget.ime_composition_begin_index;
    }
};

} // namespace Rml
