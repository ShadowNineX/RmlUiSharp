#pragma once

#include <RmlUi/Core/ElementDocument.h>
#include <cstddef>

namespace sharp {

using DocumentScriptLoader = int (*)(const char* context, const char* document_url, std::size_t document_url_size,
    const char* path, std::size_t path_size, const char* content, std::size_t content_size, int line);

RMLUICORE_API void set_document_script_loader(DocumentScriptLoader loader) noexcept;
RMLUICORE_API void load_document_script(Rml::ElementDocument& document, const Rml::String* content,
    const Rml::String& path, int line);

} // namespace sharp
