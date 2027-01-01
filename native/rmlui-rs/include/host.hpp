#pragma once

#include "plugin.hpp"
#include "renderer_retirement.hpp"

#include <RmlUi/Core.h>
#include <RmlUi/Core/CallbackTexture.h>
#include <RmlUi/Core/FontEffect.h>
#include <RmlUi/Core/FontEngineInterface.h>
#include <RmlUi/Core/RenderInterfaceCompatibility.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/DecorationTypes.h>
#include <RmlUi/Core/Dictionary.h>
#include "event.hpp"
#include "filter_parameters.hpp"
#include "font_effects_retry.hpp"
#include "shader_parameters.hpp"
#include "styles.hpp"
#include <algorithm>
#include <cstddef>
#include <cstring>
#include <limits>
#include <memory>
#include <stdexcept>
#include <unordered_map>
#include <utility>
#include <vector>

namespace sharp {

// These layouts match the blittable types in Interop/Callbacks.cs. All pointers
// in a callback (including the mesh writer) are borrowed for that call only.
static_assert(sizeof(Rml::Vertex) == 20 && offsetof(Rml::Vertex, colour) == 8 &&
              offsetof(Rml::Vertex, tex_coord) == 12 && sizeof(int) == 4);

struct Metrics {
    int size;
    float ascent, descent, line_spacing, x_height, underline_position, underline_thickness;
    int has_ellipsis;
};

struct Effect {
    size_t fingerprint;
    Rml::Colourb colour;
    int layer, unique_texture;
};
static_assert(offsetof(Effect, unique_texture) == sizeof(size_t) + 8);

inline std::vector<Effect> describe_font_effects(const Rml::FontEffectList& effects) {
    std::vector<Effect> result;
    result.reserve(effects.size());
    for (const auto& effect : effects)
        result.push_back({effect->GetFingerprint(), effect->GetColour(), int(effect->GetLayer()), effect->HasUniqueTexture()});
    return result;
}

using AdoptFontTexture = uintptr_t (*)(int, uint64_t, int*, int*);

struct EffectGlyphInput {
    static constexpr int max_size = 4096;
    static constexpr int max_origin = 1000000;
    const uint8_t* pixels;
    size_t length;
    int bearing_x, bearing_y, advance, width, height, format;

    bool copy_view(Rml::FontGlyph& glyph) const noexcept {
        if (width < 0 || width > max_size || height < 0 || height > max_size ||
            bearing_x < -max_origin || bearing_x > max_origin || bearing_y < -max_origin || bearing_y > max_origin ||
            (format != int(Rml::ColorFormat::RGBA8) && format != int(Rml::ColorFormat::A8))) return false;
        const size_t pixel_size = format == int(Rml::ColorFormat::RGBA8) ? 4 : 1;
        if (length != size_t(width) * size_t(height) * pixel_size || (length != 0 && !pixels)) return false;

        glyph.bearing = {bearing_x, bearing_y};
        glyph.advance = advance;
        glyph.bitmap_data = pixels;
        glyph.bitmap_dimensions = {width, height};
        glyph.color_format = Rml::ColorFormat(format);
        return true;
    }
};

struct EffectGlyphPlacement {
    int x, y, width, height, uses_base_texture;

    bool matches(const EffectGlyphPlacement& other) const noexcept {
        return x == other.x && y == other.y && width == other.width && height == other.height && uses_base_texture == other.uses_base_texture;
    }

