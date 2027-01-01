#pragma once

#include "effect_instancer.hpp"
#include "decorator_resources.hpp"
#include "render_layer_stack.hpp"
#include <RmlUi/Core/Core.h>
#include <RmlUi/Core/Geometry.h>
#include <RmlUi/Core/SystemInterface.h>
#include <algorithm>
#include <cmath>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/RenderBox.h>
#include <utility>

namespace sharp {

struct DecoratorElementData {
    using Release = void (*)(uintptr_t);
    uintptr_t handle = 0;
    Release release = nullptr;

    DecoratorElementData() = default;
    DecoratorElementData(DecoratorElementData&& other) noexcept
        : handle(std::exchange(other.handle, 0)), release(other.release) {}
    ~DecoratorElementData() {
        if (handle) release(handle);
    }
};

struct DecoratorMeshWriter {
    struct Entry { Rml::Geometry geometry; Rml::Texture texture; };
    DecoratorElementData element_data;
    std::vector<Entry> meshes;
    Rml::Element& element;
    Rml::Vector2f offset;
    const std::vector<DecoratorTextureSource>& sources;

    DecoratorMeshWriter(Rml::Element& element, Rml::Vector2f offset, const std::vector<DecoratorTextureSource>& sources)
        : element(element), offset(offset), sources(sources), loaded_textures(sources.size()) {}

    static int set_element_data(DecoratorMeshWriter* writer, uintptr_t handle, DecoratorElementData::Release release) noexcept {
        if (!writer || !handle || !release || writer->element_data.handle) return 0;
        writer->element_data.handle = handle;
        writer->element_data.release = release;
        return 1;
    }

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

struct DecoratorRenderWriter {
    Rml::RenderManager& manager;
    const Rml::RenderManager* mesh_manager;
    System& system;
    RenderManagerIdentity& managers;
    const std::vector<DecoratorMeshWriter::Entry>& meshes;
    Rml::Vector2f origin;
    Rml::Rectanglei inherited_scissor;
    Rml::Matrix4f inherited_transform;
    bool changed_scissor = false;
    bool changed_transform = false;
    RenderLayerStack layer_stack{&manager, managers};
    Rml::Rectanglei filtered_scissor = Rml::Rectanglei::MakeInvalid();

    void restore() {
        // The managed finally normally closes this scope before returning to RmlUi.
        if (!layer_stack.layers.empty()) {
            restore_layer_state(this, 0);
            end_layer(this, 0);
        }
        if (changed_scissor) manager.SetScissorRegion(inherited_scissor);
        if (changed_transform) manager.SetTransform(&inherited_transform);
    }

    static int begin_filtered_layer(DecoratorRenderWriter* writer, const int64_t* filter_ids, size_t count) noexcept {
        if (!writer || writer->mesh_manager != &writer->manager || !count || !writer->layer_stack.layers.empty()) return -1;
        writer->filtered_scissor = writer->manager.GetScissorRegion();
        return RenderLayerStack::begin(&writer->layer_stack, filter_ids, count, int(Rml::BlendMode::Blend),
            RenderLayerStack::LayerMode::FilteredColor);
    }

    static int restore_layer_state(DecoratorRenderWriter* writer, int composite) noexcept {
        return RenderLayerStack::restore_layer_state(&writer->layer_stack, composite);
    }

    static int end_layer(DecoratorRenderWriter* writer, int composite) noexcept {
        return RenderLayerStack::end_layer(&writer->layer_stack, composite);
    }

    static void recover_filtered_scissor(DecoratorRenderWriter* writer) noexcept {
        // A managed SetScissor failure still advances RmlUi's state cache. Force a transition
        // after the pop so the backend receives the decorator's actual pre-layer clip again.
        auto& manager = writer->manager;
        try {
            if (writer->filtered_scissor.Valid()) manager.DisableScissorRegion();
            else manager.SetScissorRegion(Rml::Rectanglei::FromSize(manager.GetViewport()));
        } catch (...) {}
        try { manager.SetScissorRegion(writer->filtered_scissor); }
        catch (...) {} // Preserve the original render failure.
    }

