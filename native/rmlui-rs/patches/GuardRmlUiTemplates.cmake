# Use the pinned-source helpers in GuardRmlUiNumbers.cmake.
function(sharp_guard_rmlui_templates source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/ElementDocument.cpp"
        "85936f1457b865602cfe7b15c8e4135e87be76702ffa3257d889e865b425de1f" document)

    set(template_path_key [=[	// Keep the resolver's path intact for loading. Only the ancestry key
	// removes dot segments, retaining the URI authority and query as supplied.
	String TemplatePathKey(const String& resolved_path)
	{
		const std::string_view url = resolved_path;
		const size_t query = url.find('?');
		const auto path = url.substr(0, query);
		size_t path_start = 0;
		const size_t scheme = path.find_first_of(":|");
		if (scheme != path.npos && path.substr(scheme + 1, 2) == "//" && scheme < path.find('/'))
		{
			path_start = path.find('/', scheme + 3);
			if (path_start == path.npos)
				return resolved_path;
		}
		else if (scheme == 1 && path.size() > 2 && path[2] == '/')
			path_start = 2;

		const bool rooted = !path.empty() && path[path_start] == '/';
		while (path_start < path.size() && path[path_start] == '/')
			++path_start;
		Vector<std::string_view> components;
		for (size_t start = path_start; start <= path.size();)
		{
			const size_t slash = path.find('/', start);
			const auto component = path.substr(start, slash == path.npos ? path.npos : slash - start);
			if (component == "..")
			{
				if (!components.empty() && components.back() != "..")
					components.pop_back();
				else if (!rooted)
					components.push_back(component);
			}
			else if (component != ".")
				components.push_back(component);

			if (slash == path.npos)
				break;
			start = slash + 1;
		}

		String key(path.substr(0, path_start));
		for (size_t i = 0; i < components.size(); ++i)
		{
			if (i != 0)
				key += '/';
			key += components[i];
		}
		if (query != url.npos)
			key += url.substr(query);
		return key;
	}

]=])
    string(REPLACE "#include <limits.h>" "#include <limits.h>\n#include <string_view>" document "${document}")
    string(REPLACE "\tconstexpr int Infinite = INT_MAX;" "${template_path_key}\tconstexpr int Infinite = INT_MAX;"
        document "${document}")

    set(template_merge [=[	// Merge templates in native order. A reference is checked against its
	// branch only, so another branch can still merge the same template.
	constexpr size_t NoParent = size_t(-1);
	// A virtual file provider may return the same content for opaque paths.
	constexpr size_t MaxTemplateDepth = 64;
	struct TemplateReference {
		size_t parent;
		size_t depth;
		String key;
	};
	Vector<TemplateReference> references(header.template_resources.size(), {NoParent, 1, {}});
	for (size_t i = 0; i < header.template_resources.size(); i++)
	{
		if (references[i].depth > MaxTemplateDepth)
		{
			Log::Message(Log::LT_WARNING, "Skipping template reference beyond depth %zu: %s", MaxTemplateDepth,
				header.template_resources[i].c_str());
			continue;
		}
		const String resolved_path = URL(header.template_resources[i]).GetURL();
		references[i].key = TemplatePathKey(resolved_path);
		size_t ancestor = references[i].parent;
		while (ancestor != NoParent && references[ancestor].key != references[i].key)
			ancestor = references[ancestor].parent;
		if (ancestor != NoParent)
		{
			Log::Message(Log::LT_WARNING, "Skipping cyclic template reference %s", header.template_resources[i].c_str());
			continue;
		}

		Template* merge_template = TemplateCache::LoadTemplate(resolved_path);
		if (!merge_template)
		{
			Log::Message(Log::LT_WARNING, "Template %s not found", header.template_resources[i].c_str());
			continue;
		}
		header.MergeHeader(*merge_template->GetHeader());
		references.resize(header.template_resources.size(), {i, references[i].depth + 1, {}});
	}

]=])
    string(FIND "${document}" "	// Merge in any templates" merge_start)
    string(FIND "${document}" "	// Merge the document's header last" merge_end)
    math(EXPR merge_length "${merge_end} - ${merge_start}")
    string(SUBSTRING "${document}" "${merge_start}" "${merge_length}" upstream_merge)
    string(REPLACE "${upstream_merge}" "${template_merge}" document "${document}")

    sharp_write_guarded_rmlui_source("${output_core}/ElementDocument.cpp" "${document}"
        "5599cd0b7defba955ccc2519659019ea5361500ea7d85031d86469de5034ccf4")
endfunction()