    static int measure(const Rml::FontEffect& effect, const Rml::FontGlyph& glyph, EffectGlyphPlacement& result) {
        const bool unique_texture = effect.HasUniqueTexture();
        const Rml::Vector2i glyph_origin(glyph.bearing.x, -glyph.bearing.y);
        Rml::Vector2i origin = unique_texture ? Rml::Vector2i(0, 0) : glyph_origin;
        Rml::Vector2i dimensions = glyph.bitmap_dimensions;
        // Match FontFaceLayer: unique atlases apply bearing after metrics, while shared ones adjust the base box.
        if (!effect.GetGlyphMetrics(origin, dimensions, glyph)) return 0;
        if (!unique_texture) dimensions = glyph.bitmap_dimensions;
        if (dimensions.x < 0 || dimensions.x > EffectGlyphInput::max_size ||
            dimensions.y < 0 || dimensions.y > EffectGlyphInput::max_size) return -1;
        if (!dimensions.x || !dimensions.y) return 0;

        const int64_t x = int64_t(origin.x) + (unique_texture ? glyph_origin.x : 0);
        const int64_t y = int64_t(origin.y) + (unique_texture ? glyph_origin.y : 0);
        if (x < -EffectGlyphInput::max_origin || x > EffectGlyphInput::max_origin ||
            y < -EffectGlyphInput::max_origin || y > EffectGlyphInput::max_origin) return -1;
        result = {int(x), int(y), dimensions.x, dimensions.y, !unique_texture};
        return 1;
    }
};

struct TextRun {
    uintptr_t face;
    const char* text;
    size_t length;
    const char* language;
    int direction, kerning;
    float spacing;

    TextRun(uintptr_t face, Rml::StringView text, const Rml::TextShapingContext& context)
        : face(face), text(text.begin()), length(text.size()), language(context.language.c_str()),
          direction(int(context.text_direction)), kerning(int(context.font_kerning)), spacing(context.letter_spacing) {}
};

struct FontRendererAssociation {
    Rml::RenderManager* manager = nullptr;
    Rml::RenderInterface* backend = nullptr;
};

inline auto find_font_renderer(const std::vector<FontRendererAssociation>& renderers, const Rml::RenderManager& manager) {
    return std::find_if(renderers.begin(), renderers.end(), [&](const auto& entry) { return entry.manager == &manager; });
}

struct MeshWriter {
    using TextureSources = std::unordered_map<uint64_t, Rml::CallbackTextureSource>;
    Rml::RenderManager& renderer;
    Rml::TexturedMeshList& meshes;
    TextureSources& atlases;
    TextureSources& callback_textures;
    AdoptFontTexture adopt_texture;
    const std::vector<FontRendererAssociation>& renderer_managers;
    const Rml::FontEffectList* font_effects;
    bool discard = false;

    void append(const Rml::Vertex* vertices, size_t count, const int* indices, size_t index_count, Rml::Texture texture) {
        Rml::TexturedMesh result;
        result.mesh.vertices.assign(vertices, vertices + count);
        result.mesh.indices.assign(indices, indices + index_count);
        result.texture = texture;
        meshes.push_back(std::move(result));
    }

    static int submit(MeshWriter* writer, const Rml::Vertex* vertices, size_t count, const int* indices,
                      size_t index_count, const char* texture, size_t length) noexcept {
        // Managed Add only submits nonempty triangles. An empty submission reports a failed GenerateText callback.
        if (index_count == 0) {
            writer->discard = true;
            return 1;
        }
        try {
            Rml::Texture result;
            if (length)
                result = writer->renderer.LoadTexture(Rml::String(texture, length));
            writer->append(vertices, count, indices, index_count, result);
            return 1;
        } catch (...) {
            return 0;
        }
    }

    static int submit_atlas(MeshWriter* writer, const Rml::Vertex* vertices, size_t count, const int* indices, size_t index_count,
                            uint64_t id, const uint8_t* pixels, size_t length, int width, int height) noexcept {
        try {
            auto atlas = writer->atlases.find(id);
            if (atlas == writer->atlases.end()) {
                const auto data = Rml::MakeShared<Rml::Vector<Rml::byte>>(pixels, pixels + length);
                const Rml::Vector2i dimensions(width, height);
                atlas = writer->atlases.try_emplace(id, [data, dimensions](const Rml::CallbackTextureInterface& texture) {
                    return texture.GenerateTexture({data->data(), data->size()}, dimensions);
                }).first;
            }
            writer->append(vertices, count, indices, index_count, atlas->second.GetTexture(writer->renderer));
            return 1;
        } catch (...) {
            return 0;
        }
    }

