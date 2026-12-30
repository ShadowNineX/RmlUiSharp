#include "document_scripting.hpp"
#include <RmlUi/Core/Context.h>

namespace sharp {
namespace {

// RmlUi and its host callbacks are confined to the active engine thread.
thread_local DocumentScriptLoader script_loader = nullptr;

} // namespace

void set_document_script_loader(DocumentScriptLoader loader) noexcept {
    script_loader = loader;
}

void load_document_script(Rml::ElementDocument& document, const Rml::String* content, const Rml::String& path, int line) {
    if (script_loader) {
        const auto* context = document.GetContext();
        const auto& url = document.GetSourceURL();
        if (script_loader(context ? context->GetName().c_str() : nullptr, url.data(), url.size(), path.data(),
                path.size(), content ? content->data() : nullptr, content ? content->size() : 0, line))
            return;
    }

    if (content)
        document.LoadInlineScript(*content, path, line);
    else
        document.LoadExternalScript(path);
}

} // namespace sharp
