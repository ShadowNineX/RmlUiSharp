#include "document_root_aliases.hpp"
#include <RmlUi/Core/Element.h>
#include <RmlUi/Core/Factory.h>
#include <algorithm>
#include <stdexcept>
#include <string_view>

namespace sharp {
namespace {

// Keep document aliases independent of the element factory's instancer slots.
thread_local Rml::UnorderedSet<Rml::String> document_root_tags;
constexpr std::string_view reserved_tags[] = {
    "body", "rml", "head", "template", "link", "meta", "style", "title", "script",
    "img", "handle", "form", "input", "select", "label", "textarea", "tabset", "progress", "progressbar",
};

bool is_lower_ascii(char ch) noexcept {
    return ch >= 'a' && ch <= 'z';
}

} // namespace

void register_document_root_tag(const Rml::String& tag) {
    if (tag.empty() || !is_lower_ascii(tag.front()) ||
        !std::all_of(tag.begin(), tag.end(), [](char ch) {
            return is_lower_ascii(ch) || (ch >= '0' && ch <= '9') || ch == '-' || ch == '_';
        }))
        throw std::invalid_argument("A document root tag must start with a lowercase ASCII letter and contain only lowercase ASCII letters, digits, hyphens, or underscores.");

    for (auto reserved : reserved_tags)
        if (tag == reserved)
            throw std::invalid_argument("The document root tag is reserved.");

    if (!document_root_tags.insert(tag).second)
        throw std::invalid_argument("The document root tag is already registered.");
}

void clear_document_root_tags() noexcept {
    document_root_tags.clear();
}

Rml::ElementPtr instance_document_root(const Rml::String& instancer, const Rml::String& tag) {
    if (document_root_tags.find(instancer) != document_root_tags.end())
        return Rml::Factory::InstanceElement(nullptr, "body", instancer, Rml::XMLAttributes{});
    return Rml::Factory::InstanceElement(nullptr, instancer, tag, Rml::XMLAttributes{});
}

} // namespace sharp
