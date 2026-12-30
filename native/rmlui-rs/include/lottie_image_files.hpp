#pragma once

#include "lottie_image_source.hpp"
#include <RmlUi/Core/FileInterface.h>
#include <RmlUi/Core/Plugin.h>
#include <limits>
#include <string_view>

namespace sharp_lottie {
thread_local ExternalImageLoader external_image_loader = nullptr;

inline bool load_external_image(const std::string& directory, const std::string& relative_path, std::string& bytes) {
    constexpr char separators[] = "/\\";
    if (relative_path.empty() || relative_path.find_first_of(separators) == 0 || relative_path.find(':') != std::string::npos)
        return false;

    std::string normalized;
    std::string_view remaining(relative_path);
    while (!remaining.empty()) {
        const auto end = remaining.find_first_of(separators);
        const auto part = remaining.substr(0, end);
        if (part == "..") {
            if (normalized.empty()) return false;
            const auto previous = normalized.find_last_of('/');
            normalized.resize(previous == std::string::npos ? 0 : previous);
        } else if (!part.empty() && part != ".") {
            // Some filesystem providers normalize trailing dots and spaces on Windows.
            if (part.back() == '.' || part.back() == ' ') return false;
            if (!normalized.empty()) normalized += '/';
            normalized += part;
        }
        if (end == std::string_view::npos) break;
        remaining.remove_prefix(end + 1);
    }
    if (normalized.empty()) return false;

    std::string path = directory;
    if (!path.empty() && path.back() != '/' && path.back() != '\\') path += '/';
    path += normalized;
    auto* files = Rml::GetFileInterface();
    return files && files->LoadFile(path, bytes) && !bytes.empty() && bytes.size() <= size_t((std::numeric_limits<int>::max)());
}

class ImageFilesLifetime final : public Rml::Plugin {
    int GetEventClasses() override { return EVT_BASIC; }
    void OnShutdown() override { external_image_loader = nullptr; }
};
inline ImageFilesLifetime image_files_lifetime;
}