    static int submit_callback_texture(MeshWriter* writer, const Rml::Vertex* vertices, size_t count, const int* indices,
                                       size_t index_count, uint64_t id, int capture_layer) noexcept {
        try {
            const auto create = writer->adopt_texture;
            const auto* renderer_managers = &writer->renderer_managers;
            // Return success with an empty handle on a transient failure. The upstream database
            // otherwise marks the source permanently failed, including across ReleaseTextures.
            auto source = writer->callback_textures.try_emplace(id, [create, renderer_managers, id, capture_layer](const Rml::CallbackTextureInterface& texture) {
                auto& manager = texture.GetRenderManager();
                if (capture_layer) {
                    const auto clip = manager.GetScissorRegion();
                    if (clip.Valid() && clip.Width() > 0 && clip.Height() > 0)
                        texture.SaveLayerAsTexture();
                } else {
                    const auto renderer = find_font_renderer(*renderer_managers, manager);
                    if (renderer != renderer_managers->end() && renderer->backend) {
                        const int renderer_id = int(renderer - renderer_managers->begin());
                        Rml::Vector2i dimensions(0, 0);
                        if (const auto handle = create(renderer_id, id, &dimensions.x, &dimensions.y)) {
                            if (dimensions.x > 0 && dimensions.y > 0)
                                texture.SetTextureHandle(handle, dimensions);
                            else
                                renderer->backend->ReleaseTexture(handle);
                        }
                    }
                }
                return true;
            }).first;
            writer->append(vertices, count, indices, index_count, source->second.GetTexture(writer->renderer));
            return 1;
        } catch (...) {
            return 0;
        }
    }

