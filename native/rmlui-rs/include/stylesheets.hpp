#pragma once

#include "resource_url.hpp"
#include "stylesheet_core.hpp"
#include "style_specification.hpp"
#include <RmlUi/Core/StreamMemory.h>

namespace sharp {
struct StyleSheets {
    std::unordered_map<int64_t, SheetContainer> containers;
    std::unordered_map<int64_t, Rml::UniquePtr<Rml::StyleSheet>> compiled;
    std::unordered_map<int64_t, Rml::SharedPtr<const Rml::StyleSheet>> media_blocks;
    int64_t next = 0;

    int64_t store(SheetContainer container) {
        if (!container) throw std::runtime_error("Could not load the RCSS stylesheet.");
        containers.emplace(++next, std::move(container));
        return next;
    }

    int64_t load(const uint8_t* data, size_t size, const Rml::String& source, int line) {
        require_resource_source_url(source);
        Rml::StreamMemory stream(data, size);
        if (!source.empty()) stream.SetSourceURL(source);
        return store(parse_sheet(stream, line));
    }

    static Rml::UniquePtr<Rml::StyleSheet> combine(const Rml::StyleSheet& left, const Rml::StyleSheet& right) {
        auto result = left.CombineStyleSheet(right);
        result->BuildNodeIndex();
        return result;
    }

    int64_t store(Rml::UniquePtr<Rml::StyleSheet> sheet) {
        compiled.emplace(++next, std::move(sheet));
        return next;
    }

    int64_t retain_media_block(const Rml::SharedPtr<Rml::StyleSheet>& sheet) {
        // Upstream only indexes active/combined sheets. Index the raw block for selector lookup.
        sheet->BuildNodeIndex();
        media_blocks.emplace(++next, sheet);
        return next;
    }
};

inline void send_dictionary(WriteProperty write, uintptr_t destination, const Rml::PropertyDictionary& properties) {
    send_properties(write, destination, properties.GetProperties());
    for (const auto& pair : properties.GetCustomProperties())
        send_property(write, destination, pair.first, pair.second);
    for (const auto& pair : properties.GetVarShorthands())
        send_property(write, destination, Specification::GetShorthandName(pair.first), pair.second);
}
} // namespace sharp
