#pragma once

#include "effects.hpp"
#include <RmlUi/Core/Geometry.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/RenderBox.h>

namespace sharp {

struct EffectPropertyDescriptor { const char* name; const char* value; const char* parser; const char* parameters; };
struct EffectPropertyView {
    const Rml::PropertyDictionary& properties;
    const std::vector<std::pair<Rml::PropertyId, Rml::String>>& names;
    static int read(const EffectPropertyView* view, uintptr_t destination, WriteProperty write) noexcept {
        try {
            for (const auto& pair : view->names) {
                if (const auto* property = view->properties.GetProperty(pair.first))
                    send_property(write, destination, pair.second, *property);
            }
            return 1;
        } catch (...) { return 0; }
    }
};

struct DecoratorMeshWriter {
    struct Entry { Rml::Geometry geometry; Rml::Texture texture; };
    std::vector<Entry> meshes;
    Rml::Element& element;
    Rml::Vector2f offset;
    static int add(DecoratorMeshWriter* writer, const Rml::Vertex* vertices, size_t count,
                   const int* indices, size_t index_count, const char* source, size_t length) noexcept {
        try {
            if (!writer || !vertices || count == 0 || !indices || index_count == 0 || index_count % 3 != 0) return 0;
            for (size_t i = 0; i < index_count; ++i)
                if (indices[i] < 0 || size_t(indices[i]) >= count) return 0;
            auto* manager = writer->element.GetRenderManager();
            if (!manager) return 0;
            Rml::Texture texture;
            if (length) {
                if (!source) return 0;
                const auto* document = writer->element.GetOwnerDocument();
                texture = manager->LoadTexture(Rml::String(source, length), document ? document->GetSourceURL() : "");
                const auto dimensions = texture.GetDimensions();
                if (dimensions.x <= 0 || dimensions.y <= 0) return 0;
            }
            Rml::Mesh mesh;
            mesh.vertices.assign(vertices, vertices + count);
            for (auto& vertex : mesh.vertices) vertex.position += writer->offset;
            mesh.indices.assign(indices, indices + index_count);
            auto geometry = manager->MakeGeometry(std::move(mesh));
            if (!geometry) return 0;
            writer->meshes.push_back({std::move(geometry), texture});
            return 1;
        } catch (...) { return 0; }
    }
};
struct DecoratorCallbacks {
    int64_t (*create)(int64_t, const EffectPropertyView*, decltype(&EffectPropertyView::read));
    void (*release)(int64_t);
    int (*generate)(int64_t, int32_t, float, float, float, DecoratorMeshWriter*, decltype(&DecoratorMeshWriter::add));
};

class ManagedDecorator final : public Rml::Decorator {
    const DecoratorCallbacks cb;
    const int64_t token;
    using Data = std::vector<DecoratorMeshWriter::Entry>;
public:
    ManagedDecorator(DecoratorCallbacks cb, int64_t token) : cb(cb), token(token) {}
    ~ManagedDecorator() override { cb.release(token); }
    Rml::DecoratorDataHandle GenerateElementData(Rml::Element* element, Rml::BoxArea area) const override {
        const auto box = element->GetRenderBox(area);
        const auto size = box.GetFillSize();
        DecoratorMeshWriter writer{{}, *element, box.GetFillOffset() + box.GetBorderOffset()};
        if (!cb.generate(token, int32_t(area), size.x, size.y, element->GetComputedValues().opacity(), &writer, DecoratorMeshWriter::add)
            || writer.meshes.empty()) return INVALID_DECORATORDATAHANDLE;
        return reinterpret_cast<Rml::DecoratorDataHandle>(new Data(std::move(writer.meshes)));
    }
    void ReleaseElementData(Rml::DecoratorDataHandle handle) const override { delete reinterpret_cast<Data*>(handle); }
    void RenderElement(Rml::Element* element, Rml::DecoratorDataHandle handle) const override {
        const auto offset = element->GetAbsoluteOffset(Rml::BoxArea::Border);
        for (auto& entry : *reinterpret_cast<Data*>(handle)) entry.geometry.Render(offset, entry.texture);
    }
};

class ManagedDecoratorInstancer final : public Rml::DecoratorInstancer {
    const int64_t token;
    const DecoratorCallbacks cb;
    std::vector<std::pair<Rml::PropertyId, Rml::String>> names;
public:
    ManagedDecoratorInstancer(int64_t token, DecoratorCallbacks cb, const EffectPropertyDescriptor* props, size_t count,
                              int shorthand) : token(token), cb(cb) {
        if (token <= 0 || !cb.create || !cb.release || !cb.generate || !props || count == 0 || count >= size_t(Rml::PropertyId::MaxNumIds))
            throw std::invalid_argument("Invalid managed decorator schema or callbacks.");
        Rml::String members;
        for (size_t i = 0; i < count; ++i) {
            const auto& p = props[i];
            if (!p.name || !p.value || !p.parser || !p.parameters || !*p.name || GetPropertySpecification().GetProperty(p.name)
                || !Specification::GetParser(p.parser)) throw std::invalid_argument("Invalid or duplicate decorator property or parser.");
            auto& property = RegisterProperty(p.name, p.value);
            property.AddParser(p.parser, p.parameters);
            if (property.GetDefaultValue()->unit == Rml::Unit::UNKNOWN)
                throw std::invalid_argument("Decorator parser rejected its default value.");
            names.emplace_back(property.GetId(), p.name);
            if (!members.empty()) members += ',';
            members += p.name;
        }
        if (shorthand < 0 || shorthand > int(Rml::ShorthandType::Replicate) ||
            RegisterShorthand("decorator", members, Rml::ShorthandType(shorthand)) == Rml::ShorthandId::Invalid)
            throw std::invalid_argument("Invalid decorator shorthand.");
    }
    Rml::SharedPtr<Rml::Decorator> InstanceDecorator(const Rml::String&, const Rml::PropertyDictionary& properties,
        const Rml::DecoratorInstancerInterface&) override {
        EffectPropertyView view{properties, names};
        const auto instance = cb.create(token, &view, EffectPropertyView::read);
        if (instance <= 0) return nullptr;
        try { return Rml::MakeShared<ManagedDecorator>(cb, instance); }
        catch (...) { cb.release(instance); throw; }
    }
};
} // namespace sharp
