function(sharp_guard_rmlui_svg_cache input output)
    sharp_read_pinned_rmlui_source("${input}" "9141d75743798e499fad9c27c51a52274dfc9aec2151250c76a3ff885e547149" source)

    # Keep parsed documents source-scoped. The geometry and callback texture
    # belong to a live manager and must use that owner for lookup and release.
    # The bridge destroys attached and retained detached SVGs on context removal,
    # before managers can retire. Lua removal destroys the removed element immediately.
    string(REPLACE "struct SVGKey {\n" "struct SVGKey {\n\t\tRenderManager* render_manager;\n" source "${source}")
    string(REPLACE "return lhs.source_id == rhs.source_id" "return lhs.render_manager == rhs.render_manager && lhs.source_id == rhs.source_id"
        source "${source}")
    string(REPLACE "\t\tRml::Utilities::HashCombine(hash, key.source_id);"
        "\t\tRml::Utilities::HashCombine(hash, key.render_manager);\n\t\tRml::Utilities::HashCombine(hash, key.source_id);"
        source "${source}")
    string(REPLACE "struct SVGTexture {\n" "struct SVGTexture {\n\t\tRenderManager* render_manager;\n" source "${source}")
    string(REPLACE "FindSVGTexture(SVGDocument& doc, Vector2i dimensions" "FindSVGTexture(SVGDocument& doc, RenderManager* render_manager, Vector2i dimensions"
        source "${source}")
    string(REPLACE "return entry.render_dimensions == dimensions" "return entry.render_manager == render_manager && entry.render_dimensions == dimensions"
        source "${source}")
    string(REPLACE "SVGKey key{std::move(move_from_id)" "SVGKey key{&render_manager, std::move(move_from_id)" source "${source}")
    string(REPLACE "FindSVGTexture(doc, dimensions" "FindSVGTexture(doc, &render_manager, dimensions" source "${source}")
    string(REPLACE "SVGTexture svg_texture;\n" "SVGTexture svg_texture;\n\t\t\tsvg_texture.render_manager = &render_manager;\n" source "${source}")
    string(REPLACE "FindSVGTexture(svg_document, key.dimensions" "FindSVGTexture(svg_document, key.render_manager, key.dimensions" source "${source}")

    sharp_write_guarded_rmlui_source("${output}" "${source}" "d3545310d9610589f9cf60a0c488245e43f08f0c6e37d2423cdc6318b97a4bdc")
endfunction()