    static int evaluate_glyph(MeshWriter* writer, size_t index, const EffectGlyphInput* input, const EffectGlyphPlacement* expected,
                              EffectGlyphPlacement* result, int stride, uint8_t* destination, size_t length) noexcept {
        try {
            const auto* effects = writer->font_effects;
            if (!effects || index >= effects->size() || !input || !(*effects)[index]) return -1;
            Rml::FontGlyph glyph;
            if (!input->copy_view(glyph)) return -1;
            if (!input->length) return 0;

            const auto& effect = *(*effects)[index];
            EffectGlyphPlacement measured{};
            const int status = EffectGlyphPlacement::measure(effect, glyph, measured);
            if (status != 1) return status;
            if (!expected) {
                if (!result) return -1;
                *result = measured;
                return 1;
            }

            const int row_bytes = measured.width * 4;
            if (measured.uses_base_texture || !measured.matches(*expected) || stride < row_bytes || !destination) return -1;
            const uint64_t required = uint64_t(measured.height - 1) * uint64_t(stride) + uint64_t(row_bytes);
            // Upstream effects index destination pixels using signed ints.
            if (required > uint64_t((std::numeric_limits<int>::max)()) || length != required) return -1;
            const auto clear = [&] {
                for (int row = 0; row < measured.height; ++row)
                    std::memset(destination + size_t(row) * size_t(stride), 0, size_t(row_bytes));
            };
            clear();
            try {
                effect.GenerateGlyphTexture(destination, {measured.width, measured.height}, stride, glyph);
            } catch (...) {
                clear();
                return -1;
            }
            return 1;
        } catch (...) {
            return -1;
        }
    }
};

using ReadEffectParameters = int (*)(const Rml::Dictionary*, uintptr_t, int (*)(uintptr_t, const VariantData*, size_t));

inline int read_effect_parameters(const Rml::Dictionary* parameters, uintptr_t destination,
                                  int (*write)(uintptr_t, const VariantData*, size_t)) noexcept {
    if (!parameters || !write) return 0;
    try {
        const auto values = named_values(*parameters);
        return write(destination, values.data(), values.size());
    } catch (...) { return 0; }
}

static_assert(sizeof(FilterParameters) == 20 && offsetof(FilterParameters, color) == 8 && offsetof(FilterParameters, offset) == 12);
static_assert(sizeof(ColorStop) == 8 && offsetof(ColorStop, color) == 4);
struct EffectCallbacks {
    void (*clip_enable)(int, int);
    void (*clip_render)(int, int, const Rml::Vertex*, size_t, const int*, size_t, float, float);
    uintptr_t (*push_layer)(int);
    void (*composite_layers)(int, uintptr_t, uintptr_t, int, const uintptr_t*, size_t);
    void (*pop_layer)(int);
    uintptr_t (*save_texture)(int);
    uintptr_t (*save_mask)(int);
    uintptr_t (*compile_filter)(int, const char*, const FilterParameters*, const Rml::Dictionary*, ReadEffectParameters);
    void (*release_filter)(int, uintptr_t);
    uintptr_t (*compile_shader)(int, const char*, const ShaderParameters*, const Rml::Dictionary*, ReadEffectParameters);
    void (*render_shader)(int, uintptr_t, const Rml::Vertex*, size_t, const int*, size_t, float, float, uintptr_t, double);
    void (*release_shader)(int, uintptr_t);
};

struct Callbacks {
    uint64_t abi_version;
    uint64_t use_text_input;
    PluginEvent plugin_event;
    void (*text_input)(const char*, int64_t, int);
    int (*event)(uint64_t, const EventData*);
    int (*read_dictionary)(uintptr_t, void*, decltype(&VariantData::insert));
    int (*read_variant)(uintptr_t, void*, decltype(&VariantData::assign));
    int (*write_values)(uintptr_t, const VariantData*, size_t);
    WriteProperty write_style_property;
    int (*data_event)(int64_t, const EventData*, const VariantData*, size_t);
    int (*data_transform)(int64_t, const VariantData*, size_t, void*, decltype(&VariantData::assign));
    void (*draw)(int, const Rml::Vertex*, size_t, const int*, size_t, float, float, uintptr_t);
    uintptr_t (*load_texture)(int, const char*, int*, int*);
    uintptr_t (*generate_texture)(int, const uint8_t*, size_t, int, int);
    void (*release_texture)(int, uintptr_t);
    void (*scissor)(int, int, int, int, int, int);
    void (*transform)(int, const float*);
    void (*font_lifecycle)(int);
    int (*load_font)(const char*, const uint8_t*, size_t, int, const char*, int, int, int);
    uintptr_t (*resolve)(const char*, int, int, int);
    int (*effects)(uintptr_t, const Effect*, size_t, uintptr_t*);
    void (*metrics)(uintptr_t, Metrics*);
    int (*measure)(const TextRun*, uint32_t);
    int (*generate)(const TextRun*, uintptr_t, float, float, const Rml::ColourbPremultiplied*, float,
                    MeshWriter*, decltype(&MeshWriter::submit), decltype(&MeshWriter::submit_atlas),
                    decltype(&MeshWriter::submit_callback_texture),
                    const Effect*, size_t, decltype(&MeshWriter::evaluate_glyph), int);
    AdoptFontTexture adopt_font_texture;
    int (*version)(uintptr_t);
    int (*create_renderer)(int, Rml::RenderInterface**, int*);
    using WriteBytes = int (*)(void*, const uint8_t*, size_t);
    uintptr_t (*open_file)(const char*);
    void (*close_file)(uintptr_t);
    size_t (*read_file)(uintptr_t, void*, size_t);
    int (*seek_file)(uintptr_t, int64_t, int);
    size_t (*tell_file)(uintptr_t);
    size_t (*length_file)(uintptr_t);
    int (*load_file)(const char*, void*, WriteBytes);
    double (*elapsed_time)();
    int (*translate)(const char*, void*, WriteBytes);
    int (*join_path)(const char*, const char*, void*, WriteBytes);
    int (*log)(int, const char*);
    void (*cursor)(const char*);
    void (*copy_text)(const char*);
    int (*paste_text)(void*, WriteBytes);
    void (*keyboard)(int, float, float, float);
    int (*read_property)(int64_t, int, void*, WriteBytes, double*, int*);
    int (*write_property)(int64_t, int, const char*, double, int);
    int (*list_size)(int64_t);
    EffectCallbacks render_effects;
    struct {
        int (*compile)(int, const Rml::Vertex*, size_t, const int*, size_t, uintptr_t*);
        void (*render)(int, uintptr_t, float, float, uintptr_t);
        void (*release)(int, uintptr_t);
        void (*render_clip)(int, int, uintptr_t, float, float);
        void (*render_shader)(int, uintptr_t, uintptr_t, float, float, uintptr_t, double);
        int (*compile_legacy)(int, const Rml::Vertex*, int, const int*, int, uintptr_t, uintptr_t*);
        void (*render_legacy)(int, uintptr_t, float, float);
        void (*release_legacy)(int, uintptr_t);
    } geometry;
};

// A scoped layer request can fail before the backend has a target to pop.
// RmlUi still records a zero stack entry, so discard that entry without popping
// the enclosing managed renderer target.
inline thread_local bool discard_empty_custom_layer = false;

// Capability bits returned by the managed create_renderer callback.
enum class RendererCapability : int { Compile = 1, ClipMask = 2, Shader = 4, Layers = 8, Legacy = 16 };

// The compatibility adapter owns converted CPU meshes and per-texture variants.
class LegacyRenderer final : public Rml::RenderInterfaceCompatibility {
    const Callbacks& cb;
    const int id;
    const bool compile_geometry;
    bool compile_failed = false;
    bool enabled = false;
    int left = 0, top = 0, width = 0, height = 0;

public:
    LegacyRenderer(const Callbacks& cb, int id, bool compile_geometry)
        : cb(cb), id(id), compile_geometry(compile_geometry) {}

