#pragma once

#include "event.hpp"
#include "rml_xml_parser.hpp"
#include "xml_handler_registry.hpp"
#include <Core/DocumentHeader.h>
#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/Elements/ElementFormControlTextArea.h>
#include <RmlUi/Core/Factory.h>
#include <RmlUi/Core/XMLNodeHandler.h>
#include <algorithm>
#include <array>
#include <optional>

namespace sharp {

struct XmlNodeStringView {
    const char* data = nullptr;
    size_t size = 0;

    static XmlNodeStringView from(const Rml::String& text) noexcept { return {text.data(), text.size()}; }
};

struct XmlHeaderResourceView {
    XmlNodeStringView path, content;
    int32_t line, is_inline;
};

struct ManagedXmlParserContextView {
    XmlNodeStringView frame_tag, element_tag, element_id;
    int32_t has_node_handler, has_child_handler;
    XmlNodeStringView header_source, header_title;
    size_t template_count, stylesheet_count, script_count;
    const Rml::DocumentHeader* header;
    int (*read_resource)(const Rml::DocumentHeader*, int, size_t, XmlHeaderResourceView*);

    static int ReadResource(const Rml::DocumentHeader* header, int kind, size_t index, XmlHeaderResourceView* output) noexcept {
        if (kind == 0) {
            if (index >= header->template_resources.size()) return 0;
            *output = {XmlNodeStringView::from(header->template_resources[index]), {}, 0, 0};
            return 1;
        }
        if (kind != 1 && kind != 2) return 0;
        const auto& resources = kind == 1 ? header->rcss : header->scripts;
        if (index >= resources.size()) return 0;
        const auto& resource = resources[index];
        *output = {XmlNodeStringView::from(resource.path), XmlNodeStringView::from(resource.content), resource.line, resource.is_inline};
        return 1;
    }

    static ManagedXmlParserContextView Snapshot(Rml::XMLParser& parser) {
        const auto& frame = *parser.GetParseFrame();
        const auto* header = parser.GetDocumentHeader();
        return {
            XmlNodeStringView::from(frame.tag),
            frame.element ? XmlNodeStringView::from(frame.element->GetTagName()) : XmlNodeStringView{},
            frame.element ? XmlNodeStringView::from(frame.element->GetId()) : XmlNodeStringView{},
            frame.node_handler != nullptr, frame.child_handler != nullptr,
            XmlNodeStringView::from(header->source), XmlNodeStringView::from(header->title),
            header->template_resources.size(), header->rcss.size(), header->scripts.size(), header, ReadResource
        };
    }
};

class StandaloneXmlHeaderParser final : public Rml::XMLParser {
public:
    explicit StandaloneXmlHeaderParser(const Rml::XMLNodeHandler* expected_head)
        : Rml::XMLParser(nullptr), expected_head(expected_head) {}

    bool ParseHeader(Rml::Stream& stream) {
        Parse(&stream);
        if (head_depth)
            throw std::invalid_argument("Incomplete RML head section.");
        return complete_head;
    }

private:
    const Rml::XMLNodeHandler* expected_head;
    size_t depth = 0;
    size_t head_depth = 0;
    bool rml_root = false;
    bool complete_head = false;

    void HandleElementStart(const Rml::String& name, const Rml::XMLAttributes& attributes) override {
        const auto tag = Rml::StringUtilities::ToLower(name);
        if (!depth) rml_root = (tag == "rml");
        ++depth;
        if (!head_depth && tag == "head" && (depth == 1 || (depth == 2 && rml_root)))
            head_depth = depth;
        if (!head_depth) return;

        // XMLParser would dispatch an exact registered handler before the head handler.
        // Run only the built-in head handler when there is no document or parser element.
        const auto* handler = GetNodeHandler(tag);
        if (tag == "head") {
            if (!expected_head || handler != expected_head)
                throw std::runtime_error("The native RML head handler changed after initialization.");
        } else if (handler) {
            throw std::invalid_argument("A registered XML node handler inside head requires a document: " + tag);
        }
        Rml::XMLParser::HandleElementStart(name, attributes);
    }

