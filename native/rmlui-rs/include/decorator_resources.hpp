#pragma once

#include "decorator_path_capture.hpp"
#include "render_manager_identity.hpp"
#include <RmlUi/Core/Decorator.h>
#include <RmlUi/Core/RenderManager.h>
#include <RmlUi/Core/Spritesheet.h>
#include <cstdint>
#include <vector>

namespace sharp {

enum class DecoratorResourceKind : int32_t { Texture = 0, Sprite = 1, SpriteMetadata = 2 };

struct DecoratorResourceData {
    size_t index;
    int width, height;
    const char* sheet_name;
    const char* image_source;
    const char* definition_source;
    int definition_line;
    float display_scale, x, y, sprite_width, sprite_height;
};

struct DecoratorTextureSource {
    Rml::String source;
    Rml::String definition_source;

    Rml::Texture load(Rml::RenderManager& manager) const {
        return manager.LoadTexture(source, definition_source);
    }
};

struct DecoratorResourceLookup {
    const Rml::DecoratorInstancerInterface& instancer_interface;
    System& system;
    RenderManagerIdentity& managers;
    std::vector<DecoratorTextureSource> textures;

    static int64_t manager_identity(const DecoratorResourceLookup* lookup) noexcept {
        try {
            if (!lookup) return 0;
            return lookup->managers.remember(lookup->instancer_interface.GetRenderManager());
        } catch (...) { return 0; }
    }

    static int texture_dimensions(const DecoratorResourceLookup* lookup, const char* source, size_t source_length,
                                  const char* definition_source, size_t definition_length, int* width, int* height) noexcept {
        try {
            if (!lookup || !source || !source_length || (definition_length && !definition_source) || !width || !height)
                return 0;
            auto& manager = lookup->instancer_interface.GetRenderManager();
            const auto id = lookup->managers.remember(manager);
            const Rml::String definition = definition_length ? Rml::String(definition_source, definition_length) : Rml::String();
            const auto texture = lookup->managers.texture(lookup->system, manager, id, Rml::String(source, source_length), definition);
            const auto size = texture.GetDimensions();
            *width = size.x;
            *height = size.y;
            return 1;
        } catch (...) { return 0; }
    }

    static int get(DecoratorResourceLookup* lookup, const char* source, size_t length,
                   DecoratorResourceKind kind, DecoratorResourceData* result) noexcept {
        try {
            if (!lookup || !source || !length || !result) return -1;
            const Rml::String name(source, length);
            Rml::Texture texture;
            DecoratorTextureSource texture_source;
            *result = {};
            if (kind == DecoratorResourceKind::Sprite || kind == DecoratorResourceKind::SpriteMetadata) {
                const auto* sprite = lookup->instancer_interface.GetSprite(name);
                if (!sprite) return 0;
                const auto& sheet = *sprite->sprite_sheet;
                const auto& rect = sprite->rectangle;
                result->sheet_name = sheet.name.c_str();
                result->image_source = sheet.texture_source.GetSource().c_str();
                result->definition_source = sheet.texture_source.GetDefinitionSource().c_str();
                result->definition_line = sheet.definition_line_number;
                result->display_scale = sheet.display_scale;
                result->x = rect.Left();
                result->y = rect.Top();
                result->sprite_width = rect.Width();
                result->sprite_height = rect.Height();
                if (kind == DecoratorResourceKind::SpriteMetadata) return 1;
                texture_source = {sheet.texture_source.GetSource(), sheet.texture_source.GetDefinitionSource()};
                texture = texture_source.load(lookup->instancer_interface.GetRenderManager());
            } else if (kind == DecoratorResourceKind::Texture) {
                DecoratorPathCapture capture(name);
                texture = lookup->instancer_interface.GetTexture(name);
                // RmlUi bypasses JoinPath for direct renderer texture sources starting with '?'.
                if (texture && !capture.recorded && name.front() != '?') return -1;
                texture_source = {name, std::move(capture.definition_source)};
            } else return -1;
            if (!texture) return 0;
            const auto size = texture.GetDimensions();
            if (size.x <= 0 || size.y <= 0) return 0;
            result->index = lookup->textures.size();
            result->width = size.x;
            result->height = size.y;
            lookup->textures.push_back(std::move(texture_source));
            return 1;
        } catch (...) { return -1; }
    }
};

struct DecoratorManagerOperations {
    decltype(&DecoratorResourceLookup::manager_identity) identity;
    decltype(&DecoratorResourceLookup::texture_dimensions) texture_dimensions;
};

} // namespace sharp