    uintptr_t CompileGeometry(Rml::Vertex* vertices, int count, int* indices, int index_count,
                              Rml::TextureHandle texture) override {
        if (!compile_geometry)
            return Rml::RenderInterfaceCompatibility::CompileGeometry(vertices, count, indices, index_count, texture);
        uintptr_t handle = 0;
        compile_failed = !cb.geometry.compile_legacy(id, vertices, count, indices, index_count, texture, &handle);
        return compile_failed ? 0 : handle;
    }
    void RenderCompiledGeometry(uintptr_t geometry, const Rml::Vector2f& offset) override {
        cb.geometry.render_legacy(id, geometry, offset.x, offset.y);
    }
    void ReleaseCompiledGeometry(uintptr_t geometry) override {
        cb.geometry.release_legacy(id, geometry);
    }
    void RenderGeometry(Rml::Vertex* vertices, int count, int* indices, int index_count,
                        Rml::TextureHandle texture, const Rml::Vector2f& offset) override {
        // Core immediately calls this fallback after a zero handle. Only a declined
        // compilation should draw, never a captured exception.
        if (std::exchange(compile_failed, false)) return;
        cb.draw(id, vertices, count, indices, index_count, offset.x, offset.y, texture);
    }
    bool LoadTexture(Rml::TextureHandle& texture, Rml::Vector2i& size, const Rml::String& source) override {
        if (source.empty()) return false;
        texture = cb.load_texture(id, source.c_str(), &size.x, &size.y);
        return texture != 0;
    }
    bool GenerateTexture(Rml::TextureHandle& texture, const Rml::byte* data, const Rml::Vector2i& size) override {
        texture = cb.generate_texture(id, data, size_t(size.x) * size_t(size.y) * 4, size.x, size.y);
        return texture != 0;
    }
    void ReleaseTexture(Rml::TextureHandle texture) override { cb.release_texture(id, texture); }
    void EnableScissorRegion(bool enable) override {
        enabled = enable;
        cb.scissor(id, enabled, left, top, width, height);
    }
    void SetScissorRegion(int x, int y, int w, int h) override {
        left = x;
        top = y;
        width = w;
        height = h;
        if (enabled) cb.scissor(id, true, left, top, width, height);
    }
    void SetTransform(const Rml::Matrix4f* transform) override {
        cb.transform(id, transform ? transform->data() : nullptr);
    }
};

class Renderer final : public Rml::RenderInterface {
    // RmlUi guarantees immutable storage until ReleaseGeometry.
    struct Geometry {
        Rml::Span<const Rml::Vertex> vertices;
        Rml::Span<const int> indices;
        uintptr_t handle = 0;
    };
    const Callbacks& cb;
    const int id;
    const int capabilities;
    Rml::Rectanglei clip = Rml::Rectanglei::FromSize({0, 0});
    bool enabled = false;

    bool supports(RendererCapability capability) const { return (capabilities & int(capability)) != 0; }

public:
    Renderer(const Callbacks& cb, int id, int capabilities)
        : cb(cb), id(id), capabilities(capabilities) {}

