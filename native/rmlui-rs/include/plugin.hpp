#pragma once

#include <RmlUi/Core/Context.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/Plugin.h>
#include <cstdint>

namespace sharp {
using PluginEvent = void (*)(int64_t, int, const char*, const char*, const char*, int64_t);
// Internal event on the existing callback channel. The token is the bridge's model ID.
inline constexpr int managed_data_model_invalidated_event = 11;

class Engine;

// All strings are borrowed for one synchronous callback. In particular, never
// retain an observer or walk the parent chain of an element being destroyed.
class ManagedPlugin final : public Rml::Plugin {
    enum Event {
        Initialize, Shutdown, ContextCreate, ContextDestroy, DocumentOpen, DocumentLoad,
        DocumentUnload, ElementCreate, ElementDestroy, DataModelCreate, DataModelDestroy
    };
    Engine& engine;
    const int64_t token;
    const int events;
    const PluginEvent callback;

    void notify(Event event, const char* first = nullptr, const char* second = nullptr,
                const char* third = nullptr, int64_t document_handle = 0) const {
        callback(token, event, first, second, third, document_handle);
    }

    void document(Event event, Rml::ElementDocument* doc);

public:
    ManagedPlugin(Engine& engine, int64_t token, int events, PluginEvent callback)
        : engine(engine), token(token), events(events), callback(callback) {}
    int GetEventClasses() override { return events; }
    void OnInitialise() override { notify(Initialize); }
    void OnShutdown() override { notify(Shutdown); }
    void OnContextCreate(Rml::Context* context) override { notify(ContextCreate, context->GetName().c_str()); }
    void OnContextDestroy(Rml::Context* context) override { notify(ContextDestroy, context->GetName().c_str()); }
    void OnDocumentOpen(Rml::Context* context, const Rml::String& path) override {
        notify(DocumentOpen, context->GetName().c_str(), path.c_str());
    }
    void OnDocumentLoad(Rml::ElementDocument* doc) override { document(DocumentLoad, doc); }
    void OnDocumentUnload(Rml::ElementDocument* doc) override { document(DocumentUnload, doc); }
    void OnElementCreate(Rml::Element* element) override {
        notify(ElementCreate, element->GetTagName().c_str(), element->GetId().c_str());
    }
    void OnElementDestroy(Rml::Element* element) override {
        notify(ElementDestroy, element->GetTagName().c_str(), element->GetId().c_str());
    }
    void OnDataModelCreate(Rml::Context* context, const Rml::String& name) override {
        notify(DataModelCreate, context->GetName().c_str(), name.c_str());
    }
    void OnDataModelDestroy(Rml::Context* context, const Rml::String& name) override {
        notify(DataModelDestroy, context->GetName().c_str(), name.c_str());
    }
};
} // namespace sharp
