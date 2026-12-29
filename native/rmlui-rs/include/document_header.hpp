#pragma once

#include <Core/DocumentHeader.h>
#include "resource_url.hpp"
#include <RmlUi/Core/Core.h>
#include <RmlUi/Core/ElementDocument.h>
#include <RmlUi/Core/SystemInterface.h>
#include <algorithm>
#include <exception>
#include <limits>

namespace sharp {

using WriteHeaderResource = int (*)(void*, int, const char*, size_t, const char*, size_t, int);
using ReadDocumentHeader = int (*)(uintptr_t, void*, WriteHeaderResource);

struct DocumentHeaderTransfer {
    Rml::DocumentHeader header;
    std::exception_ptr error;

    static int write(void* destination, int kind, const char* path, size_t path_size, const char* text,
        size_t text_size, int line) noexcept {
        auto& self = *static_cast<DocumentHeaderTransfer*>(destination);
        try {
            if (!path || !path_size || (!text && text_size) || line < 0)
                throw std::invalid_argument("Invalid document header resource.");
            Rml::DocumentHeader::Resource resource;
            resource.path.assign(path, path_size);
            resource.line = line;
            resource.is_inline = line > 0;
            if (resource.is_inline) {
                require_resource_source_url(resource.path);
                if (text_size) resource.content.assign(text, text_size);
                if (kind == 1 && std::count(resource.content.begin(), resource.content.end(), '\n') >
                        std::numeric_limits<int>::max() - line)
                    throw std::invalid_argument("The inline stylesheet source line is out of range.");
                if (kind == 2 && resource.path.find_first_of("\r\n") != Rml::String::npos)
                    throw std::invalid_argument("An inline script source URL must be a single line.");
            } else {
                require_resource_file_path(resource.path);
                require_resource_source_url(resource.path);
            }
            switch (kind) {
                case 0:
                    if (resource.is_inline) throw std::invalid_argument("Templates require a path.");
                    self.header.template_resources.push_back(std::move(resource.path));
                    break;
                case 1: self.header.rcss.push_back(std::move(resource)); break;
                case 2: self.header.scripts.push_back(std::move(resource)); break;
                default: throw std::invalid_argument("Unknown document header resource kind.");
            }
            return 1;
        } catch (...) {
            self.error = std::current_exception();
            return 0;
        }
    }

    void resolve_links(Rml::DocumentHeader::ResourceList& resources) const {
        using Rml::StringUtilities::Replace;
        const auto base = Replace(header.source, '|', ':');
        for (auto& resource : resources) {
            if (resource.is_inline) continue;
            Rml::String joined;
            Rml::GetSystemInterface()->JoinPath(joined, base, Replace(resource.path, '|', ':'));
            resource.path = Replace(joined, ':', '|');
            require_resource_file_path(resource.path);
            require_resource_source_url(resource.path);
        }
    }
};

inline void process_document_header(Rml::ElementDocument& document, Rml::String source, Rml::String title,
    uintptr_t resources, uintptr_t read_resources, bool resolve_links = true) {
    if (!resources || !read_resources) throw std::invalid_argument("Missing document header resources.");
    require_resource_source_url(source);
    DocumentHeaderTransfer transfer;
    transfer.header.source = std::move(source);
    transfer.header.title = std::move(title);
    const auto read = reinterpret_cast<ReadDocumentHeader>(read_resources);
    if (!read(resources, &transfer, DocumentHeaderTransfer::write)) {
        if (transfer.error) std::rethrow_exception(transfer.error);
        throw std::runtime_error("Could not read the document header resources.");
    }
    // Native parser snapshots already contain resolved RCSS and script links.
    // Template paths are resolved by DocumentHeader during native merging.
    if (resolve_links) {
        transfer.resolve_links(transfer.header.rcss);
        transfer.resolve_links(transfer.header.scripts);
    }
    document.ProcessHeader(&transfer.header);
}

} // namespace sharp