    void HandleElementEnd(const Rml::String& name) override {
        if (!depth) return;
        if (head_depth) {
            if (Rml::StringUtilities::ToLower(name) != GetParseFrame()->tag)
                throw std::invalid_argument("A closing tag in the RML head section did not match its opening tag.");
            Rml::XMLParser::HandleElementEnd(name);
            if (depth == head_depth) {
                complete_head = true;
                head_depth = 0;
            }
        }
        --depth;
    }

    void HandleData(const Rml::String& data, Rml::XMLDataType type) override {
        if (head_depth) Rml::XMLParser::HandleData(data, type);
    }
};

inline bool visit_rml_document_header(Files& files, size_t handle, rust::Str source, size_t destination, size_t visitor,
                                     const Rml::XMLNodeHandler* expected_head) {
    if (!destination || !visitor) throw std::invalid_argument("The RML header parser requires a snapshot visitor.");
    const Rml::String source_url(source.data(), source.size());
    if (!resource_url_input_supported(source_url)) throw std::invalid_argument("Unsupported RML parser source URL.");

    InputStream input(files, handle, source_url);
    StandaloneXmlHeaderParser parser(expected_head);
    if (!parser.ParseHeader(input)) return false;
    const auto context = ManagedXmlParserContextView::Snapshot(parser);
    using Visit = int (*)(uintptr_t, const ManagedXmlParserContextView*);
    return reinterpret_cast<Visit>(visitor)(destination, &context) != 0;
}

struct ManagedXmlNodeView {
    using ReadAttributes = int (*)(uintptr_t, void*, decltype(&VariantData::insert));
    using WriteAttributes = int (*)(void*, uintptr_t, ReadAttributes);

    XmlEventView event;
    const char* source;
    size_t source_length;
    const char* opening_name;
    size_t opening_name_length;
    const ManagedXmlParserContextView* context;
    WriteAttributes write_attributes;
};

class ManagedXmlNodeHandler final : public Rml::XMLNodeHandler {
public:
    using Visit = int (*)(uintptr_t, const ManagedXmlNodeView*);
    using WriteChildHandler = int (*)(void*, const char*, size_t);
    using WriteElementTag = int (*)(void*, const char*, size_t);
    using VisitStart = int (*)(uintptr_t, const ManagedXmlNodeView*, void*, WriteChildHandler);
    using VisitElementStart = int (*)(uintptr_t, const ManagedXmlNodeView*, void*, WriteChildHandler, WriteElementTag);

    ManagedXmlNodeHandler(Rml::String tag, uintptr_t token, Visit visit, bool include_context, Rml::String child_handler,
                          VisitStart visit_start, VisitElementStart visit_element_start)
        : tag(std::move(tag)), child_handler(std::move(child_handler)), token(token), visit(visit),
          include_context(include_context), visit_start(visit_start), visit_element_start(visit_element_start) {}

    ~ManagedXmlNodeHandler() override { visit(token, nullptr); }

    uintptr_t Token() const noexcept { return token; }

