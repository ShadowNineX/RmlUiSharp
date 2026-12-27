#pragma once

#include "host.hpp"
#include <RmlUi/Core/FileInterface.h>
#include <RmlUi/Core/Stream.h>
#include <cmath>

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
    Rml::FileHandle Open(const Rml::String& path) override { return cb.open_file(path.c_str()); }
    size_t Read(void* buffer, size_t size, Rml::FileHandle handle) override { return cb.read_file(handle, buffer, size); }
    bool Seek(Rml::FileHandle handle, long offset, int origin) override { return cb.seek_file(handle, offset, origin) != 0; }
    size_t Tell(Rml::FileHandle handle) override { return cb.tell_file(handle); }
    size_t Length(Rml::FileHandle handle) override { return cb.length_file(handle); }
    void Close(Rml::FileHandle handle) override { cb.close_file(handle); }
};

// The caller owns the stream. Context::LoadDocument reads it synchronously.
class InputStream final : public Rml::Stream {
    Files& files;
    const Rml::FileHandle handle;
public:
    InputStream(Files& files, Rml::FileHandle handle, const Rml::String& url)
        : files(files), handle(handle) { SetStreamDetails(url, MODE_READ); }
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
public:
    explicit System(const Callbacks& cb) : cb(cb) {}
    double GetElapsedTime() override {
        const double seconds = cb.elapsed_time();
        return std::isfinite(seconds) ? seconds : SystemInterface::GetElapsedTime();
    }
    int TranslateString(Rml::String& output, const Rml::String& input) override {
        Rml::String result;
        int count = cb.translate(input.c_str(), &result, append_bytes);
        if (count < 0)
            return SystemInterface::TranslateString(output, input);
        output = std::move(result);
        return count;
    }
    void JoinPath(Rml::String& output, const Rml::String& document, const Rml::String& path) override {
        Rml::String result;
        if (cb.join_path(document.c_str(), path.c_str(), &result, append_bytes))
            output = std::move(result);
        else
            SystemInterface::JoinPath(output, document, path);
    }
    bool LogMessage(Rml::Log::Type type, const Rml::String& message) override {
        int result = cb.log(int(type), message.c_str());
        return result < 0 ? SystemInterface::LogMessage(type, message) : result != 0;
    }
    void SetMouseCursor(const Rml::String& name) override { cb.cursor(name.c_str()); }
    void SetClipboardText(const Rml::String& text) override {
        SystemInterface::SetClipboardText(text);
        cb.copy_text(text.c_str());
    }
    void GetClipboardText(Rml::String& output) override {
        Rml::String text;
        if (cb.paste_text(&text, append_bytes))
            output = std::move(text);
        else
            SystemInterface::GetClipboardText(output);
    }
    void ActivateKeyboard(Rml::Vector2f position, float height) override { cb.keyboard(1, position.x, position.y, height); }
    void DeactivateKeyboard() override { cb.keyboard(0, 0, 0, 0); }
};
} // namespace sharp