    static void read_transform(const DecoratorRenderWriter* writer, float* value) noexcept {
        const auto column_major = Rml::ColumnMajorMatrix4f(writer->manager.GetState().transform);
        std::copy_n(column_major.data(), 16, value);
    }

    static int set_transform(DecoratorRenderWriter* writer, const float* value) noexcept {
        try {
            const auto matrix = Rml::Matrix4f::FromColumnMajor(value);
            writer->changed_transform = true;
            writer->manager.SetTransform(&matrix);
            return 1;
        } catch (...) { return 0; }
    }

    static int intersect_scissor(DecoratorRenderWriter* writer, int x, int y, int width, int height) noexcept {
        if (width < 0 || height < 0) return 0;
        try {
            const auto viewport = Rml::Rectanglei::FromSize(writer->manager.GetViewport());
            const auto current = viewport.IntersectIfValid(writer->manager.GetScissorRegion());
            const auto clamp = [](int64_t value, int lower, int upper) { return int(std::clamp<int64_t>(value, lower, upper)); };
            const auto requested = Rml::Rectanglei::FromCorners(
                {clamp(x, current.Left(), current.Right()), clamp(y, current.Top(), current.Bottom())},
                {clamp(int64_t(x) + width, current.Left(), current.Right()), clamp(int64_t(y) + height, current.Top(), current.Bottom())});
            writer->changed_scissor = true;
            writer->manager.SetScissorRegion(requested);
            return 1;
        } catch (...) { return 0; }
    }

    static int draw_file_texture(const DecoratorRenderWriter* writer, int index, int64_t manager_id,
                                 const char* source, size_t length, const char* definition, size_t definition_length,
                                 float x, float y) noexcept {
        return render_file_texture(writer, index, manager_id, source, length, definition, definition_length, x, y, {});
    }

    static int render_file_texture(const DecoratorRenderWriter* writer, int index, int64_t manager_id,
                                    const char* source, size_t length, const char* definition, size_t definition_length,
                                    float x, float y, const Rml::CompiledShader& shader) noexcept {
        if (!writer || writer->mesh_manager != &writer->manager || index < 0 || size_t(index) >= writer->meshes.size() ||
            !source || !length || (definition_length && !definition))
            return -1;

        const auto translation = writer->origin + Rml::Vector2f(x, y);
        if (!std::isfinite(translation.x) || !std::isfinite(translation.y)) return -1;
        try {
            const auto declaring_source = definition_length ? Rml::String(definition, definition_length) : Rml::String();
            const auto texture = writer->managers.texture(writer->system, writer->manager, manager_id,
                Rml::String(source, length), declaring_source);
            const auto dimensions = texture.GetDimensions();
            if (dimensions.x <= 0 || dimensions.y <= 0) return 0;
            writer->meshes[size_t(index)].geometry.Render(translation, texture, shader);
            return 1;
        } catch (...) { return -1; }
    }

    static int draw_callback_texture(const DecoratorRenderWriter* writer, int index, int64_t manager_id, int64_t texture_id,
                                     float x, float y) noexcept {
        return render_callback_texture(writer, index, manager_id, texture_id, x, y, {});
    }

    static int render_callback_texture(const DecoratorRenderWriter* writer, int index, int64_t manager_id, int64_t texture_id,
                                        float x, float y, const Rml::CompiledShader& shader) noexcept {
        if (!writer || writer->mesh_manager != &writer->manager || index < 0 || size_t(index) >= writer->meshes.size())
            return -1;
        const auto translation = writer->origin + Rml::Vector2f(x, y);
        if (!std::isfinite(translation.x) || !std::isfinite(translation.y)) return -1;
        try {
            // Borrow only for this draw. The retained mesh keeps its original texture.
            const auto texture = writer->managers.find_callback_texture(writer->manager, manager_id, texture_id);
            if (!texture) return -1;
            const auto dimensions = texture.GetDimensions();
            if (dimensions.x <= 0 || dimensions.y <= 0) return 0;
            writer->meshes[size_t(index)].geometry.Render(translation, texture, shader);
            return 1;
        } catch (...) { return -1; }
    }

