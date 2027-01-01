# Erase one identified registry entry without resetting native parser configuration.
function(sharp_guard_rmlui_xml_handlers source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/XMLParser.cpp"
        "5dfe342565e72eb2d0fd3e9f9efe616dc6e6e2d14288e78c915443d04096e69e" parser)
    string(PREPEND parser "#include \"xml_handler_registry.hpp\"\n")
    string(APPEND parser "\n" [=[namespace sharp {

bool erase_xml_node_handler(const Rml::String& normalized_tag, const Rml::XMLNodeHandler& expected)
{
	auto& handlers = Rml::xml_parser_data->node_handlers;
	const auto it = handlers.find(normalized_tag);
	if (it == handlers.end() || it->second.get() != &expected)
		return false;

	handlers.erase(it);
	return true;
}

} // namespace sharp
]=])
    sharp_write_guarded_rmlui_source("${output_core}/XMLParser.cpp" "${parser}"
        "71ed3fb98db72f33eedbc4c9d3c26fd20e238e0457f9d330c4dfb65d34981d89")
endfunction()
