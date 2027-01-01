# Track the initialized pixel bounds of the live native render stack.
function(sharp_guard_rmlui_render_layers source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/RenderManager.cpp"
        "bec60840f320462794f5bfebef5661cbbce8d9c0ed5cea32fa096832a9512b2b" manager)
    sharp_guard_rmlui_texture_manager(manager)
    string(REPLACE "#include \"TextureDatabase.h\"" "#include \"TextureDatabase.h\"\n#include \"render_layer_scope.hpp\"" manager "${manager}")
    string(REPLACE "RenderManager::~RenderManager()\n{"
        "RenderManager::~RenderManager()\n{\n\tsharp::forget_layer_stack(*this);" manager "${manager}")
    string(REPLACE [=[	const LayerHandle layer = render_interface->PushLayer();
	render_stack.push_back(layer);]=] [=[	const auto cleared_region = Rectanglei::FromSize(viewport_dimensions).IntersectIfValid(state.scissor_region);
	const LayerHandle layer = render_interface->PushLayer();
	render_stack.push_back(layer);
	sharp::record_layer_push(*this, render_stack.size(), layer, cleared_region);]=] manager "${manager}")
    string(REPLACE "\trender_stack.pop_back();" "\trender_stack.pop_back();\n\tsharp::record_layer_pop(*this, render_stack.size());"
        manager "${manager}")
    sharp_write_guarded_rmlui_source("${output_core}/RenderManager.cpp" "${manager}"
        "1b83c8f6e7264cf9816e042691e864284fd12e9f10d717dfbfc66fdd78141555")
endfunction()
