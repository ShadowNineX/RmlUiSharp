#pragma once
#include <RmlUi/Core/Core.h>
#include <RmlUi/Core/FileInterface.h>
#include <RmlUi/Core/RenderInterface.h>
#include <cstddef>
#include <cstdint>
#include <cstdio>
#include <vector>

namespace sharp {
// Decode from one opened stream. Reopening after validation would let a host-provided
// file interface return different bytes on the second open.
inline Rml::TextureHandle load_tga(Rml::RenderInterface& renderer, Rml::Vector2i& dimensions, const Rml::String& source) {
    auto* files = Rml::GetFileInterface();
    if (!files) return {};
    auto file = files->Open(source);
    if (!file) return {};
    struct CloseFile {
        Rml::FileInterface* files;
        Rml::FileHandle file;
        ~CloseFile() { files->Close(file); }
    } close{files, file};
    auto read_exact = [&](void* destination, size_t count) {
        auto* bytes = static_cast<Rml::byte*>(destination);
        while (count) {
            size_t read = files->Read(bytes, count, file);
            if (!read || read > count) return false;
            bytes += read;
            count -= read;
        }
        return true;
    };
    Rml::byte header[18];
    if (!read_exact(header, sizeof(header))) return {};
    const unsigned width = unsigned(header[12]) | (unsigned(header[13]) << 8);
    const unsigned height = unsigned(header[14]) | (unsigned(header[15]) << 8);
    const unsigned bits = header[16];
    const unsigned descriptor = header[17];
    if (header[1] != 0 || header[2] != 2 || !width || !height ||
        (bits != 24 && bits != 32) || (descriptor & 0xc0) != 0) return {};
    // Bound allocations and keep upstream GenerateTexture's signed dimension product in range.
    constexpr uint64_t max_rgba_bytes = 256ull * 1024 * 1024;
    const uint64_t count = uint64_t(width) * height;
    if (count * 4 > max_rgba_bytes) return {};
    // The optional image ID is metadata. Skip it on the already validated stream.
    if (header[0] && !files->Seek(file, header[0], SEEK_CUR)) return {};
    const size_t channels = bits / 8;
    std::vector<Rml::byte> encoded(size_t(count) * channels);
    if (!read_exact(encoded.data(), encoded.size())) return {};
    std::vector<Rml::byte> rgba(size_t(count) * 4);
    const bool top = (descriptor & 0x20) != 0;
    const bool right = (descriptor & 0x10) != 0;
    for (unsigned y = 0; y < height; ++y) {
        for (unsigned x = 0; x < width; ++x) {
            const size_t input = (size_t(y) * width + x) * channels;
            const size_t output = (size_t(top ? y : height - 1 - y) * width + (right ? width - 1 - x : x)) * 4;
            const unsigned alpha = channels == 4 ? encoded[input + 3] : 255;
            rgba[output] = Rml::byte(unsigned(encoded[input + 2]) * alpha / 255);
            rgba[output + 1] = Rml::byte(unsigned(encoded[input + 1]) * alpha / 255);
            rgba[output + 2] = Rml::byte(unsigned(encoded[input]) * alpha / 255);
            rgba[output + 3] = Rml::byte(alpha);
        }
    }
    Rml::Vector2i size{int(width), int(height)};
    auto texture = renderer.GenerateTexture({rgba.data(), rgba.size()}, size);
    if (texture) dimensions = size;
    return texture;
}
} // namespace sharp
