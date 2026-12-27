#pragma once

#include <RmlUi/Core/Factory.h>
#include <RmlUi/Core/StyleSheet.h>
#include <RmlUi/Core/StyleSheetContainer.h>

namespace sharp {
using SheetContainer = Rml::SharedPtr<Rml::StyleSheetContainer>;

RMLUICORE_API SheetContainer open_sheet(const Rml::String& path);
RMLUICORE_API SheetContainer parse_sheet(Rml::Stream& stream, int line);
RMLUICORE_API SheetContainer copy_sheet(const Rml::StyleSheetContainer& source);
RMLUICORE_API SheetContainer combine_sheets(const Rml::StyleSheetContainer& first, const Rml::StyleSheetContainer& second);
RMLUICORE_API void merge_sheets(Rml::StyleSheetContainer& first, const Rml::StyleSheetContainer& second);
RMLUICORE_API bool update_sheet(Rml::StyleSheetContainer& source, const Rml::Context& context);
RMLUICORE_API const Rml::StyleSheet* compiled_sheet(Rml::StyleSheetContainer& source);
RMLUICORE_API Rml::PropertyDictionary matching_properties(const Rml::StyleSheet& sheet, const Rml::Element& element);

#ifdef SHARP_STYLESHEET_IMPLEMENTATION
SheetContainer open_sheet(const Rml::String& path) {
    // Factory::InstanceStyleSheetFile does not check Open before passing the file to the parser.
    Rml::StreamFile stream;
    if (!stream.Open(path)) return {};
    return Rml::Factory::InstanceStyleSheetStream(&stream);
}

SheetContainer parse_sheet(Rml::Stream& stream, int line) {
    if (line == 1) return Rml::Factory::InstanceStyleSheetStream(&stream);
    auto result = Rml::MakeShared<Rml::StyleSheetContainer>();
    if (!result->LoadStyleSheetContainer(&stream, line)) return {};
    return result;
}

SheetContainer copy_sheet(const Rml::StyleSheetContainer& source) {
    // Match ElementDocument::ProcessHeader for a linked sheet. Each document
    // needs its own active media indices as viewport dimensions and themes change.
    return source.CombineStyleSheetContainer(Rml::StyleSheetContainer());
}

SheetContainer combine_sheets(const Rml::StyleSheetContainer& first, const Rml::StyleSheetContainer& second) {
    return first.CombineStyleSheetContainer(second);
}

void merge_sheets(Rml::StyleSheetContainer& first, const Rml::StyleSheetContainer& second) {
    if (&first == &second) first.MergeStyleSheetContainer(*copy_sheet(second));
    else first.MergeStyleSheetContainer(second);
}

bool update_sheet(Rml::StyleSheetContainer& source, const Rml::Context& context) {
    return source.UpdateCompiledStyleSheet(&context);
}

const Rml::StyleSheet* compiled_sheet(Rml::StyleSheetContainer& source) {
    return source.GetCompiledStyleSheet();
}

Rml::PropertyDictionary matching_properties(const Rml::StyleSheet& sheet, const Rml::Element& element) {
    auto definition = sheet.GetElementDefinition(&element);
    return definition ? definition->GetProperties() : Rml::PropertyDictionary{};
}
#endif
} // namespace sharp
