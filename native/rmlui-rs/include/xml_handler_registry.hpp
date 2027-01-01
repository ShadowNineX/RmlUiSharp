#pragma once

#include <RmlUi/Core/XMLParser.h>

namespace sharp {

RMLUICORE_API bool erase_xml_node_handler(const Rml::String& normalized_tag, const Rml::XMLNodeHandler& expected);

} // namespace sharp
