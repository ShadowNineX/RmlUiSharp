#pragma once

#include <RmlUi/Core/Header.h>

namespace Rml {
class Element;

namespace SharpDataBindingApplication {
RMLUICORE_API bool ApplyNew(Element* element);
RMLUICORE_API void Clear() noexcept;
void Forget(Element* element);
}
}
