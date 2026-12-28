#pragma once

#include <RmlUi/Core/ElementInstancer.h>
#include <RmlUi/Core/Factory.h>
#include "event.hpp"
#include <RmlUi/Core/Geometry.h>
#include <RmlUi/Core/PropertyIdSet.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/ElementDocument.h>
#include <array>
#include <stdexcept>
#include <unordered_map>
#include <unordered_set>

namespace sharp {

struct ElementMeshWriter {
    struct Entry { Rml::Geometry geometry; bool used; };
    using Cache = std::unordered_map<uint64_t, Entry>;

    Rml::Element& element;
    Rml::RenderManager* manager;
    Cache& cache;

    static int draw(ElementMeshWriter* writer, uint64_t id, const Rml::Vertex* vertices, size_t count,
                    const int* indices, size_t index_count, const char* source, size_t length) noexcept {
        try {
            if (!writer || !writer->manager) return 0;
            auto& element = writer->element;
            auto& manager = *writer->manager;
            Rml::Texture texture;
            if (length) {
                if (!source) return 0;
                auto* document = element.GetOwnerDocument();
                texture = manager.LoadTexture(Rml::String(source, length), document ? document->GetSourceURL() : "");
                const auto dimensions = texture.GetDimensions();
                if (dimensions.x <= 0 || dimensions.y <= 0) return 0;
            }

            const auto offset = element.GetAbsoluteOffset(Rml::BoxArea::Content);
            auto& cache = writer->cache;
            if (const auto it = cache.find(id); it != cache.end()) {
                it->second.used = true;
                it->second.geometry.Render(offset, texture);
                return 1;
            }

            if (!vertices || count == 0 || !indices || index_count == 0 || index_count % 3 != 0) return 0;
            for (size_t i = 0; i < index_count; ++i)
                if (indices[i] < 0 || static_cast<size_t>(indices[i]) >= count) return 0;
            Rml::Mesh mesh;
            mesh.vertices.assign(vertices, vertices + count);
            mesh.indices.assign(indices, indices + index_count);
            auto geometry = manager.MakeGeometry(std::move(mesh));
            if (!geometry) return 0;
            if (id == 0) {
                geometry.Render(offset, texture);
            } else {
                auto& entry = cache.emplace(id, Entry{std::move(geometry), true}).first->second;
                entry.geometry.Render(offset, texture);
            }
            return 1;
        } catch (...) { return 0; }
    }
};

// All pointers are borrowed for a single call. The native instancer that
// allocates ManagedElement also deletes it; only managed instance tokens cross the ABI.
struct ElementCallbacks {
    int64_t (*create)(int64_t, const char*, const char*, const char*, const VariantData*, size_t);
    void (*release)(int64_t);
    void (*notify)(int64_t, int32_t, const void*, size_t);
    int (*intrinsic)(int64_t, float*, float*, float*);
    void (*default_action)(int64_t, const EventData*);
    void (*render)(int64_t, float, float, ElementMeshWriter*, decltype(&ElementMeshWriter::draw));
};

enum class ElementNotification : int32_t {
    Update, Layout, Resize, DpRatioChange, StyleSheetChange, AttributesChanged,
    PropertiesChanged, PseudoClassChanged, ChildAdded, ChildRemoved
};

struct ElementPseudoClassData { const char* name; int32_t enabled; };
struct ElementChildData { const char* tag; const char* id; int32_t depth; };

class ManagedElement final : public Rml::Element {
    const ElementCallbacks& cb;
    const int64_t token;
    std::unordered_set<ManagedElement*>& instances;
    ElementMeshWriter::Cache geometry;
    Rml::RenderManager* geometry_manager = nullptr;

    void notify(ElementNotification kind, const void* values = nullptr, size_t count = 0) const {
        cb.notify(token, static_cast<int32_t>(kind), values, count);
    }

    void notify_child(ElementNotification kind, Rml::Element& child) const {
        int32_t depth = 0;
        for (auto* ancestor = &child; ancestor != this; ancestor = ancestor->GetParentNode()) ++depth;
        const ElementChildData data{child.GetTagName().c_str(), child.GetId().c_str(), depth};
        notify(kind, &data, 1);
    }

public:
    ManagedElement(const Rml::String& tag, const ElementCallbacks& cb, int64_t token,
        std::unordered_set<ManagedElement*>& instances)
        : Rml::Element(tag), cb(cb), token(token), instances(instances) { instances.insert(this); }
    ~ManagedElement() override {
        clear_geometry();
        instances.erase(this);
        cb.release(token);
    }

    void clear_geometry() {
        geometry.clear();
        geometry_manager = nullptr;
    }

    void release_orphaned_geometry() {
        if (geometry_manager && GetRenderManager() != geometry_manager) clear_geometry();
    }

