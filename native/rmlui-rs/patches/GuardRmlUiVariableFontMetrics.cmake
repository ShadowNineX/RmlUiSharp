# Resolve font metrics and their variable dependencies in native computation order.
function(sharp_guard_rmlui_variable_font_metrics source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/ElementStyle.cpp"
        "ef19f67cb24aa35e30c1c093301e221255330a00450db4d28e590f0c308e4e3a" element_style)

    string(REPLACE [=[	String var_name = StringUtilities::StripWhitespace(StringView{value, begin + 4, end_name - begin - 4});
	const bool cycle_detected = (!cycle_chain.insert(var_name).second);]=] [=[	String var_name = StringUtilities::StripWhitespace(StringView{value, begin + 4, end_name - begin - 4});
	// Failed lookups are dependencies too: the variable can be removed, restored, or made invalid.
	variable_dependencies.insert(var_name);
	const bool cycle_detected = (!cycle_chain.insert(var_name).second);]=] element_style "${element_style}")

    string(REPLACE [=[		cycle_chain.erase(var_name);
		variable_dependencies.insert(std::move(var_name));
		result = value.substr(0, begin)]=] [=[		cycle_chain.erase(var_name);
		result = value.substr(0, begin)]=] element_style "${element_style}")

    string(REPLACE [=[	SmallUnorderedSet<String> variable_dependencies;
	bool dirty_em_properties = false;

	// Always do font-size first if dirty, because of em-relative values
	if (dirty_properties.Contains(PropertyId::FontSize))
	{
		if (const Property* property = GetLocalProperty(PropertyId::FontSize))
		{
			variable_dependencies.clear();
			property = ResolveVariables(PropertyId::FontSize, property, variable_dependencies, property_storage);
			if (property)
				values.font_size(ComputeFontsize(property->GetNumericValue(), values, parent_values, document_values, dp_ratio, vp_dimensions));
		}
		else if (parent_values)
			values.font_size(parent_values->font_size());]=] [=[	SmallUnorderedSet<String> variable_dependencies;
	const auto resolve_font_metric = [&](PropertyId id, const Property* local) {
		variable_dependencies.clear();
		const Property* property = local ? ResolveVariables(id, local, variable_dependencies, property_storage) : nullptr;
		if (std::any_of(variable_dependencies.begin(), variable_dependencies.end(),
			[&](const String& name) { return dirty_variables.count(name) != 0; }))
			dirty_properties.Insert(id);
		return property;
	};
	bool dirty_em_properties = false;

	// Discover variable invalidation before computing font-size and the values that depend on it.
	const Property* local_font_size = GetLocalProperty(PropertyId::FontSize);
	const Property* resolved_font_size = resolve_font_metric(PropertyId::FontSize, local_font_size);
	const bool has_resolved_font_size = resolved_font_size != nullptr;
	if (dirty_properties.Contains(PropertyId::FontSize))
	{
		if (resolved_font_size)
			values.font_size(ComputeFontsize(resolved_font_size->GetNumericValue(), values, parent_values, document_values, dp_ratio, vp_dimensions));
		else if (!local_font_size && parent_values)
			values.font_size(parent_values->font_size());]=] element_style "${element_style}")

    string(REPLACE [=[	// Since vertical-align depends on line-height we compute this before iteration
	if (dirty_properties.Contains(PropertyId::LineHeight))
	{
		if (const Property* property = GetLocalProperty(PropertyId::LineHeight))
		{
			variable_dependencies.clear();
			property = ResolveVariables(PropertyId::LineHeight, property, variable_dependencies, property_storage);
			if (property)
				values.line_height(ComputeLineHeight(property, font_size, document_font_size, dp_ratio, vp_dimensions));
		}
		else if (parent_values)]=] [=[	// Since vertical-align depends on line-height we compute this before iteration
	const Property* local_line_height = GetLocalProperty(PropertyId::LineHeight);
	const Property* resolved_line_height = resolve_font_metric(PropertyId::LineHeight, local_line_height);
	if (dirty_properties.Contains(PropertyId::LineHeight))
	{
		if (resolved_line_height)
			values.line_height(ComputeLineHeight(resolved_line_height, font_size, document_font_size, dp_ratio, vp_dimensions));
		else if (!local_line_height && parent_values)]=] element_style "${element_style}")

    string(REPLACE [=[	bool dirty_font_face_handle = false;

	for (auto it = Iterate(); !it.AtEnd(); ++it)
	{
		variable_dependencies.clear();
		auto id_property_pair = *it;
		const PropertyId id = id_property_pair.first;
		const Property* property = ResolveVariables(id, &id_property_pair.second, variable_dependencies, property_storage);]=] [=[	bool dirty_font_face_handle = has_resolved_font_size;

	for (auto it = Iterate(); !it.AtEnd(); ++it)
	{
		auto id_property_pair = *it;
		const PropertyId id = id_property_pair.first;
		if (id == PropertyId::FontSize || id == PropertyId::LineHeight)
			continue;

		variable_dependencies.clear();
		const Property* property = ResolveVariables(id, &id_property_pair.second, variable_dependencies, property_storage);]=] element_style "${element_style}")

    string(REPLACE [=[			String substitution_result;
			if (!SubstituteVariables(sources, property.Get<String>(), variable_dependencies, cycle_chain, substitution_result))
				continue;

			if (!StyleSheetSpecification::GetPropertySpecification().ParseShorthandDeclaration(out_substituted_shorthands, shorthand_id,
					substitution_result))
				continue;

			if (dirty_properties.has_value())]=] [=[			String substitution_result;
			const bool substituted = SubstituteVariables(sources, property.Get<String>(), variable_dependencies, cycle_chain, substitution_result);

			// Failed substitution still invalidates values computed from the preceding expansion.
			if (dirty_properties.has_value())]=] element_style "${element_style}")

    string(REPLACE [=[						dirty_properties->properties.Insert(id);
				}
			}
		}
	}
}

void ElementStyle::TransitionPropertyChanges]=] [=[						dirty_properties->properties.Insert(id);
				}
			}

			if (substituted)
				StyleSheetSpecification::GetPropertySpecification().ParseShorthandDeclaration(out_substituted_shorthands, shorthand_id,
					substitution_result);
		}
	}
}

void ElementStyle::TransitionPropertyChanges]=] element_style "${element_style}")

    sharp_write_guarded_rmlui_source("${output_core}/ElementStyle.cpp" "${element_style}"
        "59bd2dc51ef2d36bb327c889d306c01fc0998b61a7f4aa484fe817fec02c4825")
endfunction()
