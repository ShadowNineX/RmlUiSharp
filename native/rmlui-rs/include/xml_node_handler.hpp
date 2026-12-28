#pragma once

#include "rml_xml_parser.hpp"
#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/Factory.h>
#include <RmlUi/Core/XMLNodeHandler.h>
#include <algorithm>
#include <array>

namespace sharp {

struct ManagedXmlNodeView {
    XmlEventView event;
    const char* source;
    size_t source_length;
    const char* opening_name;
    size_t opening_name_length;
};

class ManagedXmlNodeHandler final : public Rml::XMLNodeHandler {
public:
    using Visit = int (*)(uintptr_t, const ManagedXmlNodeView*);

    ManagedXmlNodeHandler(Rml::String tag, uintptr_t token, Visit visit)
        : tag(std::move(tag)), token(token), visit(visit) {}

    ~ManagedXmlNodeHandler() override { visit(token, nullptr); }

    Rml::Element* ElementStart(Rml::XMLParser* parser, const Rml::String& name, const Rml::XMLAttributes& attributes) override {
        auto* parent = parser->GetParseFrame()->element;
        if (!parent) return nullptr;
        const auto views = snapshot_xml_attributes(attributes);
        const int action = Emit(*parser, XmlEventView::Kind::Start, name, views, 0);
        // The native registry still selects its explicit built-in handlers for matching children.
        parser->PushDefaultHandler();
        if (action == 1) return nullptr;

        auto element = Rml::Factory::InstanceElement(parent, name, name, attributes);
        if (!element) {
            Rml::Log::Message(Rml::Log::LT_ERROR, "Failed to create element for tag %s, instancer returned nullptr.", name.c_str());
            return nullptr;
        }
        return parent->AppendChild(std::move(element));
    }

    bool ElementEnd(Rml::XMLParser* parser, const Rml::String& name) override {
        if (parser->GetParseFrame()->element) Emit(*parser, XmlEventView::Kind::End, name, {}, 0);
        return true;
    }

    bool ElementData(Rml::XMLParser* parser, const Rml::String& data, Rml::XMLDataType type) override {
        auto* element = parser->GetParseFrame()->element;
        if (!element) return false;
        if (Emit(*parser, XmlEventView::Kind::Data, data, {}, int(type)) == 1) return true;

        // Match XMLNodeHandlerDefault, including its structural data view handoff.
        if (type == Rml::XMLDataType::InnerXML) {
            element->SetAttribute("rmlui-inner-rml", data);
            return true;
        }
        return Rml::Factory::InstanceElementText(element, data);
    }

private:
    const Rml::String tag;
    const uintptr_t token;
    const Visit visit;

    int Emit(Rml::XMLParser& parser, XmlEventView::Kind kind, const Rml::String& text,
             Rml::Span<const XmlAttributeView> attributes, int data_type) const {
        const auto& source = parser.GetSourceURL().GetURL();
        const XmlEventView event{text.data(), text.size(), attributes.data(), attributes.size(), kind, data_type,
            parser.GetLineNumber(), parser.GetLineNumberOpenTag()};
        const ManagedXmlNodeView node{event, source.data(), source.size(), tag.data(), tag.size()};
        return visit(token, &node);
    }
};

inline void register_managed_xml_node_handler(rust::Str name, size_t token, size_t visitor) {
    if (!token || !visitor) throw std::invalid_argument("An XML node callback is required.");
    auto tag = Rml::StringUtilities::ToLower(Rml::String(name.data(), name.size()));
    if (tag.empty() || tag.find_first_of(" \t\r\n/<>=\"'") != Rml::String::npos)
        throw std::invalid_argument("Expected one nonempty XML tag name.");

    constexpr std::array<std::string_view, 26> reserved{"*", "rml", "head", "body", "template", "title", "meta", "link",
        "script", "style", "img", "handle", "form", "input", "label", "progress", "progressbar", "#text", "#selection",
        "tab", "tabs", "panel", "panels", "option", "svg", "lottie"};
    if (std::find(reserved.begin(), reserved.end(), std::string_view(tag)) != reserved.end() || Rml::XMLParser::GetNodeHandler(tag))
        throw std::invalid_argument("This XML node name is reserved or already has a native handler.");

    Rml::XMLParser::RegisterNodeHandler(tag,
        Rml::MakeShared<ManagedXmlNodeHandler>(tag, token, reinterpret_cast<ManagedXmlNodeHandler::Visit>(visitor)));
}

} // namespace sharp