    static int draw_shader(const DecoratorRenderWriter* writer, int index, int64_t shader_id, float x, float y) noexcept {
        if (!writer || writer->mesh_manager != &writer->manager || index < 0 || size_t(index) >= writer->meshes.size())
            return 0;
        const auto translation = writer->origin + Rml::Vector2f(x, y);
        if (!std::isfinite(translation.x) || !std::isfinite(translation.y)) return 0;
        try {
            const auto* shader = writer->managers.find_shader(writer->manager, shader_id);
            if (!shader) return 0;
            const auto& entry = writer->meshes[size_t(index)];
            entry.geometry.Render(translation, entry.texture, *shader);
            return 1;
        } catch (...) { return 0; }
    }

    static int draw(const DecoratorRenderWriter* writer, int index, float x, float y) noexcept {
        const auto translation = writer->origin + Rml::Vector2f(x, y);
        if (!std::isfinite(translation.x) || !std::isfinite(translation.y)) return 0;
        try {
            if (index == -1) {
                for (const auto& entry : writer->meshes) entry.geometry.Render(translation, entry.texture);
            } else {
                if (index < 0 || size_t(index) >= writer->meshes.size()) return 0;
                const auto& entry = writer->meshes[size_t(index)];
                entry.geometry.Render(translation, entry.texture);
            }
            return 1;
        } catch (...) { return 0; }
    }
};

// The writer and source spans are borrowed from the active managed decorator callback.
inline int draw_decorator_texture_with_shader(size_t frame, int32_t index, int64_t shader_id, int64_t manager_id,
    int64_t texture_id, const uint8_t* source, size_t length, const uint8_t* definition, size_t definition_length,
    float x, float y) noexcept {
    const auto* writer = reinterpret_cast<const DecoratorRenderWriter*>(frame);
    if (!writer || !shader_id) return -1;
    try {
        const auto* shader = writer->managers.find_shader(writer->manager, shader_id);
        if (!shader) return -1;
        if (texture_id)
            return DecoratorRenderWriter::render_callback_texture(writer, index, manager_id, texture_id, x, y, *shader);
        return DecoratorRenderWriter::render_file_texture(writer, index, manager_id, reinterpret_cast<const char*>(source),
            length, reinterpret_cast<const char*>(definition), definition_length, x, y, *shader);
    } catch (...) { return -1; }
}

struct DecoratorRenderOperations {
    decltype(&DecoratorRenderWriter::read_transform) read_transform;
    decltype(&DecoratorRenderWriter::set_transform) set_transform;
    decltype(&DecoratorRenderWriter::intersect_scissor) intersect_scissor;
    decltype(&DecoratorRenderWriter::draw) draw;
    decltype(&DecoratorRenderWriter::draw_file_texture) draw_file_texture;
    decltype(&DecoratorRenderWriter::draw_callback_texture) draw_callback_texture;
    decltype(&DecoratorRenderWriter::draw_shader) draw_shader;
    decltype(&DecoratorRenderWriter::begin_filtered_layer) begin_filtered_layer;
    decltype(&DecoratorRenderWriter::restore_layer_state) restore_layer_state;
    decltype(&DecoratorRenderWriter::end_layer) end_layer;
    decltype(&DecoratorRenderWriter::recover_filtered_scissor) recover_filtered_scissor;
};

struct DecoratorCallbacks {
    int64_t (*create)(int64_t, const EffectPropertyView*, decltype(&EffectPropertyView::read)) = nullptr;
    void (*release)(int64_t) = nullptr;
    int (*generate)(int64_t, int32_t, float, float, float, DecoratorMeshWriter*, decltype(&DecoratorMeshWriter::add),
        decltype(&DecoratorMeshWriter::set_element_data)) = nullptr;
    int64_t (*create_with_resources)(int64_t, const EffectPropertyView*, decltype(&EffectPropertyView::read),
        DecoratorResourceLookup*, decltype(&DecoratorResourceLookup::get), const DecoratorManagerOperations*) = nullptr;
    int (*generate_with_resources)(int64_t, int32_t, float, float, float, DecoratorMeshWriter*,
        decltype(&DecoratorMeshWriter::add), decltype(&DecoratorMeshWriter::add_texture),
        decltype(&DecoratorMeshWriter::get_texture_size), decltype(&DecoratorMeshWriter::set_element_data)) = nullptr;
    void (*render)(int64_t, int32_t, float, float, double, size_t, DecoratorRenderWriter*,
        const DecoratorRenderOperations*, uintptr_t) = nullptr;
};

class ManagedDecorator final : public Rml::Decorator {
    const DecoratorCallbacks cb;
    const int64_t token;
    const std::vector<DecoratorTextureSource> textures;
    System& system;
    RenderManagerIdentity& managers;
    struct Data {
        DecoratorElementData element_data;
        std::vector<DecoratorMeshWriter::Entry> meshes;
        const Rml::RenderManager* mesh_manager;
        Rml::BoxArea area;
        Rml::Vector2f size;
        bool custom_render;
    };
public:
    ManagedDecorator(DecoratorCallbacks cb, int64_t token, std::vector<DecoratorTextureSource> textures,
                     System& system, RenderManagerIdentity& managers)
        : cb(cb), token(token), textures(std::move(textures)), system(system), managers(managers) {}
    ~ManagedDecorator() override { cb.release(token); }
    Rml::DecoratorDataHandle GenerateElementData(Rml::Element* element, Rml::BoxArea area) const override {
        const auto box = element->GetRenderBox(area);
        const auto size = box.GetFillSize();
        DecoratorMeshWriter writer(*element, box.GetFillOffset() + box.GetBorderOffset(), textures);
        const float opacity = element->GetComputedValues().opacity();
        const int generated = cb.generate_with_resources
            ? cb.generate_with_resources(token, int32_t(area), size.x, size.y, opacity, &writer,
                DecoratorMeshWriter::add, DecoratorMeshWriter::add_texture, DecoratorMeshWriter::get_texture_size,
                DecoratorMeshWriter::set_element_data)
            : cb.generate(token, int32_t(area), size.x, size.y, opacity, &writer, DecoratorMeshWriter::add,
                DecoratorMeshWriter::set_element_data);
        if (!generated || (writer.meshes.empty() && !writer.element_data.handle)) return INVALID_DECORATORDATAHANDLE;
        // Uncommitted state is released by the writer; committed state follows the native per-element handle.
        return reinterpret_cast<Rml::DecoratorDataHandle>(new Data{std::move(writer.element_data), std::move(writer.meshes),
            element->GetRenderManager(), area, size, generated == 2 && cb.render});
    }
    void ReleaseElementData(Rml::DecoratorDataHandle handle) const override { delete reinterpret_cast<Data*>(handle); }
    void RenderElement(Rml::Element* element, Rml::DecoratorDataHandle handle) const override {
        const auto& data = *reinterpret_cast<const Data*>(handle);
        const auto origin = element->GetAbsoluteOffset(Rml::BoxArea::Border);
        if (!data.custom_render) {
            for (const auto& entry : data.meshes) entry.geometry.Render(origin, entry.texture);
            return;
        }
        auto* manager = element->GetRenderManager();
        if (!manager) return;
        DecoratorRenderWriter writer{*manager, data.mesh_manager, system, managers, data.meshes, origin,
            manager->GetScissorRegion(), manager->GetState().transform};
        static constexpr DecoratorRenderOperations operations{DecoratorRenderWriter::read_transform, DecoratorRenderWriter::set_transform,
            DecoratorRenderWriter::intersect_scissor, DecoratorRenderWriter::draw, DecoratorRenderWriter::draw_file_texture,
            DecoratorRenderWriter::draw_callback_texture, DecoratorRenderWriter::draw_shader,
            DecoratorRenderWriter::begin_filtered_layer, DecoratorRenderWriter::restore_layer_state, DecoratorRenderWriter::end_layer,
            DecoratorRenderWriter::recover_filtered_scissor};
        const double elapsed_time = Rml::GetSystemInterface()->GetElapsedTime();
        cb.render(token, int32_t(data.area), data.size.x, data.size.y, elapsed_time, data.meshes.size(), &writer, &operations,
            data.element_data.handle);
        // The managed trampoline captures callback errors before returning across the ABI.
        writer.restore();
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
        try { return Rml::MakeShared<ManagedDecorator>(cb, instance, std::move(resources.textures), system, managers); }
        catch (...) { cb.release(instance); throw; }
    }
};
} // namespace sharp
