# Use the pinned-source helpers in GuardRmlUiNumbers.cmake.
function(sharp_guard_rmlui_data_views source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/DataView.cpp"
        "dd29fa499ad279edc700f88a858398eeed20ce1488b3e7f7cf4daaa1fc3d5603" source)

    set(remove_pending [=[	// Bindings created since the previous update still belong to the old attachment.
	for (auto it = views_to_add.begin(); it != views_to_add.end();)
	{
		if (*it && (*it)->IsValid() && (*it)->GetElement() == element)
		{
			views_to_remove.push_back(std::move(*it));
			it = views_to_add.erase(it);
		}
		else
			++it;
	}

]=])
    string(REPLACE "void DataViews::OnElementRemove(Element* element)\n{\n"
        "void DataViews::OnElementRemove(Element* element)\n{\n${remove_pending}" source "${source}")

    set(collect_retired [=[		// Native updates can detach an element after the dirty list was built.
		// A still-live element may also have been attached again before this update.
		UnorderedSet<DataView*> retired_views;
		size_t retired_count = 0;
		for (DataView* view : dirty_views)
		{
			while (retired_count < views_to_remove.size())
				retired_views.insert(views_to_remove[retired_count++].get());

]=])
    string(REPLACE "		for (DataView* view : dirty_views)\n		{\n" "${collect_retired}" source "${source}")
    string(REPLACE "			if (view->IsValid())" "			if (view->IsValid() && retired_views.count(view) == 0)" source "${source}")

    sharp_write_guarded_rmlui_source("${output_core}/DataView.cpp" "${source}"
        "84e895556f1284ca17bdf1f9636a1b320bc988325664bcb17408c6a920dea26c")

    # Keep one observed slot per data-for index, even if a generated row leaves the tree.
    sharp_read_pinned_rmlui_source("${source_core}/DataViewDefault.h"
        "6128a24a84881c2e6ed4629c1ca3c0acdae14302246be572487ecd42f91325c7" source)
    string(REPLACE [=[	ElementList elements;]=] [=[	Vector<ObserverPtr<Element>> elements;]=] source "${source}")
    sharp_write_guarded_rmlui_source("${output_core}/DataViewDefault.h" "${source}"
        "ae2daa3f099b3e671d04e18705659cc2fa8e51c81dfc5a3abd494637ab311a36")

    sharp_read_pinned_rmlui_source("${source_core}/DataViewDefault.cpp"
        "b0e05af16620a8a346852d0817339f82be5bf30148dd271ecf1452f0ad93d47d" source)
    string(REPLACE "#include \"DataViewDefault.h\"" "#include \"DataViewDefault.h\"\n#include \"inner_markup_core.hpp\""
        source "${source}")
    string(REPLACE [=[		if (new_rml != previous_rml)
		{
			element->SetInnerRML(new_rml);]=] [=[		if (new_rml != previous_rml && sharp::try_set_inner_markup(*element, new_rml))
		{]=] source "${source}")
    string(REPLACE [=[	for (int i = 0; i < Math::Max(size, num_elements); i++)
	{
		if (i >= num_elements)
		{
			ElementPtr new_element_ptr = Factory::InstanceElement(nullptr, element->GetTagName(), element->GetTagName(), attributes);]=] [=[	Element* parent = element ? element->GetParentNode() : nullptr;
	if (!parent || size < 0)
		return false;

	// Row factories, child hooks and template parsing may change the tree.
	const auto expected_parent = parent->GetObserverPtr();
	auto still_attached = [&]() {
		return expected_parent && IsValid() && GetElement() == element &&
			element->GetParentNode() == parent && element->GetDataModel() == &model;
	};

	// Detached or reparented rows no longer belong to this view. The model
	// already cleared their aliases when they left the original tree.
	auto owned_row = [&](int index) -> Element* {
		Element* row = elements[index].get();
		return row && row->GetParentNode() == parent ? row : nullptr;
	};

	// Retire excess rows even if filling an earlier hole fails below.
	for (int i = size; i < num_elements; ++i)
	{
		if (Element* row = owned_row(i))
		{
			model.EraseAliases(row);
			parent->RemoveChild(row).reset();
			if (!still_attached())
				return result;
		}
	}
	if (num_elements > size)
		elements.resize(size);

	const int retained = Math::Min(size, num_elements);
	int next = 0;
	for (int i = 0; i < size; ++i)
	{
		if (i >= retained || !owned_row(i))
		{
			const String tag = element->GetTagName();
			ElementPtr new_element_ptr = Factory::InstanceElement(nullptr, tag, tag, attributes);
			if (!new_element_ptr || !still_attached())
				return result;

			auto row = new_element_ptr->GetObserverPtr();]=] source "${source}")
    string(REPLACE [=[			Element* new_element = element->GetParentNode()->InsertBefore(std::move(new_element_ptr), element);
			elements.push_back(new_element);

			const String* rml_contents = RMLContents();
			elements[i]->SetInnerRML(rml_contents ? *rml_contents : "");

			RMLUI_ASSERT(i < (int)elements.size());
		}
		if (i >= size)
		{
			model.EraseAliases(elements[i]);
			elements[i]->GetParentNode()->RemoveChild(elements[i]).reset();
			elements[i] = nullptr;
		}
	}

	if (num_elements > size)
		elements.resize(size);]=] [=[			// Find the next surviving sibling only after the factory callback.
			next = Math::Max(next, i + 1);
			while (next < retained && !owned_row(next))
				++next;
			Element* anchor = next < retained ? owned_row(next) : nullptr;
			parent->InsertBefore(std::move(new_element_ptr), anchor ? anchor : element);
			if (!still_attached() || !row || row->GetParentNode() != parent)
				return result;

			if (i < retained)
				elements[i] = std::move(row);
			else
				elements.push_back(std::move(row));

			const String* rml_contents = RMLContents();
			const String markup = rml_contents ? *rml_contents : "";
			if (!sharp::try_set_inner_markup(*elements[i].get(), markup))
			{
				if (still_attached())
				{
					Element* failed_row = owned_row(i);
					elements[i].reset();
					if (failed_row)
					{
						model.EraseAliases(failed_row);
						parent->RemoveChild(failed_row).reset();
					}
				}
				return result;
			}
			if (!still_attached())
				return result;
		}
	}]=] source "${source}")
    sharp_write_guarded_rmlui_source("${output_core}/DataViewDefault.cpp" "${source}"
        "c7e5d8dea32a3e66b77a7aa46d4bca842eece6ab9b67264ff27407de0bd8ac7d")
endfunction()
