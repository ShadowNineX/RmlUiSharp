#pragma once

#include <RmlUi/Core/ElementDocument.h>
#include <cstddef>

namespace sharp {

using DocumentScriptLoader = int (*)(const char* context, const char* document_url, std::size_t document_url_size,
    const char* path, std::size_t path_size, const char* content, std::size_t content_size, int line);

RMLUICORE_API void set_document_script_loader(DocumentScriptLoader loader) noexcept;
RMLUICORE_API bool load_document_script(Rml::ElementDocument& document, const Rml::String* content,
    const Rml::String& path, int line);

class DocumentScriptLoad {
    DocumentScriptLoad* parent;
    bool failed = false;

public:
    DocumentScriptLoad() noexcept;
    ~DocumentScriptLoad();
    DocumentScriptLoad(const DocumentScriptLoad&) = delete;
    DocumentScriptLoad& operator=(const DocumentScriptLoad&) = delete;

    bool succeeded() const noexcept { return !failed; }
    void fail() noexcept { failed = true; }
};

} // namespace sharp
