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
endfunction()
