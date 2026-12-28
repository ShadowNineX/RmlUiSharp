#pragma once

#include <RmlUi/Core/Types.h>

namespace sharp {

// DecoratorInstancerInterface in 6.3 does not expose its PropertySource. Read the base path
// from its synchronous GetTexture -> LoadTexture -> JoinPath call before that view is lost.
class DecoratorPathCapture {
    inline static thread_local DecoratorPathCapture* current = nullptr;
    DecoratorPathCapture* previous;
    const Rml::String& source;

public:
    Rml::String definition_source;
    bool recorded = false;

    explicit DecoratorPathCapture(const Rml::String& source) noexcept : previous(current), source(source) { current = this; }
    ~DecoratorPathCapture() { current = previous; }
    DecoratorPathCapture(const DecoratorPathCapture&) = delete;
    DecoratorPathCapture& operator=(const DecoratorPathCapture&) = delete;

    static void on_join_path(const Rml::String& document, const Rml::String& path) {
        if (current && &current->source == &path) {
            current->definition_source = document;
            current->recorded = true;
        }
    }
};

} // namespace sharp
