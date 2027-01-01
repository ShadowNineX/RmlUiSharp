# Use the pinned-source helpers in GuardRmlUiNumbers.cmake.
function(sharp_guard_rmlui_perspective source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/TransformUtilities.cpp"
        "ab90059611078473f9100175d8f59a0bcb10b2c81ce42db543458c9241b9d62b" transform)
    string(REPLACE "#include \"TransformUtilities.h\"" "#include \"TransformUtilities.h\"\n#include <cmath>\n#include <limits>"
        transform "${transform}")
    set(transform_before [=[	void operator()(const Transforms::Perspective& p) { m = Matrix4f::Perspective(ResolveLength(p.values[0], e)); }]=])
    set(transform_guarded [=[	void operator()(const Transforms::Perspective& p)
	{
		const float distance = ResolveLength(p.values[0], e);
		constexpr double max_coefficient = (std::numeric_limits<float>::max)();
		const bool valid = std::isfinite(distance) && std::abs(double(distance)) * max_coefficient >= 1.0;
		m = valid ? Matrix4f::Perspective(distance) : Matrix4f::Identity();
	}]=])
    string(REPLACE "${transform_before}" "${transform_guarded}" transform "${transform}")
    sharp_write_guarded_rmlui_source("${output_core}/TransformUtilities.cpp" "${transform}"
        "7d5a51aa63b2e465ea6b6fdf744aa84ecc3c3fdc78b6c67a6a56070f2625f50b")

    sharp_read_pinned_rmlui_source("${source_core}/Element.cpp"
        "bfd84b10bd476d926cfe741ef984998ae3f1f910ea099c834aecb0fa05798f65" element)
    string(REPLACE "#include <cmath>" "#include \"inner_markup_core.hpp\"\n#include \"render_element_targets.hpp\"\n#include \"text_attribute_style.hpp\"\n#include <cmath>\n#include <limits>"
        element "${element}")
    string(REPLACE [=[		GetInnerRML(inner_rml);

		clone->SetInnerRML(inner_rml);]=] [=[		if (!sharp::try_read_inner_markup(*this, inner_rml) || !sharp::try_set_inner_markup(*clone, inner_rml))
			return nullptr;]=] element "${element}")
    string(REPLACE "\t\t\tOnRender();" "\t\t\tsharp::record_rendered_element(this);\n\t\t\tOnRender();" element "${element}")
    set(attribute_before [=[void Element::RemoveAttribute(const String& name)
{
	auto it = attributes.find(name);
	if (it != attributes.end())
	{
		attributes.erase(it);]=])
    set(attribute_guarded [=[void Element::RemoveAttribute(const String& name)
{
	auto it = attributes.find(name);
	if (it != attributes.end())
	{
		if (name == "lang" || name == "dir")
		{
			const auto id = name == "lang" ? PropertyId::RmlUi_Language : PropertyId::RmlUi_Direction;
			const Property* property = meta->style.GetLocalStyleProperties().GetProperty(id);
			if (property && sharp::is_text_attribute_style(*property))
				meta->style.RemoveProperty(id);
		}
		attributes.erase(it);]=])
    string(REPLACE "${attribute_before}" "${attribute_guarded}" element "${element}")
    string(REPLACE [=[meta->style.SetProperty(PropertyId::RmlUi_Language, Property(value.GetReference<String>(), Unit::STRING));]=]
        [=[meta->style.SetProperty(PropertyId::RmlUi_Language, sharp::mark_text_attribute_style(Property(value.GetReference<String>(), Unit::STRING)));]=]
        element "${element}")
    foreach(direction Auto Ltr Rtl)
        string(REPLACE "meta->style.SetProperty(PropertyId::RmlUi_Direction, Property(Style::Direction::${direction}));"
            "meta->style.SetProperty(PropertyId::RmlUi_Direction, sharp::mark_text_attribute_style(Property(Style::Direction::${direction})));"
            element "${element}")
    endforeach()
    string(REPLACE [=[return meta->style.SetProperty(id, property);]=]
        [=[return sharp::set_authored_inline_property(meta->style, id, property);]=] element "${element}")
    # Cloning copies existing inline values, including their attribute ownership.
    string(REPLACE [=[clone->SetProperty(id_property.first, id_property.second);]=]
        [=[clone->GetStyle()->SetProperty(id_property.first, id_property.second);]=] element "${element}")
    set(element_before [=[			else
				vanish.y = pos.y + computed.perspective_origin_y().value;
		}]=])
    set(element_guarded [=[			else
				vanish.y = pos.y + computed.perspective_origin_y().value;

			// Check the projection coefficients before dividing in float.
			const double limit = double(distance) * (std::numeric_limits<float>::max)();
			have_perspective = std::isfinite(distance) && limit >= 1.0 &&
				std::abs(double(vanish.x)) <= limit && std::abs(double(vanish.y)) <= limit;
		}]=])
    string(REPLACE "${element_before}" "${element_guarded}" element "${element}")
    string(REPLACE "\t\t\thave_perspective = true;\n" "" element "${element}")
    set(composition_before [=[		Element* stacking_parent = parent ? parent->ClosestStackingContextContainer() : nullptr;
		if (stacking_parent && stacking_parent->transform_state)
		{
			// Apply the parent's local perspective and transform.
			// @performance: If we have no local transform and no parent perspective, we can effectively just point to the parent transform instead of
			// copying it.
			const TransformState& parent_state = *stacking_parent->transform_state;

			if (auto parent_perspective = parent_state.GetLocalPerspective())
			{
				transform = *parent_perspective * transform;
				have_transform = true;
			}

			if (auto parent_transform = parent_state.GetTransform())
			{
				transform = *parent_transform * transform;
				have_transform = true;
			}
		}
]=])
    set(composition_guarded [=[		Element* stacking_parent = parent ? parent->ClosestStackingContextContainer() : nullptr;
		const TransformState* parent_state = stacking_parent ? stacking_parent->transform_state.get() : nullptr;
		const auto* parent_perspective = parent_state ? parent_state->GetLocalPerspective() : nullptr;
		const auto* parent_transform = parent_state ? parent_state->GetTransform() : nullptr;
		const auto apply_parent = [&](Matrix4f& matrix) {
			if (parent_perspective)
				matrix = *parent_perspective * matrix;
			if (parent_transform)
				matrix = *parent_transform * matrix;
		};
		const auto is_finite_transform = [](const Matrix4f& matrix) {
			return std::all_of(matrix.data(), matrix.data() + 16, [](float value) { return std::isfinite(value); });
		};

		apply_parent(transform);
		have_transform = have_transform || parent_perspective || parent_transform;
		if (have_transform && !is_finite_transform(transform))
		{
			// Drop the invalid local composition and keep the inherited projection if possible.
			transform = Matrix4f::Identity();
			apply_parent(transform);
			have_transform = (parent_perspective || parent_transform) && is_finite_transform(transform);
			if (!have_transform && parent_transform && is_finite_transform(*parent_transform))
			{
				transform = *parent_transform;
				have_transform = true;
			}
		}
]=])
    string(REPLACE "${composition_before}" "${composition_guarded}" element "${element}")

    set(detach_before [=[	// Assumes we are already detached from the hierarchy or we are detaching now.
	RMLUI_ASSERT(!parent || !_parent);

	parent = _parent;]=])
    set(detach_guarded [=[	// Assumes we are already detached from the hierarchy or we are detaching now.
	RMLUI_ASSERT(!parent || !_parent);

	// A nested document owns itself without owning a context. Its descendants are
	// skipped when SetOwnerDocument() clears the outer document.
	Context* detached_context = nullptr;
	Vector<ObserverPtr<Element>> detached_nested_elements;
	Vector<ObserverPtr<Element>> detached_hovered_elements;
	Dictionary detached_mouseout_parameters;
	if (parent && !_parent)
	{
		for (Element* ancestor = this; ancestor && !detached_context; ancestor = ancestor->parent)
			detached_context = ancestor->GetContext();

		if (detached_context)
		{
			Vector<Element*> pending{this};
			while (!pending.empty())
			{
				Element* element = pending.back();
				pending.pop_back();
				ElementDocument* document = element->GetOwnerDocument();
				if (document && !document->GetContext())
				{
					detached_nested_elements.push_back(element->GetObserverPtr());

					// Clear all nested hover pointers before any ancestor can dispatch mouseout.
					auto it_hover = detached_context->hover_chain.find(element);
					if (it_hover != detached_context->hover_chain.end())
					{
						detached_hovered_elements.push_back(element->GetObserverPtr());
						detached_context->hover_chain.erase(it_hover);
					}
					if (detached_context->hover == element)
						detached_context->hover = nullptr;
				}
				for (auto it = element->children.rbegin(); it != element->children.rend(); ++it)
					pending.push_back(it->get());
			}
			if (!detached_hovered_elements.empty())
				detached_context->GenerateMouseEventParameters(detached_mouseout_parameters);
		}
	}

	parent = _parent;]=])
    string(REPLACE "${detach_before}" "${detach_guarded}" element "${element}")
    set(owner_before [=[	SetOwnerDocument(parent ? parent->GetOwnerDocument() : nullptr, false);]=])
    set(owner_guarded [=[	// Finish native input cleanup before the first detach-induced mouseout callback.
	for (const ObserverPtr<Element>& element : detached_nested_elements)
	{
		if (Element* live = element.get())
			detached_context->OnElementDetach(live);
	}

	SetOwnerDocument(parent ? parent->GetOwnerDocument() : nullptr, false);

	// Earlier mouseout handlers can destroy other nodes in the detached subtree.
	for (const ObserverPtr<Element>& element : detached_hovered_elements)
	{
		if (Element* live = element.get())
			live->DispatchEvent(EventId::Mouseout, detached_mouseout_parameters);
	}]=])
    string(REPLACE "${owner_before}" "${owner_guarded}" element "${element}")
    set(element_checksum "54f8ec0f05b693d86056dd6b5713e6d5b5e8e3b56d1b8f520841f4f822a4c116")
    if(SHARP_LUA)
        sharp_guard_rmlui_lua_element(element)
        set(element_checksum "0117b47bc20b2b32bff26c0b659579be42e460ae66bee7ba2ff1d9969fefde9b")
    endif()
    sharp_write_guarded_rmlui_source("${output_core}/Element.cpp" "${element}" "${element_checksum}")
endfunction()
