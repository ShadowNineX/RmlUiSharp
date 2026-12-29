#pragma once

#include <RmlUi/Core/Context.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/Plugin.h>
#include <cstdint>

namespace sharp {
using PluginEvent = void (*)(int64_t, int, const char*, const char*, const char*);
// Internal event on the existing callback channel. The token is the bridge's model ID.
inline constexpr int managed_data_model_invalidated_event = 11;

// All strings are borrowed for one synchronous callback. In particular, never
// retain an observer or walk the parent chain of an element being destroyed.
class ManagedPlugin final : public Rml::Plugin {
    enum Event {
        Initialize, Shutdown, ContextCreate, ContextDestroy, DocumentOpen, DocumentLoad,
        DocumentUnload, ElementCreate, ElementDestroy, DataModelCreate, DataModelDestroy
    };
    const int64_t token;
    const int events;
    const PluginEvent notify;

    void document(Event event, Rml::ElementDocument* doc) {
        const auto* context = doc->GetContext();
        notify(token, event, context ? context->GetName().c_str() : "", doc->GetSourceURL().c_str(), doc->GetTitle().c_str());
    }

public:
    ManagedPlugin(int64_t token, int events, PluginEvent notify) : token(token), events(events), notify(notify) {}
    int GetEventClasses() override { return events; }
    void OnInitialise() override { notify(token, Initialize, nullptr, nullptr, nullptr); }
    void OnShutdown() override { notify(token, Shutdown, nullptr, nullptr, nullptr); }
    void OnContextCreate(Rml::Context* context) override { notify(token, ContextCreate, context->GetName().c_str(), nullptr, nullptr); }
    void OnContextDestroy(Rml::Context* context) override { notify(token, ContextDestroy, context->GetName().c_str(), nullptr, nullptr); }
    void OnDocumentOpen(Rml::Context* context, const Rml::String& path) override {
        notify(token, DocumentOpen, context->GetName().c_str(), path.c_str(), nullptr);
    }
    void OnDocumentLoad(Rml::ElementDocument* doc) override { document(DocumentLoad, doc); }
    void OnDocumentUnload(Rml::ElementDocument* doc) override { document(DocumentUnload, doc); }
    void OnElementCreate(Rml::Element* element) override {
        notify(token, ElementCreate, element->GetTagName().c_str(), element->GetId().c_str(), nullptr);
    }
    void OnElementDestroy(Rml::Element* element) override {
        notify(token, ElementDestroy, element->GetTagName().c_str(), element->GetId().c_str(), nullptr);
    }
    void OnDataModelCreate(Rml::Context* context, const Rml::String& name) override {
        notify(token, DataModelCreate, context->GetName().c_str(), name.c_str(), nullptr);
    }
    void OnDataModelDestroy(Rml::Context* context, const Rml::String& name) override {
        notify(token, DataModelDestroy, context->GetName().c_str(), name.c_str(), nullptr);
    }
};
} // namespace sharp