    uintptr_t CompileGeometry(Rml::Span<const Rml::Vertex> v, Rml::Span<const int> i) override {
        auto geometry = std::make_unique<Geometry>(Geometry{v, i});
        // A callback error returns no native handle, so the render manager can retry compilation.
        if (supports(RendererCapability::Compile) &&
            !cb.geometry.compile(id, v.data(), v.size(), i.data(), i.size(), &geometry->handle))
            return 0;
        return reinterpret_cast<uintptr_t>(geometry.release());
    }
    void RenderGeometry(uintptr_t geometry, Rml::Vector2f offset, uintptr_t texture) override {
        const auto& g = *reinterpret_cast<const Geometry*>(geometry);
        if (g.handle)
            cb.geometry.render(id, g.handle, offset.x, offset.y, texture);
        else
            cb.draw(id, g.vertices.data(), g.vertices.size(), g.indices.data(), g.indices.size(), offset.x, offset.y, texture);
    }
    void ReleaseGeometry(uintptr_t geometry) override {
        std::unique_ptr<Geometry> g(reinterpret_cast<Geometry*>(geometry));
        if (g && g->handle) cb.geometry.release(id, g->handle);
    }

    uintptr_t LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        if (source.empty()) return 0;
        return cb.load_texture(id, source.c_str(), &size.x, &size.y);
    }
    uintptr_t GenerateTexture(Rml::Span<const Rml::byte> data, Rml::Vector2i size) override {
        return cb.generate_texture(id, data.data(), data.size(), size.x, size.y);
    }
    void ReleaseTexture(uintptr_t texture) override { cb.release_texture(id, texture); }
    void EnableScissorRegion(bool enable) override {
        enabled = enable;
        cb.scissor(id, enabled, clip.Left(), clip.Top(), clip.Width(), clip.Height());
    }
    void SetScissorRegion(Rml::Rectanglei region) override {
        clip = region;
        if (enabled)
            EnableScissorRegion(true);
    }
    void SetTransform(const Rml::Matrix4f* transform) override {
        cb.transform(id, transform ? transform->data() : nullptr);
    }
    void EnableClipMask(bool enable) override { cb.render_effects.clip_enable(id, enable); }
    void RenderToClipMask(Rml::ClipMaskOperation operation, uintptr_t geometry, Rml::Vector2f translation) override {
        const auto& g = *reinterpret_cast<const Geometry*>(geometry);
        if (g.handle && supports(RendererCapability::ClipMask))
            cb.geometry.render_clip(id, int(operation), g.handle, translation.x, translation.y);
        else
            cb.render_effects.clip_render(id, int(operation), g.vertices.data(), g.vertices.size(),
                                          g.indices.data(), g.indices.size(), translation.x, translation.y);
    }
    uintptr_t PushLayer() override { return cb.render_effects.push_layer(id); }
    void CompositeLayers(uintptr_t source, uintptr_t destination, Rml::BlendMode blend, Rml::Span<const Rml::CompiledFilterHandle> filters) override {
        cb.render_effects.composite_layers(id, source, destination, int(blend), filters.data(), filters.size());
    }
    void PopLayer() override {
        if (!discard_empty_custom_layer) cb.render_effects.pop_layer(id);
    }
    uintptr_t SaveLayerAsTexture() override { return cb.render_effects.save_texture(id); }
    uintptr_t SaveLayerAsMaskImage() override { return cb.render_effects.save_mask(id); }
    uintptr_t CompileFilter(const Rml::String& name, const Rml::Dictionary& values) override {
        const auto p = project_filter_parameters(name, values);
        return cb.render_effects.compile_filter(id, name.c_str(), &p, &values, read_effect_parameters);
    }
    void ReleaseFilter(uintptr_t filter) override { cb.render_effects.release_filter(id, filter); }
    uintptr_t CompileShader(const Rml::String& name, const Rml::Dictionary& values) override {
        ShaderProjection projected;
        if (!projected.read(name, values)) return 0;
        const auto p = projected.parameters();
        return cb.render_effects.compile_shader(id, name.c_str(), &p, &values, read_effect_parameters);
    }
    void RenderShader(uintptr_t shader, uintptr_t geometry, Rml::Vector2f translation, uintptr_t texture) override {
        const auto& g = *reinterpret_cast<const Geometry*>(geometry);
        const auto elapsed_time = Rml::GetSystemInterface()->GetElapsedTime();
        if (g.handle && supports(RendererCapability::Shader))
            cb.geometry.render_shader(id, shader, g.handle, translation.x, translation.y, texture, elapsed_time);
        else
            cb.render_effects.render_shader(id, shader, g.vertices.data(), g.vertices.size(), g.indices.data(), g.indices.size(),
                                            translation.x, translation.y, texture, elapsed_time);
    }
    void ReleaseShader(uintptr_t shader) override { cb.render_effects.release_shader(id, shader); }
};

