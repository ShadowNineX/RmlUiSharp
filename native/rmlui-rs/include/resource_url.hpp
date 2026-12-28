#pragma once

#include "rust/cxx.h"
#include <RmlUi/Core/StringUtilities.h>
#include <RmlUi/Core/URL.h>
#include <charconv>
#include <cstdint>
#include <stdexcept>
#include <string_view>

namespace sharp {

struct ResourceUrlParts {
    const char* protocol;
    const char* login;
    const char* password;
    const char* host;
    const char* path;
    const char* file_name;
    const char* extension;
    const char* pathed_file_name;
    int32_t port;
};

inline bool resource_url_query_supported(const Rml::String& query) {
    constexpr std::string_view hex = "0123456789ABCDEFabcdef";
    for (size_t escape = query.find('%'); escape != Rml::String::npos; escape = query.find('%', escape + 3)) {
        if (query.size() - escape < 3 || hex.find(query[escape + 1]) == std::string_view::npos ||
            hex.find(query[escape + 2]) == std::string_view::npos)
            return false;
    }

    // RmlUi 6.3 indexes key_value[0] even when the second expansion yields no entries.
    Rml::StringList parameters;
    Rml::StringUtilities::ExpandString(parameters, query, '&');
    for (const auto& parameter : parameters) {
        Rml::StringList key_value;
        Rml::StringUtilities::ExpandString(key_value, parameter, '=');
        if (key_value.empty())
            return false;
    }
    return true;
}

inline bool resource_path_query_supported(std::string_view path) {
    const auto query = path.find('?');
    return query == std::string_view::npos || resource_url_query_supported(Rml::String(path.substr(query + 1)));
}

inline bool read_resource_port(std::string_view port, int& value) {
    if (port.empty())
        return false;
    const auto result = std::from_chars(port.data(), port.data() + port.size(), value);
    return result.ec == std::errc{} && result.ptr == port.data() + port.size();
}

inline bool resource_source_url_supported(std::string_view source) {
    const auto colon = source.find(':');
    if (colon != std::string_view::npos && source.substr(colon, 3) == "://") {
        source.remove_prefix(colon + 3);
        // The native parser takes the first '@' anywhere after the protocol.
        const auto login = source.find('@');
        if (login != std::string_view::npos)
            source.remove_prefix(login + 1);
        const auto slash = source.find('/');
        const auto authority = source.substr(0, slash);
        const auto port_delimiter = authority.find(':');
        if (port_delimiter != std::string_view::npos) {
            int port = 0;
            if (!read_resource_port(authority.substr(port_delimiter + 1), port))
                return false;
        }
        if (slash == std::string_view::npos)
            return true;
        source.remove_prefix(slash + 1);
    }
    return resource_path_query_supported(source);
}

inline bool resource_url_authority_supported(std::string_view authority) {
    if (authority.find_first_of("?#") != std::string_view::npos)
        return false;

    const auto at = authority.find('@');
    if (at != std::string_view::npos) {
        if (at == 0 || authority.front() == ':' || authority.find('@', at + 1) != std::string_view::npos)
            return false;
        authority.remove_prefix(at + 1);
    }

    const auto colon = authority.find(':');
    if (colon == std::string_view::npos)
        return true;
    if (colon == 0 || colon + 1 == authority.size())
        return false;

    int parsed = 0;
    return read_resource_port(authority.substr(colon + 1), parsed) && parsed >= 0;
}

inline bool resource_url_input_supported(const Rml::String& source) {
    std::string_view path = source;
    const auto colon = path.find(':');
    if (colon != std::string_view::npos) {
        constexpr std::string_view first = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        const auto scheme = path.substr(0, colon);
        if (scheme.empty() || first.find(scheme.front()) == std::string_view::npos ||
            scheme.find_first_not_of("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+.-") != std::string_view::npos ||
            path.substr(colon, 3) != "://")
            return false;

        path.remove_prefix(colon + 3);
        const auto slash = path.find('/');
        if (!resource_url_authority_supported(path.substr(0, slash)))
            return false;
        if (slash == std::string_view::npos)
            return true;
        path.remove_prefix(slash + 1);

        // The native authority parser searches the entire URL for '@'.
        if (path.find('@') != std::string_view::npos)
            return false;
    }

    return resource_path_query_supported(path);
}

inline void require_resource_source_url(const Rml::String& source) {
    if (!resource_source_url_supported(source))
        throw std::invalid_argument("Unsupported resource source URL.");
}

inline void require_resource_file_path(const Rml::String& path) {
    // StreamFile replaces colons before interpreting the path as a URL.
    if (!resource_path_query_supported(path))
        throw std::invalid_argument("Unsupported resource file path query.");
}

inline bool default_resource_join_supported(const Rml::String& document, const Rml::String& path) {
    if (document.find('?') == Rml::String::npos && path.find_first_of("?:") == Rml::String::npos)
        return true;

    // RmlUi forwards rooted and drive paths without passing them through URL here.
    const auto colon = path.find(':');
    if ((!path.empty() && path.front() == '/') || (colon != Rml::String::npos && colon < path.find_first_of("/\\")))
        return true;

    const auto slash = document.find_last_of("/\\");
    const auto directory = slash == Rml::String::npos ? Rml::String{} : document.substr(0, slash + 1);
    using Rml::StringUtilities::Replace;
    return resource_source_url_supported(Replace(directory, ':', '|') + Replace(path, '\\', '/'));
}

inline bool transfer_resource_url(rust::Str source, size_t destination, size_t write_parts, size_t write_parameter) {
    using WriteParts = int (*)(uintptr_t, const ResourceUrlParts*);
    using WriteParameter = int (*)(uintptr_t, const char*, size_t, const char*, size_t);
    if (!destination || !write_parts || !write_parameter)
        throw std::invalid_argument("The resource URL transfer requires a destination and callbacks.");

    const Rml::String input(source.data(), source.size());
    if (!resource_url_input_supported(input))
        return false;

    Rml::URL url;
    if (!url.SetURL(input))
        return false;

    const auto pathed_file_name = url.GetPathedFileName();
    const ResourceUrlParts parts{url.GetProtocol().c_str(), url.GetLogin().c_str(), url.GetPassword().c_str(),
        url.GetHost().c_str(), url.GetPath().c_str(), url.GetFileName().c_str(), url.GetExtension().c_str(),
        pathed_file_name.c_str(), url.GetPort()};
    if (!reinterpret_cast<WriteParts>(write_parts)(destination, &parts))
        return false;
    for (const auto& parameter : url.GetParameters()) {
        const auto& key = parameter.first;
        const auto& value = parameter.second;
        if (!reinterpret_cast<WriteParameter>(write_parameter)(destination, key.data(), key.size(), value.data(), value.size()))
            return false;
    }
    return true;
}

} // namespace sharp
