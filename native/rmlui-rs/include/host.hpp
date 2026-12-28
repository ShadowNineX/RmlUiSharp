#pragma once

#include "plugin.hpp"

#include <RmlUi/Core.h>
#include <RmlUi/Core/CallbackTexture.h>
#include <RmlUi/Core/FontEffect.h>
#include <RmlUi/Core/FontEngineInterface.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/DecorationTypes.h>
#include <RmlUi/Core/Dictionary.h>
#include "event.hpp"
#include "filter_parameters.hpp"
#include "styles.hpp"
#include <cstddef>
#include <cstring>
#include <limits>
#include <stdexcept>
#include <unordered_map>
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
    int layer;
};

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

struct MeshWriter {
    using Atlases = std::unordered_map<uint64_t, Rml::CallbackTextureSource>;
    Rml::RenderManager& renderer;
    Rml::TexturedMeshList& meshes;
    Atlases& atlases;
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

    static int evaluate_glyph(MeshWriter* writer, size_t index, const EffectGlyphInput* input, const EffectGlyphPlacement* expected,
                              EffectGlyphPlacement* result, uint8_t* destination, size_t length) noexcept {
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

            const int stride = measured.width * 4;
            if (measured.uses_base_texture || !measured.matches(*expected) ||
                length != size_t(stride) * size_t(measured.height) || !destination) return -1;
            std::memset(destination, 0, length);
            effect.GenerateGlyphTexture(destination, {measured.width, measured.height}, stride, glyph);
            return 1;
        } catch (...) {
            return -1;
        }
    }
};

using ReadFilterParameters = int (*)(const Rml::Dictionary*, uintptr_t, int (*)(uintptr_t, const VariantData*, size_t));

inline int read_filter_parameters(const Rml::Dictionary* parameters, uintptr_t destination,
                                  int (*write)(uintptr_t, const VariantData*, size_t)) noexcept {
    if (!parameters || !write) return 0;
    try {
        const auto values = named_values(*parameters);
        return write(destination, values.data(), values.size());
    } catch (...) { return 0; }
}

struct ColorStop {
    float position;
    Rml::ColourbPremultiplied color;
};
static_assert(sizeof(FilterParameters) == 20 && offsetof(FilterParameters, color) == 8 && offsetof(FilterParameters, offset) == 12);
static_assert(sizeof(ColorStop) == 8 && offsetof(ColorStop, color) == 4);
struct ShaderParameters {
    int repeating;
    Rml::Vector2f p0, p1, center, radius;
    float angle;
    const char* value;
    Rml::Vector2f dimensions;
    const ColorStop* stops;
    size_t stop_count;
};
struct EffectCallbacks {
    void (*clip_enable)(int, int);
    void (*clip_render)(int, int, const Rml::Vertex*, size_t, const int*, size_t, float, float);
    uintptr_t (*push_layer)(int);
    void (*composite_layers)(int, uintptr_t, uintptr_t, int, const uintptr_t*, size_t);
    void (*pop_layer)(int);
    uintptr_t (*save_texture)(int);
    uintptr_t (*save_mask)(int);
    uintptr_t (*compile_filter)(int, const char*, const FilterParameters*, const Rml::Dictionary*, ReadFilterParameters);
    void (*release_filter)(int, uintptr_t);
    uintptr_t (*compile_shader)(int, const char*, const ShaderParameters*);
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
    uintptr_t (*effects)(uintptr_t, const Effect*, size_t);
    void (*metrics)(uintptr_t, Metrics*);
    int (*measure)(const TextRun*, uint32_t);
    int (*generate)(const TextRun*, uintptr_t, float, float, const Rml::ColourbPremultiplied*, float,
                    MeshWriter*, decltype(&MeshWriter::submit), decltype(&MeshWriter::submit_atlas),
                    const Effect*, size_t, decltype(&MeshWriter::evaluate_glyph));
    int (*version)(uintptr_t);
    int (*create_renderer)(int, Rml::RenderInterface**);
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
};

class Renderer final : public Rml::RenderInterface {
    // RmlUi guarantees immutable storage until ReleaseGeometry.
    struct Geometry {
        Rml::Span<const Rml::Vertex> vertices;
        Rml::Span<const int> indices;
    };
    const Callbacks& cb;
    const int id;
    Rml::Rectanglei clip = Rml::Rectanglei::FromSize({0, 0});
    bool enabled = false;

public:
    Renderer(const Callbacks& cb, int id) : cb(cb), id(id) {}