class Fonts final : public Rml::FontEngineInterface {
    using Style = Rml::Style::FontStyle;
    using Weight = Rml::Style::FontWeight;
    const Callbacks& cb;
    struct FaceData {
        Rml::FontMetrics metrics{};
        int managed_version = 0;
        int geometry_version = -1;
        bool retry_geometry = false;
        std::vector<uintptr_t> effect_configurations;
    };
    struct PreparedEffects {
        uintptr_t face, managed_handle;
        Rml::FontEffectList effects;
        std::vector<Effect> summaries;
    };
    // RmlUi borrows metrics by const reference. Map entries stay put across rehashes.
    std::unordered_map<uintptr_t, FaceData> faces;
    std::unordered_map<uintptr_t, PreparedEffects> prepared_effects;
    uintptr_t next_effect_configuration = 0;
    std::vector<FontRendererAssociation> renderer_managers;
    MeshWriter::TextureSources atlases, callback_textures;
    int next_geometry_version = 0;

public:
    explicit Fonts(const Callbacks& cb) : cb(cb) {}
    void prepare_renderer(int id) {
        if (size_t(id) >= renderer_managers.size()) renderer_managers.resize(size_t(id) + 1);
    }
    void associate_renderer(int id, Rml::RenderManager& manager, Rml::RenderInterface* backend) {
        // A newly created manager can reuse a previous manager's address.
        for (auto& previous : renderer_managers) {
            if (previous.manager == &manager) previous = {};
        }
        renderer_managers[size_t(id)] = {&manager, backend};
    }
    void forget_unused_renderers() {
        for (auto& renderer : renderer_managers) {
            if (!renderer.manager) continue;
            bool used = false;
            for (int i = 0; i < Rml::GetNumContexts(); ++i) {
                if (&Rml::GetContext(i)->GetRenderManager() == renderer.manager) {
                    used = true;
                    break;
                }
            }
            if (!used) renderer = {};
        }
    }
    size_t visit_renderer_atlases(Rml::RenderManager& manager, bool release) {
        size_t count = 0;
        for (auto& atlas : atlases)
            count += Rml::SharpFontAtlasAccess::VisitSource(atlas.second, manager, release);
        for (auto& texture : callback_textures)
            count += Rml::SharpFontAtlasAccess::VisitSource(texture.second, manager, release);
        if (release)
            for (auto& renderer : renderer_managers)
                if (renderer.manager == &manager) renderer = {};
        return count;
    }
    void Initialize() override { cb.font_lifecycle(0); }
    void Shutdown() override {
        // RmlUi destroys the render managers after this callback.
        atlases.clear();
        callback_textures.clear();
        renderer_managers.clear();
        prepared_effects.clear();
        cb.font_lifecycle(1);
    }
    void ReleaseFontResources() override {
        atlases.clear();
        callback_textures.clear();
        prepared_effects.clear();
        faces.clear();
        cb.font_lifecycle(2);
    }
    bool LoadFontFace(const Rml::String& path, int index, bool fallback, Weight weight) override {
        return cb.load_font(path.c_str(), nullptr, 0, index, nullptr, 0, int(weight), fallback) != 0;
    }
    bool LoadFontFace(const Rml::String& path, int index, const Rml::String& family, Style style,
                      Weight weight, bool fallback) override {
        return cb.load_font(path.c_str(), nullptr, 0, index, family.c_str(), int(style), int(weight), fallback) != 0;
    }
    bool LoadFontFace(Rml::Span<const Rml::byte> data, int index, const Rml::String& family,
                      Style style, Weight weight, bool fallback) override {
        return cb.load_font(nullptr, data.data(), data.size(), index, family.c_str(), int(style), int(weight), fallback) != 0;
    }
    uintptr_t GetFontFaceHandle(const Rml::String& family, Style style, Weight weight, int size) override {
        return cb.resolve(family.c_str(), int(style), int(weight), size);
    }
    uintptr_t PrepareFontEffects(uintptr_t face, const Rml::FontEffectList& effects) override {
        auto result = describe_font_effects(effects);
        uintptr_t managed_handle = 0;
        if (!cb.effects(face, result.data(), result.size(), &managed_handle)) return font_effects_retry;
        if (!managed_handle) return 0;

        // A managed engine can use the same handle for several lists. Native text geometry must distinguish the lists.
        auto& configurations = faces[face].effect_configurations;
        for (const auto native_handle : configurations) {
            const auto& config = prepared_effects.at(native_handle);
            if (config.managed_handle == managed_handle && config.effects == effects) return native_handle;
        }
        if (next_effect_configuration == font_effects_retry - 1)
            throw std::overflow_error("Too many prepared font effect configurations.");
        const auto native_handle = ++next_effect_configuration;
        const auto created = prepared_effects.emplace(native_handle, PreparedEffects{face, managed_handle, effects, std::move(result)}).first;
        try {
            configurations.push_back(native_handle);
        } catch (...) {
            prepared_effects.erase(created);
            throw;
        }
        return native_handle;
    }
    const Rml::FontMetrics& GetFontMetrics(uintptr_t face) override {
        Metrics value{};
        cb.metrics(face, &value);
        return faces[face].metrics = {value.size, value.ascent, value.descent, value.line_spacing, value.x_height,
                                      value.underline_position, value.underline_thickness, value.has_ellipsis != 0};
    }
    int GetStringWidth(uintptr_t face, Rml::StringView text, const Rml::TextShapingContext& context,
                       Rml::Character prior) override {
        const TextRun run(face, text, context);
        return cb.measure(&run, uint32_t(prior));
    }
    int GenerateString(Rml::RenderManager& manager, uintptr_t face, uintptr_t effects, Rml::StringView text,
                       Rml::Vector2f position, Rml::ColourbPremultiplied colour, float opacity,
                       const Rml::TextShapingContext& context, Rml::TexturedMeshList& meshes) override {
        const TextRun run(face, text, context);
        const auto found = prepared_effects.find(effects);
        const auto* config = found != prepared_effects.end() && found->second.face == face ? &found->second : nullptr;
        // ElementText passes one mesh list across all lines. Keep previous successful runs intact.
        const auto first_mesh = meshes.size();
        MeshWriter writer{manager, meshes, atlases, callback_textures, cb.adopt_font_texture, renderer_managers, config ? &config->effects : nullptr};
        const auto renderer = find_font_renderer(renderer_managers, manager);
        int renderer_id = renderer == renderer_managers.end() ? -1 : int(renderer - renderer_managers.begin());
        // Lua creates contexts through Core directly, always using the default render interface.
        // Register it before the first mesh so its lazy texture callback observes the same slot.
        if (renderer_id < 0 && (renderer_managers.empty() || !renderer_managers.front().manager)) {
            prepare_renderer(0);
            associate_renderer(0, manager, Rml::GetRenderInterface());
            renderer_id = 0;
        }
        const int width = cb.generate(&run, config ? config->managed_handle : 0, position.x, position.y, &colour, opacity, &writer,
                                      MeshWriter::submit, MeshWriter::submit_atlas, MeshWriter::submit_callback_texture,
                                      config ? config->summaries.data() : nullptr,
                                      config ? config->summaries.size() : 0, MeshWriter::evaluate_glyph, renderer_id);
        if (writer.discard) {
            meshes.resize(first_mesh);
            faces[face].retry_geometry = true;
        }
        return width;
    }
    int GetVersion(uintptr_t face) override {
        const int version = cb.version(face);
        auto& data = faces[face];
        if (data.geometry_version == -1 || data.retry_geometry || data.managed_version != version) {
            data.managed_version = version;
            data.retry_geometry = false;
            // Text decorators compare only the version, even if the native face handle changes.
            data.geometry_version = next_geometry_version;
            next_geometry_version = next_geometry_version == (std::numeric_limits<int>::max)() ? 0 : next_geometry_version + 1;
        }
        return data.geometry_version;
    }
};
} // namespace sharp
