#pragma once

#include "effect_instancer.hpp"
#include "decorator_resources.hpp"
#include <RmlUi/Core/Geometry.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/RenderBox.h>

namespace sharp {

struct DecoratorMeshWriter {
    struct Entry { Rml::Geometry geometry; Rml::Texture texture; };
    std::vector<Entry> meshes;
    Rml::Element& element;
    Rml::Vector2f offset;
    const std::vector<DecoratorTextureSource>& sources;

    DecoratorMeshWriter(Rml::Element& element, Rml::Vector2f offset, const std::vector<DecoratorTextureSource>& sources)
        : element(element), offset(offset), sources(sources), loaded_textures(sources.size()) {}

    static int add(DecoratorMeshWriter* writer, const Rml::Vertex* vertices, size_t count,
                   const int* indices, size_t index_count, const char* source, size_t length) noexcept {
        try {
            auto* manager = validate(writer, vertices, count, indices, index_count);
            if (!manager) return 0;
            Rml::Texture texture;
            if (length) {
                if (!source) return 0;
                const auto* document = writer->element.GetOwnerDocument();
                texture = manager->LoadTexture(Rml::String(source, length), document ? document->GetSourceURL() : "");
                const auto dimensions = texture.GetDimensions();
                if (dimensions.x <= 0 || dimensions.y <= 0) return 0;
            }
            return writer->append(*manager, vertices, count, indices, index_count, texture);
        } catch (...) { return 0; }
    }

    static int add_texture(DecoratorMeshWriter* writer, const Rml::Vertex* vertices, size_t count,
                           const int* indices, size_t index_count, size_t texture_index) noexcept {
        try {
            auto* manager = validate(writer, vertices, count, indices, index_count);
            if (!manager) return 0;
            const auto texture = writer->load(*manager, texture_index);
            if (!texture) return 0;
            return writer->append(*manager, vertices, count, indices, index_count, texture);
        } catch (...) { return 0; }
    }

    static int get_texture_size(DecoratorMeshWriter* writer, size_t texture_index, int* width, int* height) noexcept {
        try {
            if (!writer || !width || !height) return 0;
            auto* manager = writer->element.GetRenderManager();
            if (!manager) return 0;
            const auto texture = writer->load(*manager, texture_index);
            if (!texture) return 0;
            const auto dimensions = texture.GetDimensions();
            *width = dimensions.x;
            *height = dimensions.y;
            return 1;
        } catch (...) { return 0; }
    }

private:
    std::vector<Rml::Texture> loaded_textures;

    Rml::Texture load(Rml::RenderManager& manager, size_t index) {
        if (index >= sources.size()) return {};
        auto& texture = loaded_textures[index];
        if (!texture) texture = sources[index].load(manager);
        const auto dimensions = texture.GetDimensions();
        return (dimensions.x > 0 && dimensions.y > 0) ? texture : Rml::Texture{};
    }

    static Rml::RenderManager* validate(DecoratorMeshWriter* writer, const Rml::Vertex* vertices, size_t count,
                                       const int* indices, size_t index_count) noexcept {
        if (!writer || !vertices || count == 0 || !indices || index_count == 0 || index_count % 3 != 0) return nullptr;
        for (size_t i = 0; i < index_count; ++i)
            if (indices[i] < 0 || size_t(indices[i]) >= count) return nullptr;
        return writer->element.GetRenderManager();
    }

