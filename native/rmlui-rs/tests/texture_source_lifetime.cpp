#include <RmlUi/Core.h>
#include <RmlUi/Core/Decorator.h>
#include <RmlUi/Core/Property.h>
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

class FixtureDecorator final : public Rml::Decorator {
public:
    explicit FixtureDecorator(Rml::Texture texture) { if (texture) AddTexture(texture); }
    Rml::Vector2i dimensions() const { return GetTexture().GetDimensions(); }
    Rml::DecoratorDataHandle GenerateElementData(Rml::Element*, Rml::BoxArea) const override { return {}; }
    void ReleaseElementData(Rml::DecoratorDataHandle) const override {}
    void RenderElement(Rml::Element*, Rml::DecoratorDataHandle) const override {}
};

class FixtureDecoratorInstancer final : public Rml::DecoratorInstancer {
public:
    int calls = 0;

    Rml::SharedPtr<Rml::Decorator> InstanceDecorator(const Rml::String& name, const Rml::PropertyDictionary&,
            const Rml::DecoratorInstancerInterface& instancer_interface) override {
        ++calls;
        const auto texture = name == "fixture-image" ? instancer_interface.GetTexture("atlas.tga") : Rml::Texture{};
        return Rml::MakeShared<FixtureDecorator>(texture);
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

bool verifies_decorator_cache_lifetimes(FixtureRenderer& renderer) {
    auto* context = Rml::CreateContext("decorator-cache-fixture", {160, 120});
    if (!check(context != nullptr, "Could not create the decorator evaluation context.")) return false;

    constexpr char rules[] = "body { display: block; }";
    Rml::StreamMemory stream(reinterpret_cast<const Rml::byte*>(rules), sizeof(rules) - 1);
    stream.SetSourceURL("ui/main.rcss");
    Rml::StyleSheetContainer sheet;
    if (!check(sheet.LoadStyleSheetContainer(&stream) && sheet.UpdateCompiledStyleSheet(context),
            "Could not compile the decorator stylesheet.")) return false;

    FixtureDecoratorInstancer instancer;
    const Rml::DecoratorDeclarationList declarations{
        {{"fixture-image", &instancer, {}, Rml::BoxArea::Padding},
         {"fixture-neutral", &instancer, {}, Rml::BoxArea::Padding}}, "fixture-image(), fixture-neutral()"
    };
    const Rml::PropertySource source("ui/main.rcss", 1, "body");
    const auto& compiled = *sheet.GetCompiledStyleSheet();
    std::optional<Rml::RenderManager> reusable_manager;
    const auto first_address = reinterpret_cast<std::uintptr_t>(&reusable_manager.emplace(&renderer));
    const auto& initial = compiled.InstanceDecorators(*reusable_manager, declarations, &source);
    if (!check(initial.size() == 2, "Could not instance the initial decorators.")) return false;
    auto first_image = initial[0];
    const auto neutral = initial[1];
    if (!check(&compiled.InstanceDecorators(*reusable_manager, declarations, &source) == &initial && instancer.calls == 2,
            "The same manager did not reuse the original decorator list.")) return false;

    Rml::RenderManager live_manager(&renderer);
    const auto& live = compiled.InstanceDecorators(live_manager, declarations, &source);
    if (!check(live.size() == 2 && live[0] != first_image && live[1] == neutral && instancer.calls == 3,
            "Two live managers did not reuse only the texture-free decorator.")) return false;
    if (!check(&compiled.InstanceDecorators(*reusable_manager, declarations, &source) == &initial && instancer.calls == 3,
            "Switching managers invalidated a live cached decorator list.")) return false;

    const std::weak_ptr<const Rml::Decorator> expired_image = first_image;
    first_image.reset();
    reusable_manager.reset();
    if (!check(first_address == reinterpret_cast<std::uintptr_t>(&reusable_manager.emplace(&renderer)),
            "The replacement manager did not reuse the original decorator manager storage.")) return false;
    if (!check(reusable_manager->LoadTexture("different.tga", "ui/main.rcss").GetDimensions() == Rml::Vector2i(13, 17),
            "Could not occupy the replacement manager's first file texture slot.")) return false;
    const auto& replacement = compiled.InstanceDecorators(*reusable_manager, declarations, &source);
    if (!check(replacement.size() == 2 && expired_image.expired() && replacement[1] == neutral &&
            instancer.calls == 4, "The manager address reused an expired textured decorator.")) return false;
    const auto& image = static_cast<const FixtureDecorator&>(*replacement[0]);
    return check(image.dimensions() == Rml::Vector2i(64, 32) &&
            &compiled.InstanceDecorators(live_manager, declarations, &source) == &live && instancer.calls == 4,
            "The replacement did not load the correct texture or broke the still-live cache.");
}

} // namespace

int main() {
    FixtureSystem system;
    FixtureRenderer renderer;
    Rml::SetSystemInterface(&system);
    Rml::SetRenderInterface(&renderer);
    if (!check(Rml::Initialise(), "Could not initialize RmlUi.")) return EXIT_FAILURE;
    const auto sprites_passed = verifies_sprite_texture_lifetimes(system, renderer);
    const auto decorators_passed = verifies_decorator_cache_lifetimes(renderer);
    Rml::Shutdown();
    return sprites_passed && decorators_passed ? EXIT_SUCCESS : EXIT_FAILURE;
}
