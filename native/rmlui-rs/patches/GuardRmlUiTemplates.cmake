# Use the pinned-source helpers in GuardRmlUiNumbers.cmake.
function(sharp_guard_rmlui_templates source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/ElementDocument.cpp"
        "85936f1457b865602cfe7b15c8e4135e87be76702ffa3257d889e865b425de1f" document)

    set(template_merge [=[	// Merge templates in native order. Track each path's ancestry so another
	// noncyclic branch can still merge a reference to the same template.
	constexpr size_t NoParent = size_t(-1);
	struct TemplateReference {
		size_t parent;
		const Template* instance;
	};
	Vector<TemplateReference> references(header.template_resources.size(), {NoParent, nullptr});
	for (size_t i = 0; i < header.template_resources.size(); i++)
	{
		Template* merge_template = TemplateCache::LoadTemplate(URL(header.template_resources[i]).GetURL());
		if (!merge_template)
		{
			Log::Message(Log::LT_WARNING, "Template %s not found", header.template_resources[i].c_str());
			continue;
		}

		size_t ancestor = references[i].parent;
		while (ancestor != NoParent && references[ancestor].instance != merge_template)
			ancestor = references[ancestor].parent;
		if (ancestor != NoParent)
		{
			Log::Message(Log::LT_WARNING, "Skipping cyclic template reference %s", header.template_resources[i].c_str());
			continue;
		}

		references[i].instance = merge_template;
		header.MergeHeader(*merge_template->GetHeader());
		references.resize(header.template_resources.size(), {i, nullptr});
	}

]=])
    string(FIND "${document}" "	// Merge in any templates" merge_start)
    string(FIND "${document}" "	// Merge the document's header last" merge_end)
    math(EXPR merge_length "${merge_end} - ${merge_start}")
    string(SUBSTRING "${document}" "${merge_start}" "${merge_length}" upstream_merge)
    string(REPLACE "${upstream_merge}" "${template_merge}" document "${document}")

    sharp_write_guarded_rmlui_source("${output_core}/ElementDocument.cpp" "${document}"
        "fa7815b8ba6eb165cd00e9ba7df519b20e8cf0bb5bb9318e50a9c8476ec146ec")
endfunction()
