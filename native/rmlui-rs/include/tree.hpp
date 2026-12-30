#pragma once

#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/ElementText.h>
#include <RmlUi/Core/ObserverPtr.h>
#include <cstdint>
#include <stdexcept>
#include <unordered_map>

namespace sharp {

// Detached roots own their descendants. The originating document is observed,
// not owned, so detached nodes cannot keep a closed document alive.
class ElementTree {
    struct Detached {
        Rml::ElementPtr root;
        Rml::ObserverPtr<Rml::Element> document;
        bool fresh_plain_leaf = false;
    };
    std::unordered_map<int64_t, Detached> roots;

    static void clear_font_faces(Rml::Element& element) {
        // The accessor returns a const view of the mutable computed values owned by this element.
        const_cast<Rml::Style::ComputedValues&>(element.GetComputedValues()).font_face_handle(0);
        const int children = element.GetNumChildren(true);
        for (int i = 0; i < children; ++i)
            clear_font_faces(*element.GetChild(i));
    }

public:
    void clear_detached_font_faces() {
        // Core only clears attached trees on font release. Inserting a detached root dirties
        // inherited font properties, so the next context update resolves its subtree again.
        for (const auto& pair : roots)
            clear_font_faces(*pair.second.root);
    }

    Rml::ElementDocument& require_detached_root(int64_t id, const Rml::Element& element) const {
        const auto it = roots.find(id);
        if (it == roots.end() || it->second.root.get() != &element)
            throw std::runtime_error("Adoption requires a detached root.");
        auto* document = it->second.document.get();
        if (!document) throw std::runtime_error("The originating document no longer exists.");
        return *static_cast<Rml::ElementDocument*>(document);
    }

    void adopt(int64_t id, Rml::ElementDocument& document) {
        roots.at(id).document = document.GetObserverPtr();
    }

    bool is_fresh_plain_leaf(int64_t id) const { return roots.at(id).fresh_plain_leaf; }

    void hold(int64_t id, Rml::ElementPtr root, Rml::ElementDocument& document, bool fresh_plain_leaf = false) {
        if (!root || root->GetParentNode())
            throw std::runtime_error("Expected a detached element root.");
        auto result = roots.emplace(id, Detached{std::move(root), document.GetObserverPtr(), fresh_plain_leaf});
        if (!result.second) throw std::runtime_error("Detached element is already owned.");
    }

    Rml::ElementDocument& owner(Rml::Element& element) const {
        if (auto* document = element.GetOwnerDocument()) return *document;
        auto* root = &element;
        while (root->GetParentNode()) root = root->GetParentNode();
        for (const auto& pair : roots) {
            if (pair.second.root.get() != root) continue;
            auto* document = pair.second.document.get();
            if (!document) throw std::runtime_error("The originating document no longer exists.");
            return *static_cast<Rml::ElementDocument*>(document);
        }
        throw std::runtime_error("The element has no originating document.");
    }

    bool detached(Rml::Element& element) const {
        if (element.GetOwnerDocument()) return false;
        auto* root = &element;
        while (root->GetParentNode()) root = root->GetParentNode();
        for (const auto& pair : roots)
            if (pair.second.root.get() == root) return true;
        return false;
    }

    Rml::ElementPtr take(int64_t id, Rml::Element& element, Rml::Element& parent) {
        auto it = roots.find(id);
        if (it == roots.end() || it->second.root.get() != &element)
            throw std::runtime_error("The inserted element must be a detached root.");
        if (&owner(parent) != &owner(element))
            throw std::runtime_error("Elements belong to different documents.");
        for (auto* current = &parent; current; current = current->GetParentNode())
            if (current == &element) throw std::runtime_error("An element cannot contain itself or an ancestor.");
        auto result = std::move(it->second.root);
        roots.erase(it);
        return result;
    }

    void release(int64_t id, Rml::Element& element) {
        auto it = roots.find(id);
        if (it == roots.end() || it->second.root.get() != &element)
            throw std::runtime_error("Only a detached root can be released.");
        roots.erase(it);
    }

    void release_document(Rml::ElementDocument& document) {
        for (auto it = roots.begin(); it != roots.end();)
            if (it->second.document.get() == &document) it = roots.erase(it);
            else ++it;
    }

    void collect() {
        for (auto it = roots.begin(); it != roots.end();)
            if (!it->second.document) it = roots.erase(it);
            else ++it;
    }

    void clear() { roots.clear(); }
};

inline void append_text(Rml::Element& element, Rml::String& result) {
    if (auto* text = dynamic_cast<Rml::ElementText*>(&element)) result += text->GetText();
    for (int i = 0; i < element.GetNumChildren(); ++i)
        append_text(*element.GetChild(i), result);
}
} // namespace sharp