    Rml::Element* ElementStart(Rml::XMLParser* parser, const Rml::String& name, const Rml::XMLAttributes& attributes) override {
        auto* parent = parser->GetParseFrame()->element;
        if (!parent) return nullptr;
        const auto views = snapshot_xml_attributes(attributes);
        StartSelection selection;
        if (visit_start || visit_element_start) {
            const auto& frame = *parser->GetParseFrame();
            if ((frame.tag == "head" && parent == parent->GetOwnerDocument()) ||
                (frame.tag == "textarea" && ::rmlui_dynamic_cast<Rml::ElementFormControlTextArea*>(parent))) {
                const auto* handler = Rml::XMLParser::GetNodeHandler(frame.tag);
                if (handler && frame.node_handler == handler && frame.child_handler == handler)
                    selection.allowed_native_tag = frame.tag;
            }
            if (visit_element_start) selection.frame = &frame;
        }
        const int action = Emit(*parser, XmlEventView::Kind::Start, name, views, 0, &selection);
        if (action < 0) throw std::invalid_argument("Invalid XML opening element selection.");
        const auto& children = selection.child_tag ? *selection.child_tag : child_handler;
        // Explicit native handlers still take precedence for matching child tags.
        if (children.empty() || !parser->PushHandler(children)) parser->PushDefaultHandler();
        if (action == 1) return nullptr;

        const auto& element_tag = selection.element_tag ? *selection.element_tag : name;
        auto element = Rml::Factory::InstanceElement(parent, element_tag, element_tag,
            selection.element_attributes ? *selection.element_attributes : attributes);
        if (!element) {
            if (selection.element_tag)
                throw std::runtime_error("The selected XML element instancer could not create tag: " + element_tag);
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
    const Rml::String child_handler;
    const uintptr_t token;
    const Visit visit;
    const bool include_context;
    const VisitStart visit_start;
    const VisitElementStart visit_element_start;

    struct StartSelection {
        std::optional<Rml::String> child_tag, element_tag;
        std::optional<Rml::XMLAttributes> element_attributes;
        std::string_view allowed_native_tag;
        const Rml::XMLParser::ParseFrame* frame = nullptr;
    };

    static int CopyElementAttributes(void* destination, uintptr_t source, ManagedXmlNodeView::ReadAttributes read) noexcept {
        try {
            Rml::XMLAttributes attributes;
            if (!read(source, &attributes, VariantData::insert)) return 0;
            static_cast<StartSelection*>(destination)->element_attributes.emplace(std::move(attributes));
            return 1;
        } catch (...) { return 0; }
    }

    static int SelectChildHandler(void* destination, const char* data, size_t size) noexcept {
        try {
            auto& selection = *static_cast<StartSelection*>(destination);
            Rml::String name;
            if (size && data[0] == '\0') {
                // A managed tag cannot contain NUL. A built-in selection must match the validated parent handler.
                const std::string_view requested(data + 1, size - 1);
                if (requested.empty() || requested != selection.allowed_native_tag) return 0;
                name = requested;
            } else if (size) {
                name = Rml::StringUtilities::ToLower(Rml::String(data, size));
                if (!dynamic_cast<ManagedXmlNodeHandler*>(Rml::XMLParser::GetNodeHandler(name))) return 0;
            }
            selection.child_tag = std::move(name);
            return 1;
        } catch (...) { return -1; }
    }

    static int SelectElementTag(void* destination, const char* data, size_t size) noexcept {
        try {
            auto& selection = *static_cast<StartSelection*>(destination);
            if (!size) return 0;
            auto name = Rml::StringUtilities::ToLower(Rml::String(data, size));
            if (name.front() == '#' || name.find('\0') != Rml::String::npos ||
                name.find_first_of(" \t\r\n/<>*=\"'") != Rml::String::npos ||
                Rml::XMLParser::GetNodeHandler(name))
                return 0;
            // GetElementInstancer uses the wildcard factory as a fallback for unknown names.
            const auto* instancer = Rml::Factory::GetElementInstancer(name);
            if (!instancer || instancer == Rml::Factory::GetElementInstancer("*")) return 0;

            for (const char* parent_tag : {"head", "textarea", "select", "tabset"}) {
                const auto* handler = Rml::XMLParser::GetNodeHandler(parent_tag);
                if (handler && (selection.frame->node_handler == handler || selection.frame->child_handler == handler))
                    return 0;
            }
            selection.element_tag = std::move(name);
            return 1;
        } catch (...) { return -1; }
    }

    int VisitNode(const ManagedXmlNodeView& node, StartSelection* selection) const {
        if (selection && visit_element_start)
            return visit_element_start(token, &node, selection, SelectChildHandler, SelectElementTag);
        if (selection && visit_start) return visit_start(token, &node, selection, SelectChildHandler);
        return visit(token, &node);
    }

    int Emit(Rml::XMLParser& parser, XmlEventView::Kind kind, const Rml::String& text,
             Rml::Span<const XmlAttributeView> attributes, int data_type,
             StartSelection* selection = nullptr) const {
        const auto& source = parser.GetSourceURL().GetURL();
        const XmlEventView event{text.data(), text.size(), attributes.data(), attributes.size(), kind, data_type,
            parser.GetLineNumber(), parser.GetLineNumberOpenTag()};
        ManagedXmlNodeView node{event, source.data(), source.size(), tag.data(), tag.size(), nullptr,
            selection && visit_element_start ? CopyElementAttributes : nullptr};
        if (include_context) {
            const auto context = ManagedXmlParserContextView::Snapshot(parser);
            node.context = &context;
            return VisitNode(node, selection);
        }
        return VisitNode(node, selection);
    }
};

inline bool get_registered_xml_node_handler(rust::Str tag, size_t& managed_token) {
    auto* handler = Rml::XMLParser::GetNodeHandler(Rml::StringUtilities::ToLower(Rml::String(tag.data(), tag.size())));
    const auto* managed = dynamic_cast<const ManagedXmlNodeHandler*>(handler);
    managed_token = managed ? managed->Token() : 0;
    return handler != nullptr;
}

inline bool unregister_managed_xml_node_handler(rust::Str name, size_t token) {
    const auto tag = Rml::StringUtilities::ToLower(Rml::String(name.data(), name.size()));
    const auto* handler = dynamic_cast<const ManagedXmlNodeHandler*>(Rml::XMLParser::GetNodeHandler(tag));
    return handler && handler->Token() == token && erase_xml_node_handler(tag, *handler);
}

inline void register_managed_xml_node_handler(rust::Str name, size_t token, size_t visitor, bool include_context = false,
                                              Rml::String child_handler = {}, size_t start_visitor = 0,
                                              size_t element_start_visitor = 0, size_t expected_token = 0) {
    if (!token || !visitor) throw std::invalid_argument("An XML node callback is required.");
    auto tag = Rml::StringUtilities::ToLower(Rml::String(name.data(), name.size()));
    if (tag.empty() || tag.find_first_of(" \t\r\n/<>=\"'") != Rml::String::npos)
        throw std::invalid_argument("Expected one nonempty XML tag name.");

    constexpr std::array<std::string_view, 26> reserved{"*", "rml", "head", "body", "template", "title", "meta", "link",
        "script", "style", "img", "handle", "form", "input", "label", "progress", "progressbar", "#text", "#selection",
        "tab", "tabs", "panel", "panels", "option", "svg", "lottie"};
    const auto* existing = Rml::XMLParser::GetNodeHandler(tag);
    if (std::find(reserved.begin(), reserved.end(), std::string_view(tag)) != reserved.end() || (!expected_token && existing))
        throw std::invalid_argument("This XML node name is reserved or already has a native handler.");
    if (expected_token) {
        const auto* managed = dynamic_cast<const ManagedXmlNodeHandler*>(existing);
        if (!managed || managed->Token() != expected_token || token == expected_token)
            throw std::invalid_argument("The XML node handler registration changed before replacement.");
    }

    child_handler = Rml::StringUtilities::ToLower(child_handler);
    if (!child_handler.empty() && child_handler != tag &&
        !dynamic_cast<ManagedXmlNodeHandler*>(Rml::XMLParser::GetNodeHandler(child_handler)))
        throw std::invalid_argument("The child handler must be the same tag or an already registered managed node handler.");

    Rml::XMLParser::RegisterNodeHandler(tag,
        Rml::MakeShared<ManagedXmlNodeHandler>(tag, token, reinterpret_cast<ManagedXmlNodeHandler::Visit>(visitor),
            include_context, std::move(child_handler), reinterpret_cast<ManagedXmlNodeHandler::VisitStart>(start_visitor),
            reinterpret_cast<ManagedXmlNodeHandler::VisitElementStart>(element_start_visitor)));
}

} // namespace sharp