    bool GetIntrinsicDimensions(Rml::Vector2f& dimensions, float& ratio) override {
        float width = -1.f, height = -1.f, aspect = -1.f;
        if (!cb.intrinsic(token, &width, &height, &aspect)) return false;
        dimensions = {width, height};
        ratio = aspect;
        return true;
    }

    void ProcessDefaultAction(Rml::Event& event) override {
        Rml::Element::ProcessDefaultAction(event);
        visit_event(event, [this](const EventData* data) {
            cb.default_action(token, data);
            return 0;
        });
    }

protected:
    void OnUpdate() override { Rml::Element::OnUpdate(); notify(ElementNotification::Update); }
    void OnLayout() override { Rml::Element::OnLayout(); notify(ElementNotification::Layout); }
    void OnResize() override { Rml::Element::OnResize(); notify(ElementNotification::Resize); }
    void OnRender() override {
        Rml::Element::OnRender();
        const auto size = GetBox().GetSize(Rml::BoxArea::Content);
        auto* manager = GetRenderManager();
        if (manager != geometry_manager) {
            geometry.clear();
            geometry_manager = manager;
        }
        for (auto& entry : geometry) entry.second.used = false;
        ElementMeshWriter writer{*this, manager, geometry};
        cb.render(token, size.x, size.y, &writer, ElementMeshWriter::draw);
        for (auto it = geometry.begin(); it != geometry.end();) {
            if (it->second.used) ++it;
            else it = geometry.erase(it);
        }
    }
    void OnDpRatioChange() override { Rml::Element::OnDpRatioChange(); notify(ElementNotification::DpRatioChange); }
    void OnStyleSheetChange() override { Rml::Element::OnStyleSheetChange(); notify(ElementNotification::StyleSheetChange); }
    void OnAttributeChange(const Rml::ElementAttributes& changed) override {
        Rml::Element::OnAttributeChange(changed);
        const auto values = named_values(changed);
        notify(ElementNotification::AttributesChanged, values.data(), values.size());
    }
    void OnPropertyChange(const Rml::PropertyIdSet& changed) override {
        Rml::Element::OnPropertyChange(changed);
        std::array<uint8_t, size_t(Rml::PropertyId::MaxNumIds)> ids;
        size_t count = 0;
        for (auto id : changed) ids[count++] = static_cast<uint8_t>(id);
        notify(ElementNotification::PropertiesChanged, ids.data(), count);
    }
    void OnPseudoClassChange(const Rml::String& name, bool enabled) override {
        Rml::Element::OnPseudoClassChange(name, enabled);
        const ElementPseudoClassData data{name.c_str(), enabled};
        notify(ElementNotification::PseudoClassChanged, &data, 1);
    }
    void OnChildAdd(Rml::Element* child) override {
        Rml::Element::OnChildAdd(child);
        notify_child(ElementNotification::ChildAdded, *child);
    }
    void OnChildRemove(Rml::Element* child) override {
        Rml::Element::OnChildRemove(child);
        if (child == this) clear_geometry();
        notify_child(ElementNotification::ChildRemoved, *child);
    }
};

class ManagedElementInstancer final : public Rml::ElementInstancer {
    const int64_t factory;
    const ElementCallbacks cb;
    std::unordered_set<ManagedElement*> instances;

public:
    ManagedElementInstancer(int64_t factory, ElementCallbacks cb) : factory(factory), cb(cb) {
        if (factory <= 0 || !cb.create || !cb.release || !cb.notify || !cb.intrinsic || !cb.default_action || !cb.render)
            throw std::invalid_argument("Invalid managed element instancer callbacks.");
    }

    Rml::ElementPtr InstanceElement(Rml::Element* parent, const Rml::String& tag,
                                      const Rml::XMLAttributes& attributes) override {
        const auto values = named_values(attributes);
        const auto instance = cb.create(factory, tag.c_str(),
            parent ? parent->GetTagName().c_str() : nullptr, parent ? parent->GetId().c_str() : nullptr,
            values.data(), values.size());
        if (instance <= 0) return nullptr;

        try {
            return Rml::ElementPtr(new ManagedElement(tag, cb, instance, instances));
        } catch (...) {
            cb.release(instance);
            throw;
        }
    }

    void release_orphaned_geometry() {
        for (auto* element : instances) element->release_orphaned_geometry();
    }

    void ReleaseElement(Rml::Element* element) override { delete element; }
};

inline bool has_element_instancer(const Rml::String& tag) {
    auto* registered = Rml::Factory::GetElementInstancer(tag);
    return registered && (tag == "*" || registered != Rml::Factory::GetElementInstancer("*"));
}

} // namespace sharp
