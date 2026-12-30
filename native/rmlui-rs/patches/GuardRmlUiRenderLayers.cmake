# Track the initialized pixel bounds of the live native render stack without changing the public class layout.
function(sharp_guard_rmlui_render_layers source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/RenderManager.cpp"
        "bec60840f320462794f5bfebef5661cbbce8d9c0ed5cea32fa096832a9512b2b" manager)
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
        "57f1040f89575e01cd61bf35b96f543b56e7fadd2cf06730673eec5625063dd8")
endfunction()
