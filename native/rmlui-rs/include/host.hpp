#pragma once

#include <RmlUi/Core.h>
#include <RmlUi/Core/FontEffect.h>
#include <RmlUi/Core/FontEngineInterface.h>
#include <RmlUi/Core/RenderManager.h>
#include <cstddef>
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
    Rml::RenderManager& renderer;
    Rml::TexturedMeshList& meshes;

    static int submit(MeshWriter* writer, const Rml::Vertex* vertices, size_t count, const int* indices,
                      size_t index_count, const char* texture, size_t length) noexcept {
        try {
            Rml::TexturedMesh result;
            result.mesh.vertices.assign(vertices, vertices + count);
            result.mesh.indices.assign(indices, indices + index_count);
            if (length)
                result.texture = writer->renderer.LoadTexture(Rml::String(texture, length));
            writer->meshes.push_back(std::move(result));
            return 1;
        } catch (...) {
            return 0;
        }
    }
};

struct Callbacks {
    void (*event)(uint64_t, const char*, const char*, const char*);
    void (*draw)(const Rml::Vertex*, size_t, const int*, size_t, float, float, uintptr_t);
    uintptr_t (*load_texture)(const char*, int*, int*);
    uintptr_t (*generate_texture)(const uint8_t*, size_t, int, int);
    void (*release_texture)(uintptr_t);
    void (*scissor)(int, int, int, int, int);
    void (*transform)(const float*);
    void (*font_lifecycle)(int);
    int (*load_font)(const char*, const uint8_t*, size_t, int, const char*, int, int, int);
    uintptr_t (*resolve)(const char*, int, int, int);
    uintptr_t (*effects)(uintptr_t, const Effect*, size_t);
    void (*metrics)(uintptr_t, Metrics*);
    int (*measure)(const TextRun*, uint32_t);
    int (*generate)(const TextRun*, uintptr_t, float, float, const Rml::ColourbPremultiplied*, float,
                    MeshWriter*, decltype(&MeshWriter::submit));
    int (*version)(uintptr_t);
    Rml::RenderInterface* (*create_renderer)();
    using WriteBytes = int (*)(void*, const uint8_t*, size_t);
    uintptr_t (*open_file)(const char*);
    void (*close_file)(uintptr_t);
    size_t (*read_file)(uintptr_t, void*, size_t);
    int (*seek_file)(uintptr_t, int64_t, int);
    size_t (*tell_file)(uintptr_t);
    size_t (*length_file)(uintptr_t);
    double (*elapsed_time)();
    int (*translate)(const char*, void*, WriteBytes);
    int (*join_path)(const char*, const char*, void*, WriteBytes);
    int (*log)(int, const char*);
    void (*cursor)(const char*);
    void (*copy_text)(const char*);
    int (*paste_text)(void*, WriteBytes);
    void (*keyboard)(int, float, float, float);
};

class Renderer final : public Rml::RenderInterface {
    // RmlUi guarantees immutable storage until ReleaseGeometry.
    struct Geometry {
        Rml::Span<const Rml::Vertex> vertices;
        Rml::Span<const int> indices;
    };
    const Callbacks& cb;
    Rml::Rectanglei clip = Rml::Rectanglei::FromSize({0, 0});
    bool enabled = false;

public:
    explicit Renderer(const Callbacks& cb) : cb(cb) {}

    uintptr_t CompileGeometry(Rml::Span<const Rml::Vertex> v, Rml::Span<const int> i) override {
        return reinterpret_cast<uintptr_t>(new Geometry{v, i});
    }
    void RenderGeometry(uintptr_t geometry, Rml::Vector2f offset, uintptr_t texture) override {
        const auto& g = *reinterpret_cast<const Geometry*>(geometry);
        cb.draw(g.vertices.data(), g.vertices.size(), g.indices.data(), g.indices.size(), offset.x, offset.y, texture);
    }
    void ReleaseGeometry(uintptr_t geometry) override { delete reinterpret_cast<Geometry*>(geometry); }

    uintptr_t LoadTexture(Rml::Vector2i& size, const Rml::String& source) override {
        return cb.load_texture(source.c_str(), &size.x, &size.y);
    }
    uintptr_t GenerateTexture(Rml::Span<const Rml::byte> data, Rml::Vector2i size) override {
        return cb.generate_texture(data.data(), data.size(), size.x, size.y);
    }
    void ReleaseTexture(uintptr_t texture) override { cb.release_texture(texture); }
    void EnableScissorRegion(bool enable) override {
        enabled = enable;
        cb.scissor(enabled, clip.Left(), clip.Top(), clip.Width(), clip.Height());
    }
    void SetScissorRegion(Rml::Rectanglei region) override {
        clip = region;
        if (enabled)
            EnableScissorRegion(true);
    }
    void SetTransform(const Rml::Matrix4f* transform) override {
        cb.transform(transform ? transform->data() : nullptr);
    }
};

class Fonts final : public Rml::FontEngineInterface {
    using Style = Rml::Style::FontStyle;
    using Weight = Rml::Style::FontWeight;
    const Callbacks& cb;
    // RmlUi borrows a const reference. Map entries stay put across rehashes.
    std::unordered_map<uintptr_t, Rml::FontMetrics> metrics;

public:
    explicit Fonts(const Callbacks& cb) : cb(cb) {}
    void Initialize() override { cb.font_lifecycle(0); }
    void Shutdown() override { cb.font_lifecycle(1); }
    void ReleaseFontResources() override {
        metrics.clear();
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
        for (const auto& effect : effects)
            result.push_back({effect->GetFingerprint(), effect->GetColour(), int(effect->GetLayer())});
        return cb.effects(face, result.data(), result.size());
    }
    const Rml::FontMetrics& GetFontMetrics(uintptr_t face) override {
        Metrics value{};
        cb.metrics(face, &value);
        return metrics[face] = {value.size, value.ascent, value.descent, value.line_spacing, value.x_height,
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
        meshes.clear();
        MeshWriter writer{manager, meshes};
        return cb.generate(&run, effects, position.x, position.y, &colour, opacity, &writer, MeshWriter::submit);
    }
    int GetVersion(uintptr_t face) override { return cb.version(face); }
};
} // namespace sharp
