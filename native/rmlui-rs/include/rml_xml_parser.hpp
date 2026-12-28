#pragma once

#include "resource_url.hpp"
#include "services.hpp"
#include <RmlUi/Core/BaseXMLParser.h>
#include <RmlUi/Core/XMLParser.h>
#include <stdexcept>
#include <string_view>

namespace sharp {

struct XmlAttributeView {
    const char* name;
    size_t name_length;
    const char* value;
    size_t value_length;
};

inline Rml::Vector<XmlAttributeView> snapshot_xml_attributes(const Rml::XMLAttributes& attributes) {
    Rml::Vector<XmlAttributeView> views;
    views.reserve(attributes.size());
    for (const auto& entry : attributes) {
        const auto& value = entry.second.GetReference<Rml::String>();
        views.push_back({entry.first.data(), entry.first.size(), value.data(), value.size()});
    }
    return views;
}

struct XmlEventView {
    enum class Kind : int { Start, End, Data, Complete };
    const char* text;
    size_t text_length;
    const XmlAttributeView* attributes;
    size_t attribute_count;
    Kind kind;
    int data_type;
    int line;
    int open_tag_line;
};

class VisitorXmlParser final : public Rml::BaseXMLParser {
    struct CallbackStopped {};

public:
    using Visit = int (*)(uintptr_t, const XmlEventView*);

    VisitorXmlParser(uintptr_t destination, Visit visit) : destination(destination), visit(visit) {}

    bool ParseWithVisitor(Rml::Stream& input) {
        try {
            Parse(&input);
            Emit(XmlEventView::Kind::Complete, {}, {}, 0);
            return true;
        } catch (const CallbackStopped&) {
            // The managed callback saved the exception. Never unwind it across the ABI.
            return false;
        }
    }

private:
    uintptr_t destination;
    Visit visit;

    void HandleElementStart(const Rml::String& name, const Rml::XMLAttributes& attributes) override {
        const auto views = snapshot_xml_attributes(attributes);
        Emit(XmlEventView::Kind::Start, name, views, 0);
    }

    void HandleElementEnd(const Rml::String& name) override { Emit(XmlEventView::Kind::End, name, {}, 0); }

    void HandleData(const Rml::String& data, Rml::XMLDataType type) override {
        Emit(XmlEventView::Kind::Data, data, {}, int(type));
    }

    void Emit(XmlEventView::Kind kind, std::string_view text, Rml::Span<const XmlAttributeView> attributes, int data_type) {
        const XmlEventView event{text.data(), text.size(), attributes.data(), attributes.size(), kind, data_type,
            GetLineNumber(), GetLineNumberOpenTag()};
        if (!visit(destination, &event)) throw CallbackStopped{};
    }
};

template <typename Register> void register_xml_names(rust::Str names, Register register_name) {
    std::string_view remaining(names.data(), names.size());
    while (!remaining.empty()) {
        const auto separator = remaining.find('\n');
        register_name(Rml::String(remaining.substr(0, separator)));
        if (separator == std::string_view::npos) break;
        remaining.remove_prefix(separator + 1);
    }
}

inline bool visit_rml_xml(Files& files, size_t handle, rust::Str source, rust::Str cdata_tags, rust::Str inner_xml_attributes,
                         size_t destination, size_t visitor) {
    if (!destination || !visitor) throw std::invalid_argument("The RML parser requires an event visitor.");
    const Rml::String source_url(source.data(), source.size());
    if (!resource_url_input_supported(source_url)) throw std::invalid_argument("Unsupported RML parser source URL.");

    InputStream input(files, handle, source_url);
    VisitorXmlParser parser(destination, reinterpret_cast<VisitorXmlParser::Visit>(visitor));
    register_xml_names(cdata_tags, [&parser](const Rml::String& tag) { parser.RegisterCDATATag(tag); });
    register_xml_names(inner_xml_attributes, [&parser](const Rml::String& attribute) { parser.RegisterInnerXMLAttribute(attribute); });
    return parser.ParseWithVisitor(input);
}

inline void register_persistent_xml_cdata_tag(rust::Str tag) {
    Rml::XMLParser::RegisterPersistentCDATATag(Rml::String(tag.data(), tag.size()));
}

} // namespace sharp
