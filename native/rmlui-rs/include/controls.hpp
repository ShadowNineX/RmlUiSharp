#pragma once
#include <RmlUi/Core/Elements/ElementForm.h>
#include <RmlUi/Core/Elements/ElementFormControl.h>
#include <RmlUi/Core/Elements/ElementFormControlInput.h>
#include <RmlUi/Core/Elements/ElementFormControlSelect.h>
#include <RmlUi/Core/Elements/ElementFormControlTextArea.h>
#include <RmlUi/Core/Elements/ElementProgress.h>
#include <RmlUi/Core/Elements/ElementTabSet.h>
#include <RmlUi/Core/Event.h>

namespace sharp {

template <typename T> inline T& control_as(Engine& engine, int64_t id) {
    auto* result = dynamic_cast<T*>(&engine.element_for_controls(id));
    if (!result) throw std::runtime_error("This operation is not supported by this element type.");
    return *result;
}
inline int32_t control_int(Engine& engine, int64_t id, int32_t op) {
    switch (op) {
    case 0: return control_as<Rml::ElementFormControl>(engine, id).IsDisabled();
    case 1: return control_as<Rml::ElementFormControl>(engine, id).IsSubmitted();
    case 2: return control_as<Rml::ElementFormControlSelect>(engine, id).GetNumOptions();
    case 3: return control_as<Rml::ElementFormControlSelect>(engine, id).GetSelection();
    case 4: return control_as<Rml::ElementFormControlSelect>(engine, id).IsSelectBoxVisible();
    case 5: return control_as<Rml::ElementFormControlTextArea>(engine, id).GetNumColumns();
    case 6: return control_as<Rml::ElementFormControlTextArea>(engine, id).GetNumRows();
    case 7: return control_as<Rml::ElementFormControlTextArea>(engine, id).GetMaxLength();
    case 8: return control_as<Rml::ElementFormControlTextArea>(engine, id).GetWordWrap();
    case 9: return control_as<Rml::ElementTabSet>(engine, id).GetNumTabs();
    case 10: return control_as<Rml::ElementTabSet>(engine, id).GetActiveTab();
    default: throw std::runtime_error("Unknown control operation.");
    }
}
inline float control_float(Engine& engine, int64_t id, int32_t op) {
    auto& progress = control_as<Rml::ElementProgress>(engine, id);
    if (op == 0) return progress.GetValue();
    if (op == 1) return progress.GetMax();
    throw std::runtime_error("Unknown progress operation.");
}
inline rust::String control_name(Engine& engine, int64_t id) { return control_as<Rml::ElementFormControl>(engine, id).GetName(); }
inline rust::String control_selection(Engine& engine, int64_t id, int32_t& start, int32_t& end) {
    auto& el = engine.element_for_controls(id);
    Rml::String text;
    start = end = 0;
    if (auto* input = dynamic_cast<Rml::ElementFormControlInput*>(&el)) input->GetSelection(&start, &end, &text);
    else if (auto* area = dynamic_cast<Rml::ElementFormControlTextArea*>(&el)) area->GetSelection(&start, &end, &text);
    else throw std::runtime_error("Text selection requires an input or textarea.");
    return text;
}
inline int64_t control_option(Engine& engine, int64_t id, int32_t index) {
    auto& select = control_as<Rml::ElementFormControlSelect>(engine, id);
    auto* option = select.GetOption(index);
    if (option && option->GetOwnerDocument() != select.GetOwnerDocument()) throw std::runtime_error("Option belongs to another document.");
    return engine.remember_control(option);
}
inline int32_t control_add_option(Engine& engine, int64_t id, rust::Str rml, rust::Str value, int32_t before, bool selectable) {
    return control_as<Rml::ElementFormControlSelect>(engine, id).Add(str(rml), str(value), before, selectable);
}
inline int32_t control_add_option_element(Engine& engine, int64_t id, int64_t element, int32_t before) {
    auto& select = control_as<Rml::ElementFormControlSelect>(engine, id);
    return select.Add(engine.take_control_child(element, select), before);
}
inline void control_set_tab_element(Engine& engine, int64_t id, int32_t index, int64_t element, bool panel) {
    auto& tabs = control_as<Rml::ElementTabSet>(engine, id);
    auto child = engine.take_control_child(element, tabs);
    if (panel) tabs.SetPanel(index, std::move(child));
    else tabs.SetTab(index, std::move(child));
}
inline void control_process_tab_click(Engine& engine, int64_t id, int64_t target) {
    auto& tabs = control_as<Rml::ElementTabSet>(engine, id);
    auto& clicked = engine.element_for_controls(target);
    auto* ancestor = &clicked;
    while (ancestor && ancestor != &tabs)
        ancestor = ancestor->GetParentNode();
    if (!ancestor) throw std::runtime_error("The click target must belong to this tab set.");

    // The event only lives for the default action and never enters the dispatcher.
    Rml::Event event(&clicked, Rml::EventId::Click, "click", {}, true);
    event.SetCurrentElement(&tabs);
    event.SetPhase(&clicked == &tabs ? Rml::EventPhase::Target : Rml::EventPhase::Bubble);
    tabs.ProcessDefaultAction(event);
}
inline void control_set_float(Engine& engine, int64_t id, int32_t op, float value) {
    auto& progress = control_as<Rml::ElementProgress>(engine, id);
    if (op == 0) progress.SetValue(value);
    else if (op == 1) progress.SetMax(value);
    else throw std::runtime_error("Unknown progress operation.");
}
inline void control_set(Engine& engine, int64_t id, int32_t op, int32_t a, int32_t b, rust::Str text, rust::Str extra) {
    switch (op) {
    case 0: control_as<Rml::ElementFormControl>(engine, id).SetName(str(text)); break;
    case 1: control_as<Rml::ElementFormControl>(engine, id).SetDisabled(a != 0); break;
    case 2: control_as<Rml::ElementForm>(engine, id).Submit(str(text), str(extra)); break;
    case 3: case 4: case 5: {
        auto& el = engine.element_for_controls(id);
        if (auto* input = dynamic_cast<Rml::ElementFormControlInput*>(&el)) {
            if (op == 3) input->Select(); else if (op == 4) input->SetSelectionRange(a, b); else input->SetCompositionRange(a, b);
        } else if (auto* area = dynamic_cast<Rml::ElementFormControlTextArea*>(&el)) {
            if (op == 3) area->Select(); else if (op == 4) area->SetSelectionRange(a, b); else area->SetCompositionRange(a, b);
        } else throw std::runtime_error("Text selection requires an input or textarea.");
        break;
    }
    case 6: control_as<Rml::ElementFormControlSelect>(engine, id).SetSelection(a); break;
    case 7: control_as<Rml::ElementFormControlSelect>(engine, id).Remove(a); break;
    case 8: control_as<Rml::ElementFormControlSelect>(engine, id).RemoveAll(); break;
    case 9: if (a) control_as<Rml::ElementFormControlSelect>(engine, id).ShowSelectBox(); else control_as<Rml::ElementFormControlSelect>(engine, id).HideSelectBox(); break;
    case 10: control_as<Rml::ElementFormControlSelect>(engine, id).CancelSelectBox(); break;
    case 11: control_as<Rml::ElementFormControlTextArea>(engine, id).SetNumColumns(a); break;
    case 12: control_as<Rml::ElementFormControlTextArea>(engine, id).SetNumRows(a); break;
    case 13: control_as<Rml::ElementFormControlTextArea>(engine, id).SetMaxLength(a); break;
    case 14: control_as<Rml::ElementFormControlTextArea>(engine, id).SetWordWrap(a != 0); break;
    case 15: control_as<Rml::ElementTabSet>(engine, id).SetTab(a, str(text)); break;
    case 16: control_as<Rml::ElementTabSet>(engine, id).SetPanel(a, str(text)); break;
    case 17: control_as<Rml::ElementTabSet>(engine, id).RemoveTab(a); break;
    case 18: control_as<Rml::ElementTabSet>(engine, id).SetActiveTab(a); break;
    default: throw std::runtime_error("Unknown control operation.");
    }
}
} // namespace sharp
