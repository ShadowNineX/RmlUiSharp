# Stop dispatch before delivering a raw Event target that a listener has destroyed.
function(sharp_guard_rmlui_event_dispatch source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/EventDispatcher.cpp"
        "28cb02db44c0346c832b15e3b58ac0c18082ac50ec91c691e786157bc82da74a" dispatcher)

    string(REPLACE [=[	// Instance event
	EventPtr event = Factory::InstanceEvent(target_element, id, type, parameters, interruptible);]=] [=[	// A listener can destroy the target while the Event still holds its raw pointer.
	const ObserverPtr<Element> target = target_element->GetObserverPtr();
	EventPtr event = Factory::InstanceEvent(target.get(), id, type, parameters, interruptible);]=]
        dispatcher "${dispatcher}")
    string(REPLACE [=[	for (const auto& listener_desc : listeners)
	{
		Element* element = listener_desc.element.get();]=] [=[	for (const auto& listener_desc : listeners)
	{
		if (!target)
			return false;

		Element* element = listener_desc.element.get();]=]
        dispatcher "${dispatcher}")
    string(REPLACE [=[	for (auto& element_ptr : default_action_elements)
	{
		if (!event->IsPropagating())]=] [=[	for (auto& element_ptr : default_action_elements)
	{
		Element* live_target = target.get();
		if (!live_target)
			return false;
		if (!event->IsPropagating())]=]
        dispatcher "${dispatcher}")
    string(REPLACE [=[			event->SetPhase(element == target_element ? EventPhase::Target : EventPhase::Bubble);]=] [=[			event->SetPhase(element == live_target ? EventPhase::Target : EventPhase::Bubble);]=]
        dispatcher "${dispatcher}")
    string(REPLACE [=[	bool propagating = event->IsPropagating();

	return propagating;]=] [=[	// The final listener or default action may also have destroyed the target.
	return target && event->IsPropagating();]=]
        dispatcher "${dispatcher}")

    sharp_write_guarded_rmlui_source("${output_core}/EventDispatcher.cpp" "${dispatcher}"
        "b43439eedb2c9287ae124eedd83786b058199ab2d0b4c24bc7ff17fbaa96f19d")
endfunction()
