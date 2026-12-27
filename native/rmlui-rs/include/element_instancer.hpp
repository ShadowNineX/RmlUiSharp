#pragma once

#include <RmlUi/Core/ElementInstancer.h>
#include <RmlUi/Core/Factory.h>
#include "event.hpp"
#include <RmlUi/Core/Geometry.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/ElementDocument.h>
#include <stdexcept>

namespace sharp {

// The mesh is copied into RmlUi-owned storage. The geometry is synchronously
// rendered and released via the same render manager as native element decorators.
struct ElementMeshWriter {
    Rml::Element& element;
    static int draw(ElementMeshWriter* writer, const Rml::Vertex* vertices, size_t count,
                    const int* indices, size_t index_count, const char* source, size_t length) noexcept {
        try {
            if (!writer || !vertices || count == 0 || !indices || index_count == 0 || index_count % 3 != 0)
                return 0;
            for (size_t i = 0; i < index_count; ++i)
                if (indices[i] < 0 || static_cast<size_t>(indices[i]) >= count) return 0;
            auto* manager = writer->element.GetRenderManager();
            if (!manager) return 0;
            Rml::Texture texture;
            if (length) {
                if (!source) return 0;
                auto* document = writer->element.GetOwnerDocument();
                texture = manager->LoadTexture(Rml::String(source, length), document ? document->GetSourceURL() : "");
                const auto dimensions = texture.GetDimensions();
                if (dimensions.x <= 0 || dimensions.y <= 0) return 0;
            }
            Rml::Mesh mesh;
            mesh.vertices.assign(vertices, vertices + count);
            mesh.indices.assign(indices, indices + index_count);
            auto geometry = manager->MakeGeometry(std::move(mesh));
            if (!geometry) return 0;
            geometry.Render(writer->element.GetAbsoluteOffset(Rml::BoxArea::Content), texture);
            return 1;
        } catch (...) { return 0; }
    }
};

// All pointers are borrowed for a single call. The native instancer that
// allocates ManagedElement also deletes it; only managed instance tokens cross the ABI.
struct ElementCallbacks {
    int64_t (*create)(int64_t, const char*, const char*, const char*, const VariantData*, size_t);
    void (*release)(int64_t);
    void (*notify)(int64_t, int32_t, const VariantData*, size_t);
    int (*intrinsic)(int64_t, float*, float*, float*);
    void (*default_action)(int64_t, const EventData*);
    void (*render)(int64_t, float, float, ElementMeshWriter*, decltype(&ElementMeshWriter::draw));
};

enum class ElementNotification : int32_t {
    Update, Layout, Resize, DpRatioChange, StyleSheetChange, AttributesChanged
};

class ManagedElement final : public Rml::Element {
    const ElementCallbacks& cb;
    const int64_t token;

    void notify(ElementNotification kind) const {
        cb.notify(token, static_cast<int32_t>(kind), nullptr, 0);
    }

public:
    ManagedElement(const Rml::String& tag, const ElementCallbacks& cb, int64_t token)
        : Rml::Element(tag), cb(cb), token(token) {}
    ~ManagedElement() override { cb.release(token); }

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
        ElementMeshWriter writer{*this};
        cb.render(token, size.x, size.y, &writer, ElementMeshWriter::draw);
    }
    void OnDpRatioChange() override { Rml::Element::OnDpRatioChange(); notify(ElementNotification::DpRatioChange); }
    void OnStyleSheetChange() override { Rml::Element::OnStyleSheetChange(); notify(ElementNotification::StyleSheetChange); }
    void OnAttributeChange(const Rml::ElementAttributes& changed) override {
        Rml::Element::OnAttributeChange(changed);
        const auto values = named_values(changed);
        cb.notify(token, static_cast<int32_t>(ElementNotification::AttributesChanged), values.data(), values.size());
    }
};

class ManagedElementInstancer final : public Rml::ElementInstancer {
    const int64_t factory;
    const ElementCallbacks cb;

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
            return Rml::ElementPtr(new ManagedElement(tag, cb, instance));
        } catch (...) {
            cb.release(instance);
            throw;
        }
    }

    void ReleaseElement(Rml::Element* element) override { delete element; }
};

inline bool has_element_instancer(const Rml::String& tag) {
    auto* registered = Rml::Factory::GetElementInstancer(tag);
    return registered && (tag == "*" || registered != Rml::Factory::GetElementInstancer("*"));
}

} // namespace sharp
