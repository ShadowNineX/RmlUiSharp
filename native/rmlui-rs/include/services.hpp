#pragma once

#include "host.hpp"
#include "decorator_path_capture.hpp"
#include "resource_url.hpp"
#include <RmlUi/Core/FileInterface.h>
#include <RmlUi/Core/Stream.h>
#include <cmath>
#include <stdexcept>
#include <utility>

namespace sharp {

// Append while the caller owns the buffer. No allocation crosses a module boundary.
inline int append_bytes(void* destination, const uint8_t* bytes, size_t count) noexcept {
    try {
        if (count)
            static_cast<Rml::String*>(destination)->append(reinterpret_cast<const char*>(bytes), count);
        return 1;
    } catch (...) { return 0; }
}

class Files final : public Rml::FileInterface {
    const Callbacks& cb;
public:
    explicit Files(const Callbacks& cb) : cb(cb) {}
    Rml::FileHandle Open(const Rml::String& path) override { return path.empty() ? 0 : cb.open_file(path.c_str()); }
    size_t Read(void* buffer, size_t size, Rml::FileHandle handle) override { return cb.read_file(handle, buffer, size); }
    bool Seek(Rml::FileHandle handle, long offset, int origin) override { return cb.seek_file(handle, offset, origin) != 0; }
    size_t Tell(Rml::FileHandle handle) override { return cb.tell_file(handle); }
    size_t Length(Rml::FileHandle handle) override { return cb.length_file(handle); }
    void Close(Rml::FileHandle handle) override { cb.close_file(handle); }
    bool LoadFile(const Rml::String& path, Rml::String& out_data) override {
        if (path.empty()) return false;
        if (!cb.load_file)
            return Rml::FileInterface::LoadFile(path, out_data);
        Rml::String data;
        if (!cb.load_file(path.c_str(), &data, append_bytes))
            return false;
        out_data = std::move(data);
        return true;
    }
};

// The caller owns the stream. Context::LoadDocument reads it synchronously.
class InputStream final : public Rml::Stream {
    Files& files;
    const Rml::FileHandle handle;
public:
    InputStream(Files& files, Rml::FileHandle handle, const Rml::String& url)
        : files(files), handle(handle) {
        require_resource_source_url(url);
        SetStreamDetails(url, MODE_READ);
    }
    size_t Length() const override { return files.Length(handle); }
    size_t Tell() const override { return files.Tell(handle); }
    bool Seek(long offset, int origin) const override { return files.Seek(handle, offset, origin); }
    size_t Read(void* buffer, size_t size) const override { return files.Read(buffer, size, handle); }
    bool IsReadReady() override { return true; }
    bool IsWriteReady() override { return false; }
    size_t Write(const void*, size_t) override { return 0; }
    size_t Truncate(size_t) override { return 0; }
};

class System final : public Rml::SystemInterface {
    const Callbacks& cb;
    bool require_path_join = false;

public:
    class CheckedPathJoin {
        bool& required;
        const bool previous;
    public:
        explicit CheckedPathJoin(bool& required) noexcept : required(required), previous(std::exchange(required, true)) {}
        ~CheckedPathJoin() { required = previous; }
        CheckedPathJoin(const CheckedPathJoin&) = delete;
        CheckedPathJoin& operator=(const CheckedPathJoin&) = delete;
    };

    explicit System(const Callbacks& cb) : cb(cb) {}
    CheckedPathJoin check_path_join() noexcept { return CheckedPathJoin(require_path_join); }
    double GetElapsedTime() override {
        if (!cb.elapsed_time) return SystemInterface::GetElapsedTime();
        const double seconds = cb.elapsed_time();
        return std::isfinite(seconds) ? seconds : SystemInterface::GetElapsedTime();
    }
    int TranslateString(Rml::String& output, const Rml::String& input) override {
        if (!cb.elapsed_time) return SystemInterface::TranslateString(output, input);
        Rml::String result;
        int count = cb.translate(input.c_str(), &result, append_bytes);
        if (count < 0)
            return SystemInterface::TranslateString(output, input);
        output = std::move(result);
        return count;
    }
    void JoinPath(Rml::String& output, const Rml::String& document, const Rml::String& path) override {
        DecoratorPathCapture::on_join_path(document, path);
        Rml::String joined;
        const int status = cb.elapsed_time ? cb.join_path(document.c_str(), path.c_str(), &joined, append_bytes) : 0;
        if (status < 0 && require_path_join)
            throw std::runtime_error("The texture path resolver failed.");
        if (status <= 0) {
            if (!default_resource_join_supported(document, path)) {
                output.clear();
                Rml::Log::Message(Rml::Log::LT_WARNING, "Ignored a malformed resource path or URL.");
                return;
            }
            SystemInterface::JoinPath(joined, document, path);
        }
        // A joined path may be reparsed by a resource file stream or template loader.
        if (!resource_path_query_supported(joined) || !resource_source_url_supported(joined)) {
            output.clear();
            Rml::Log::Message(Rml::Log::LT_WARNING, "Ignored a malformed resource path or URL.");
            return;
        }
        output = std::move(joined);
    }
    bool LogMessage(Rml::Log::Type type, const Rml::String& message) override {
        if (!cb.elapsed_time) return SystemInterface::LogMessage(type, message);
        int result = cb.log(int(type), message.c_str());
        return result < 0 ? SystemInterface::LogMessage(type, message) : result != 0;
    }
    void SetMouseCursor(const Rml::String& name) override {
        if (cb.elapsed_time) cb.cursor(name.c_str());
        else SystemInterface::SetMouseCursor(name);
    }
    void SetClipboardText(const Rml::String& text) override {
        SystemInterface::SetClipboardText(text);
        if (cb.elapsed_time) cb.copy_text(text.c_str());
    }
    void GetClipboardText(Rml::String& output) override {
        Rml::String text;
        if (cb.elapsed_time && cb.paste_text(&text, append_bytes))
            output = std::move(text);
        else
            SystemInterface::GetClipboardText(output);
    }
    void ActivateKeyboard(Rml::Vector2f position, float height) override {
        if (cb.elapsed_time) cb.keyboard(1, position.x, position.y, height);
        else SystemInterface::ActivateKeyboard(position, height);
    }
    void DeactivateKeyboard() override {
        if (cb.elapsed_time) cb.keyboard(0, 0, 0, 0);
        else SystemInterface::DeactivateKeyboard();
    }
};
} // namespace sharp
