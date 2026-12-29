# Keep deferred debugger document destruction independent of the plugin's lifetime.
function(sharp_guard_rmlui_debugger source output)
    sharp_read_pinned_rmlui_source("${source}"
        "e4e3d0a0a1962ec5bba35f1f011377f7dbf36ebf24d36cd621d4177f96bef93d" plugin)

    string(REPLACE [=[DebuggerPlugin* DebuggerPlugin::instance = nullptr;]=] [=[DebuggerPlugin* DebuggerPlugin::instance = nullptr;

// Unloaded documents retain their instancer until their context next updates or is destroyed.
// Keep these stateless instancers in the module, and restore the application's slots on teardown.
template <typename T>
struct DebuggerFactorySlot {
	explicit DebuggerFactorySlot(const char* name) : tag(name) {}
	void Install()
	{
		previous = Factory::GetElementInstancer(tag);
		Factory::RegisterElementInstancer(tag, &instancer);
	}
	void Restore()
	{
		if (Factory::GetElementInstancer(tag) == &instancer)
			Factory::RegisterElementInstancer(tag, previous);
		previous = nullptr;
	}
	const char* tag;
	ElementInstancerGeneric<T> instancer;
	ElementInstancer* previous = nullptr;
};

static DebuggerFactorySlot<ElementContextHook> hook_factory("debug-hook");
static DebuggerFactorySlot<ElementDebugDocument> document_factory("debug-document");
// The root dispatcher owns raw listener entries. Remove them before EventListener dies,
// even if the host closes the info window outside DebuggerPlugin::ReleaseElements.
class DetachingElementInfo final : public ElementInfo {
public:
	using ElementInfo::ElementInfo;
	~DetachingElementInfo() override { Listen(nullptr); }

	void Listen(Context* new_context);

private:
	Context* debug_context = nullptr;
};
static DebuggerFactorySlot<DetachingElementInfo> info_factory("debug-info");
static DebuggerFactorySlot<ElementLog> log_factory("debug-log");
static DebuggerFactorySlot<ElementDataModels> data_factory("debug-data-models");]=]
        plugin "${plugin}")
    string(REPLACE [=[	hook_element_instancer = MakeUnique<ElementInstancerGeneric<ElementContextHook>>();
	Factory::RegisterElementInstancer("debug-hook", hook_element_instancer.get());]=] [=[	hook_factory.Install();]=]
        plugin "${plugin}")
    string(REPLACE [=[	debug_document_instancer = MakeUnique<ElementInstancerGeneric<ElementDebugDocument>>();
	Factory::RegisterElementInstancer("debug-document", debug_document_instancer.get());]=] [=[	document_factory.Install();]=]
        plugin "${plugin}")
    string(REPLACE [=[	info_element_instancer = MakeUnique<ElementInstancerGeneric<ElementInfo>>();
	Factory::RegisterElementInstancer("debug-info", info_element_instancer.get());]=] [=[	info_factory.Install();]=]
        plugin "${plugin}")
    string(REPLACE [=[	log_element_instancer = MakeUnique<ElementInstancerGeneric<ElementLog>>();
	Factory::RegisterElementInstancer("debug-log", log_element_instancer.get());]=] [=[	log_factory.Install();]=]
        plugin "${plugin}")
    string(REPLACE [=[	data_explorer_element_instancer = MakeUnique<ElementInstancerGeneric<ElementDataModels>>();
	Factory::RegisterElementInstancer("debug-data-models", data_explorer_element_instancer.get());]=] [=[	data_factory.Install();]=]
        plugin "${plugin}")
    string(REPLACE [=[DebuggerPlugin::~DebuggerPlugin()
{]=] [=[DebuggerPlugin::~DebuggerPlugin()
{
	hook_factory.Restore();
	document_factory.Restore();
	info_factory.Restore();
	log_factory.Restore();
	data_factory.Restore();]=]
        plugin "${plugin}")
    string(REPLACE [=[	hook_element_instancer.reset();

]=] [=[]=]
        plugin "${plugin}")
    string(REPLACE [=[void DebuggerPlugin::OnElementDestroy(Element* element)
{]=] [=[void DebuggerPlugin::OnElementDestroy(Element* element)
{
	// A target can unload its documents before the next switch or detach.
	if (element == hook_element)
		hook_element = nullptr;
]=]
        plugin "${plugin}")
    string(REPLACE [=[		debug_context->UnloadDocument(hook_element);
		hook_element = nullptr;]=] [=[		auto* hook = hook_element;
		hook_element = nullptr;
		debug_context->UnloadDocument(hook);]=]
        plugin "${plugin}")
    string(REPLACE [=[	if (info_element)
		SetupInfoListeners(nullptr);

	if (host_context)]=] [=[	if (info_element)
		SetupInfoListeners(nullptr);

	// Host update releases previously closed hooks too. Drop the pointer before any update.
	if (debug_context && hook_element)
	{
		auto* hook = hook_element;
		hook_element = nullptr;
		debug_context->UnloadDocument(hook);
	}

	if (host_context)]=]
        plugin "${plugin}")
    string(REPLACE [=[

	if (debug_context)
	{
		if (hook_element)
		{
			debug_context->UnloadDocument(hook_element);
			hook_element = nullptr;
		}

		// Update to release documents before the plugin gets deleted.
		// Helps avoid cleanup crashes.
		debug_context->Update();
	}
]=] [=[

]=]
        plugin "${plugin}")
    string(REPLACE [=[void DebuggerPlugin::SetVisible(bool visibility)
{]=] [=[void DebuggerPlugin::SetVisible(bool visibility)
{
	if (!menu_element || !menu_element->GetParentNode())
		return;]=]
        plugin "${plugin}")
    string(REPLACE [=[	return menu_element->IsVisible();]=] [=[	return menu_element && menu_element->GetParentNode() && menu_element->IsVisible();]=]
        plugin "${plugin}")
    string(REPLACE [=[		ReleaseElements();
		Log::Message(Log::LT_ERROR,]=] [=[		// Never pass a document already being destroyed back to UnloadDocument.
		if (element == menu_element)
			menu_element = nullptr;
		if (element == info_element)
			info_element = nullptr;
		if (element == data_explorer_element)
			data_explorer_element = nullptr;
		if (element == log_element)
		{
			// Synchronous unload handlers on the other documents may log messages.
			log_element = nullptr;
			if (log_interface)
			{
				Rml::SetSystemInterface(application_interface);
				application_interface = nullptr;
				log_interface.reset();
			}
		}
		ReleaseElements();
		Log::Message(Log::LT_ERROR,]=]
        plugin "${plugin}")
    string(REPLACE [=[void DebuggerPlugin::ProcessEvent(Event& event)
{]=] [=[void DebuggerPlugin::ProcessEvent(Event& event)
{
	if (!menu_element || !menu_element->GetParentNode())
		return;]=]
        plugin "${plugin}")
    string(REPLACE [=[void DebuggerPlugin::SetupInfoListeners(Rml::Context* new_context)
{
	RMLUI_ASSERT(info_element);]=] [=[void DebuggerPlugin::SetupInfoListeners(Rml::Context* new_context)
{
	RMLUI_ASSERT(info_element);
	static_cast<DetachingElementInfo*>(info_element)->Listen(new_context);
}

void DetachingElementInfo::Listen(Context* new_context)
{
	auto* info_element = this;]=]
        plugin "${plugin}")
    string(REPLACE [=[		new_context->AddEventListener("mouseout", info_element, true);
	}]=] [=[		new_context->AddEventListener("mouseout", info_element, true);
	}
	debug_context = new_context;]=]
        plugin "${plugin}")
    sharp_write_guarded_rmlui_source("${output}" "${plugin}"
        "6eb14b958afc280346bca87ff9b8148f31e78bfccabc9ea841439f1990ef6730")
endfunction()

function(sharp_guard_rmlui_debugger_log source output)
    sharp_read_pinned_rmlui_source("${source}"
        "e2280b9dd1f19bb0eb732341e9d2c52ea01a0ed043db6dec2a20fc089a0b523c" log_source)

    string(REPLACE [=[#include <limits.h>]=] [=[#include <limits.h>
#include <unordered_map>]=]
        log_source "${log_source}")
    string(REPLACE [=[RMLUI_RTTI_Define(ElementLog)]=] [=[RMLUI_RTTI_Define(ElementLog)

// The beacon is an independently closeable host document. Keep its observer private
// to this translation unit so the pinned ElementLog layout stays unchanged.
static std::unordered_map<ElementLog*, ObserverPtr<Element>> beacon_observers;

static bool HasLiveBeacon(ElementLog* log)
{
	const auto entry = beacon_observers.find(log);
	return entry != beacon_observers.end() && entry->second;
}]=]
        log_source "${log_source}")
    string(REPLACE [=[ElementLog::~ElementLog()
{]=] [=[ElementLog::~ElementLog()
{
	if (!HasLiveBeacon(this))
		beacon = nullptr;
	beacon_observers.erase(this);]=]
        log_source "${log_source}")
    string(REPLACE [=[	beacon->SetId("rmlui-debug-log-beacon");]=] [=[	beacon_observers.emplace(this, beacon->GetObserverPtr());
	beacon->SetId("rmlui-debug-log-beacon");]=]
        log_source "${log_source}")
    string(REPLACE [=[		if (beacon != nullptr)
		{]=] [=[		if (beacon && HasLiveBeacon(this) && beacon->GetParentNode())
		{]=]
        log_source "${log_source}")
    string(REPLACE [=[	// Only process events if we're visible
	if (beacon != nullptr)]=] [=[	if (event.GetTargetElement())]=]
        log_source "${log_source}")
    string(REPLACE [=[			if (event.GetTargetElement() == beacon->GetFirstChild())]=] [=[			if (beacon && HasLiveBeacon(this) && event.GetTargetElement() == beacon->GetFirstChild())]=]
        log_source "${log_source}")
    string(REPLACE [=[				beacon->SetProperty(PropertyId::Visibility, Property(Style::Visibility::Hidden));]=] [=[				if (beacon && HasLiveBeacon(this))
					beacon->SetProperty(PropertyId::Visibility, Property(Style::Visibility::Hidden));]=]
        log_source "${log_source}")
    sharp_write_guarded_rmlui_source("${output}" "${log_source}"
        "d389e786b527e680c37fc57fd686e591d505fe0938d8f97dba6059df8c98b337")
endfunction()