    int append(Rml::RenderManager& manager, const Rml::Vertex* vertices, size_t count,
               const int* indices, size_t index_count, Rml::Texture texture) {
        Rml::Mesh mesh;
        mesh.vertices.assign(vertices, vertices + count);
        for (auto& vertex : mesh.vertices) vertex.position += offset;
        mesh.indices.assign(indices, indices + index_count);
        auto geometry = manager.MakeGeometry(std::move(mesh));
        if (!geometry) return 0;
        meshes.push_back({std::move(geometry), texture});
        return 1;
    }
};

struct DecoratorCallbacks {
    int64_t (*create)(int64_t, const EffectPropertyView*, decltype(&EffectPropertyView::read)) = nullptr;
    void (*release)(int64_t) = nullptr;
    int (*generate)(int64_t, int32_t, float, float, float, DecoratorMeshWriter*, decltype(&DecoratorMeshWriter::add)) = nullptr;
    int64_t (*create_with_resources)(int64_t, const EffectPropertyView*, decltype(&EffectPropertyView::read),
        DecoratorResourceLookup*, decltype(&DecoratorResourceLookup::get), const DecoratorManagerOperations*) = nullptr;
    int (*generate_with_resources)(int64_t, int32_t, float, float, float, DecoratorMeshWriter*,
        decltype(&DecoratorMeshWriter::add), decltype(&DecoratorMeshWriter::add_texture),
        decltype(&DecoratorMeshWriter::get_texture_size)) = nullptr;
};

class ManagedDecorator final : public Rml::Decorator {
    const DecoratorCallbacks cb;
    const int64_t token;
    const std::vector<DecoratorTextureSource> textures;
    using Data = std::vector<DecoratorMeshWriter::Entry>;
public:
    ManagedDecorator(DecoratorCallbacks cb, int64_t token, std::vector<DecoratorTextureSource> textures)
        : cb(cb), token(token), textures(std::move(textures)) {}
    ~ManagedDecorator() override { cb.release(token); }
    Rml::DecoratorDataHandle GenerateElementData(Rml::Element* element, Rml::BoxArea area) const override {
        const auto box = element->GetRenderBox(area);
        const auto size = box.GetFillSize();
        DecoratorMeshWriter writer(*element, box.GetFillOffset() + box.GetBorderOffset(), textures);
        const float opacity = element->GetComputedValues().opacity();
        const int generated = cb.generate_with_resources
            ? cb.generate_with_resources(token, int32_t(area), size.x, size.y, opacity, &writer,
                DecoratorMeshWriter::add, DecoratorMeshWriter::add_texture, DecoratorMeshWriter::get_texture_size)
            : cb.generate(token, int32_t(area), size.x, size.y, opacity, &writer, DecoratorMeshWriter::add);
        if (!generated || writer.meshes.empty()) return INVALID_DECORATORDATAHANDLE;
        return reinterpret_cast<Rml::DecoratorDataHandle>(new Data(std::move(writer.meshes)));
    }
    void ReleaseElementData(Rml::DecoratorDataHandle handle) const override { delete reinterpret_cast<Data*>(handle); }
    void RenderElement(Rml::Element* element, Rml::DecoratorDataHandle handle) const override {
        const auto offset = element->GetAbsoluteOffset(Rml::BoxArea::Border);
        for (auto& entry : *reinterpret_cast<Data*>(handle)) entry.geometry.Render(offset, entry.texture);
    }
};

class ManagedDecoratorInstancer final : public ManagedEffectInstancer<Rml::DecoratorInstancer> {
    const int64_t token;
    const DecoratorCallbacks cb;
    System& system;
    RenderManagerIdentity& managers;
public:
    ManagedDecoratorInstancer(int64_t token, DecoratorCallbacks cb, const EffectPropertyDescriptor* props, size_t count,
                              int shorthand, System& system, RenderManagerIdentity& managers)
        : ManagedEffectInstancer("decorator", props, count, shorthand), token(token), cb(cb), system(system), managers(managers) {
        if (token <= 0 || !cb.release || (cb.create_with_resources && !cb.generate_with_resources) ||
            (!cb.create_with_resources && (!cb.create || !cb.generate)))
            throw std::invalid_argument("Invalid managed decorator callbacks.");
    }

    Rml::SharedPtr<Rml::Decorator> InstanceDecorator(const Rml::String&, const Rml::PropertyDictionary& properties,
        const Rml::DecoratorInstancerInterface& instancer_interface) override {
        EffectPropertyView view{properties, names};
        DecoratorResourceLookup resources{instancer_interface, system, managers, {}};
        static constexpr DecoratorManagerOperations manager_operations{
            DecoratorResourceLookup::manager_identity, DecoratorResourceLookup::texture_dimensions};
        const auto instance = cb.create_with_resources
            ? cb.create_with_resources(token, &view, EffectPropertyView::read, &resources, DecoratorResourceLookup::get, &manager_operations)
            : cb.create(token, &view, EffectPropertyView::read);
        if (instance <= 0) return nullptr;
        try { return Rml::MakeShared<ManagedDecorator>(cb, instance, std::move(resources.textures)); }
        catch (...) { cb.release(instance); throw; }
    }
};
} // namespace sharp
