#include <RmlUi/Core.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/Spritesheet.h>
#include <RmlUi/Core/StreamMemory.h>
#include <RmlUi/Core/StyleSheet.h>
#include <RmlUi/Core/StyleSheetContainer.h>
#include <cstdint>
#include <cstdlib>
#include <iostream>
#include <optional>

namespace {

class FixtureSystem final : public Rml::SystemInterface {
public:
    int atlas_lookups = 0;

    void JoinPath(Rml::String& result, const Rml::String& base, const Rml::String& path) override {
        if (path == "atlas.tga") ++atlas_lookups;
        Rml::SystemInterface::JoinPath(result, base, path);
    }
};

class FixtureRenderer final : public Rml::RenderInterface {
public:
    Rml::CompiledGeometryHandle CompileGeometry(Rml::Span<const Rml::Vertex>, Rml::Span<const int>) override { return {}; }
    void RenderGeometry(Rml::CompiledGeometryHandle, Rml::Vector2f, Rml::TextureHandle) override {}
    void ReleaseGeometry(Rml::CompiledGeometryHandle) override {}
    Rml::TextureHandle GenerateTexture(Rml::Span<const Rml::byte>, Rml::Vector2i) override { return {}; }
    void ReleaseTexture(Rml::TextureHandle) override {}
    void EnableScissorRegion(bool) override {}
    void SetScissorRegion(Rml::Rectanglei) override {}

    Rml::TextureHandle LoadTexture(Rml::Vector2i& dimensions, const Rml::String& source) override {
        if (source == "ui/atlas.tga") {
            dimensions = {64, 32};
            return 1;
        }
        if (source == "ui/different.tga") {
            dimensions = {13, 17};
            return 2;
        }
        return {};
    }
};

bool check(bool expression, const char* message) {
    if (!expression) std::cerr << message << '\n';
    return expression;
}

bool verifies_sprite_texture_lifetimes(FixtureSystem& system, FixtureRenderer& renderer) {
    auto* context = Rml::CreateContext("texture-source-fixture", {160, 120});
    if (!check(context != nullptr, "Could not create the stylesheet evaluation context.")) return false;

    constexpr char rules[] = "@spritesheet icons { src: atlas.tga; example: 0px 0px 16px 16px; }";
    Rml::StreamMemory stream(reinterpret_cast<const Rml::byte*>(rules), sizeof(rules) - 1);
    stream.SetSourceURL("ui/main.rcss");
    Rml::StyleSheetContainer source;
    if (!check(source.LoadStyleSheetContainer(&stream), "Could not parse the relative spritesheet.")) return false;

    auto first_sheet = source.CombineStyleSheetContainer(Rml::StyleSheetContainer());
    auto second_sheet = source.CombineStyleSheetContainer(Rml::StyleSheetContainer());
    if (!check(first_sheet->UpdateCompiledStyleSheet(context) && second_sheet->UpdateCompiledStyleSheet(context),
            "Could not compile both stylesheet copies.")) return false;
    const auto* first_sprite = first_sheet->GetCompiledStyleSheet()->GetSprite("example");
    const auto* second_sprite = second_sheet->GetCompiledStyleSheet()->GetSprite("example");
    if (!check(first_sprite && second_sprite && first_sprite->sprite_sheet == second_sprite->sprite_sheet,
            "The stylesheet copies did not retain the same spritesheet.")) return false;

    std::optional<Rml::RenderManager> manager;
    const auto first_address = reinterpret_cast<std::uintptr_t>(&manager.emplace(&renderer));
    const auto& original_source = first_sprite->sprite_sheet->texture_source;
    const Rml::Vector2i atlas_dimensions{64, 32};
    if (!check(original_source.GetTexture(*manager).GetDimensions() == atlas_dimensions &&
            original_source.GetTexture(*manager).GetDimensions() == atlas_dimensions && system.atlas_lookups == 1,
            "The first manager did not resolve and cache the relative atlas once.")) return false;
    manager.reset();
    first_sheet.reset();

    if (!check(first_address == reinterpret_cast<std::uintptr_t>(&manager.emplace(&renderer)),
            "The replacement manager did not reuse the original storage.")) return false;
    if (!check(manager->LoadTexture("different.tga", "ui/main.rcss").GetDimensions() == Rml::Vector2i(13, 17),
            "Could not populate the replacement manager's first file texture slot.")) return false;
    const auto& retained_source = second_sprite->sprite_sheet->texture_source;
    return check(retained_source.GetTexture(*manager).GetDimensions() == atlas_dimensions &&
            retained_source.GetTexture(*manager).GetDimensions() == atlas_dimensions && system.atlas_lookups == 2,
            "The retained spritesheet did not resolve the atlas in the replacement manager.");
}

} // namespace

int main() {
    FixtureSystem system;
    FixtureRenderer renderer;
    Rml::SetSystemInterface(&system);
    Rml::SetRenderInterface(&renderer);
    if (!check(Rml::Initialise(), "Could not initialize RmlUi.")) return EXIT_FAILURE;
    const auto passed = verifies_sprite_texture_lifetimes(system, renderer);
    Rml::Shutdown();
    return passed ? EXIT_SUCCESS : EXIT_FAILURE;
}
