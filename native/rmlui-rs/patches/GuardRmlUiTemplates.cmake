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

    set(template_merge [=[	DocumentHeader header;
	constexpr size_t MaxTemplateReferences = 4096;
	bool template_budget_exceeded = false;
	const auto enqueue_templates = [&](const DocumentHeader& source_header) {
		const auto& paths = source_header.template_resources;
		const size_t remaining = MaxTemplateReferences - header.template_resources.size();
		if (paths.size() <= remaining)
			header.MergePaths(header.template_resources, paths, source_header.source);
		else
		{
			template_budget_exceeded = true;
			if (remaining > 0)
			{
				const StringList accepted_paths(paths.begin(), paths.begin() + remaining);
				header.MergePaths(header.template_resources, accepted_paths, source_header.source);
			}
		}
	};
	enqueue_templates(*document_header);

	// Merge templates in native order. A reference is checked against its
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
		const DocumentHeader& template_header = *merge_template->GetHeader();
		enqueue_templates(template_header);
		header.MergeResources(header.rcss, template_header.rcss);
		header.MergeResources(header.scripts, template_header.scripts);
		references.resize(header.template_resources.size(), {i, references[i].depth + 1, {}});
	}

	if (template_budget_exceeded)
		Log::Message(Log::LT_WARNING, "Skipping template references beyond the document limit of %zu", MaxTemplateReferences);

	// Document resources still take precedence over the templates that were merged.
	header.MergeResources(header.rcss, document_header->rcss);
	header.MergeResources(header.scripts, document_header->scripts);

]=])
    string(FIND "${document}" "	// Construct a new header and copy the template details across" merge_start)
    string(FIND "${document}" "	// Set the title to the document title." merge_end)
    math(EXPR merge_length "${merge_end} - ${merge_start}")
    string(SUBSTRING "${document}" "${merge_start}" "${merge_length}" upstream_merge)
    string(REPLACE "${upstream_merge}" "${template_merge}" document "${document}")

    string(REPLACE "#include \"DocumentHeader.h\"" "#include \"DocumentHeader.h\"\n#include \"document_scripting.hpp\""
        document "${document}")
    string(REPLACE "LoadInlineScript(script.content, script.path, script.line);"
        "if (!sharp::load_document_script(*this, &script.content, script.path, script.line))\n\t\t\t\tbreak;" document "${document}")
    string(REPLACE "LoadExternalScript(script.path);"
        "if (!sharp::load_document_script(*this, nullptr, script.path, 0))\n\t\t\t\tbreak;" document "${document}")

    # Clearing the container bypasses compilation, but still changes the active stylesheet.
    string(REPLACE [=[	style_sheet_container = std::move(_style_sheet_container);

	DirtyMediaQueries();]=] [=[	style_sheet_container = std::move(_style_sheet_container);

	if (style_sheet_container)
		DirtyMediaQueries();
	else
	{
		DirtyDefinition(Element::DirtyNodes::Self);
		OnStyleSheetChangeRecursive();
	}]=] document "${document}")

    set(document_checksum "20a764e65e078d9c661c5e4edd71976181031286cf4223456ab9878cc6998933")
    if(SHARP_LUA)
        sharp_guard_rmlui_lua_element_document(document)
        set(document_checksum "e485f84ae1b5ed88fa36f4cfca4903949f7543de76d5e8210795ac12abe97a9e")
    endif()
    sharp_write_guarded_rmlui_source("${output_core}/ElementDocument.cpp" "${document}" "${document_checksum}")
endfunction()

function(sharp_guard_rmlui_document_factory factory_var)
    set(factory "${${factory_var}}")
    string(REPLACE [=[#include "../../Include/RmlUi/Core/Factory.h"]=] [=[#include "../../Include/RmlUi/Core/Factory.h"
#include "document_scripting.hpp"]=] factory "${factory}")
    string(REPLACE [=[	XMLParser parser(element.get());
	parser.Parse(stream);

	return element;]=] [=[	sharp::DocumentScriptLoad script_load;
	XMLParser parser(element.get());
	parser.Parse(stream);
	if (!script_load.succeeded())
		return nullptr;

	return element;]=] factory "${factory}")
    set(${factory_var} "${factory}" PARENT_SCOPE)
endfunction()
