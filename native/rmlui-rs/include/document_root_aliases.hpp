#pragma once

#include <RmlUi/Core/Types.h>

namespace sharp {

void register_document_root_tag(const Rml::String& tag);
void clear_document_root_tags() noexcept;
Rml::ElementPtr instance_document_root(const Rml::String& instancer, const Rml::String& tag);

} // namespace sharp