    uintptr_t CompileGeometry(Rml::Span<const Rml::Vertex> v, Rml::Span<const int> i) override {
        return reinterpret_cast<uintptr_t>(new Geometry{v, i});
    }
    void RenderGeometry(uintptr_t geometry, Rml::Vector2f offset, uintptr_t texture) override {
        const auto& g = *reinterpret_cast<const Geometry*>(geometry);
        cb.draw(id, g.vertices.data(), g.vertices.size(), g.indices.data(), g.indices.size(), offset.x, offset.y, texture);
    }
    void ReleaseGeometry(uintptr_t geometry) override { delete reinterpret_cast<Geometry*>(geometry); }

    uintptr_t LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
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
        cb.render_effects.clip_render(id, int(operation), g.vertices.data(), g.vertices.size(), g.indices.data(), g.indices.size(), translation.x, translation.y);
    }
    uintptr_t PushLayer() override { return cb.render_effects.push_layer(id); }
    void CompositeLayers(uintptr_t source, uintptr_t destination, Rml::BlendMode blend, Rml::Span<const Rml::CompiledFilterHandle> filters) override {
        cb.render_effects.composite_layers(id, source, destination, int(blend), filters.data(), filters.size());
    }
    void PopLayer() override { cb.render_effects.pop_layer(id); }
    uintptr_t SaveLayerAsTexture() override { return cb.render_effects.save_texture(id); }
    uintptr_t SaveLayerAsMaskImage() override { return cb.render_effects.save_mask(id); }
    uintptr_t CompileFilter(const Rml::String& name, const Rml::Dictionary& values) override {
        const auto p = project_filter_parameters(name, values);
        return cb.render_effects.compile_filter(id, name.c_str(), &p, &values, read_filter_parameters);
    }
    void ReleaseFilter(uintptr_t filter) override { cb.render_effects.release_filter(id, filter); }
    uintptr_t CompileShader(const Rml::String& name, const Rml::Dictionary& values) override {
        auto value = Rml::Get(values, "value", Rml::String());
        std::vector<ColorStop> stops;
        auto it = values.find("color_stop_list");
        if (it != values.end() && it->second.GetType() == Rml::Variant::COLORSTOPLIST) {
            const auto& list = it->second.GetReference<Rml::ColorStopList>();
            stops.reserve(list.size());
            for (const auto& stop : list) stops.push_back({stop.position.number, stop.color});
        }
        ShaderParameters p{int(Rml::Get(values, "repeating", false)), Rml::Get(values, "p0", Rml::Vector2f(0.f)),
            Rml::Get(values, "p1", Rml::Vector2f(0.f)), Rml::Get(values, "center", Rml::Vector2f(0.f)),
            Rml::Get(values, "radius", Rml::Vector2f(1.f)), Rml::Get(values, "angle", 0.f), value.c_str(),
            Rml::Get(values, "dimensions", Rml::Vector2f(0.f)), stops.data(), stops.size()};
        return cb.render_effects.compile_shader(id, name.c_str(), &p);
    }
    void RenderShader(uintptr_t shader, uintptr_t geometry, Rml::Vector2f translation, uintptr_t texture) override {
        const auto& g = *reinterpret_cast<const Geometry*>(geometry);
        cb.render_effects.render_shader(id, shader, g.vertices.data(), g.vertices.size(), g.indices.data(), g.indices.size(),
                                        translation.x, translation.y, texture, Rml::GetSystemInterface()->GetElapsedTime());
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
    MeshWriter::Atlases atlases;
    int next_geometry_version = 0;

public:
    explicit Fonts(const Callbacks& cb) : cb(cb) {}
    void Initialize() override { cb.font_lifecycle(0); }
    void Shutdown() override {
        // RmlUi destroys the render managers after this callback.
        atlases.clear();
        prepared_effects.clear();
        cb.font_lifecycle(1);
    }
    void ReleaseFontResources() override {
        atlases.clear();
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
        std::vector<Effect> result;
        result.reserve(effects.size());
        for (const auto& effect : effects)
            result.push_back({effect->GetFingerprint(), effect->GetColour(), int(effect->GetLayer())});
        const auto managed_handle = cb.effects(face, result.data(), result.size());
        if (!managed_handle) return 0;

        // A managed engine can use the same handle for several lists. Native text geometry must distinguish the lists.
        auto& configurations = faces[face].effect_configurations;
        for (const auto native_handle : configurations) {
            const auto& config = prepared_effects.at(native_handle);
            if (config.managed_handle == managed_handle && config.effects == effects) return native_handle;
        }
        if (next_effect_configuration == (std::numeric_limits<uintptr_t>::max)())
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
        MeshWriter writer{manager, meshes, atlases, config ? &config->effects : nullptr};
        const int width = cb.generate(&run, config ? config->managed_handle : 0, position.x, position.y, &colour, opacity, &writer,
                                      MeshWriter::submit, MeshWriter::submit_atlas, config ? config->summaries.data() : nullptr,
                                      config ? config->summaries.size() : 0, MeshWriter::evaluate_glyph);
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
