#pragma once

#include <RmlUi/Core/Header.h>
#include <RmlUi/Core/Types.h>

namespace sharp {

RMLUICORE_API void register_document_root_tag(const Rml::String& tag);
RMLUICORE_API void clear_document_root_tags() noexcept;
Rml::ElementPtr instance_document_root(const Rml::String& instancer, const Rml::String& tag);

} // namespace sharp
