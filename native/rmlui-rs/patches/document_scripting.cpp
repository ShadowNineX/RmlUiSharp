#include "document_scripting.hpp"
#include <RmlUi/Core/Context.h>

namespace sharp {
namespace {

// RmlUi and its host callbacks are confined to the active engine thread.
thread_local DocumentScriptLoader script_loader = nullptr;
thread_local DocumentScriptLoad* current_load = nullptr;

} // namespace

DocumentScriptLoad::DocumentScriptLoad() noexcept : parent(current_load), failed(parent && !parent->succeeded()) {
    current_load = this;
}

DocumentScriptLoad::~DocumentScriptLoad() {
    current_load = parent;
    // A native script can load another document before returning from its own script request.
    if (failed && parent) parent->fail();
}

void set_document_script_loader(DocumentScriptLoader loader) noexcept {
    script_loader = loader;
}

bool load_document_script(Rml::ElementDocument& document, const Rml::String* content, const Rml::String& path, int line) {
    if (current_load && !current_load->succeeded()) return false;
    if (script_loader) {
        const auto* context = document.GetContext();
        const auto& url = document.GetSourceURL();
        const int result = script_loader(context ? context->GetName().c_str() : nullptr, url.data(), url.size(), path.data(),
            path.size(), content ? content->data() : nullptr, content ? content->size() : 0, line);
        if (result < 0) {
            if (current_load) current_load->fail();
            return false;
        }
        if (result > 0) return true;
    }

    if (content)
        document.LoadInlineScript(*content, path, line);
    else
        document.LoadExternalScript(path);
    return !current_load || current_load->succeeded();
}

} // namespace sharp
