#pragma once

#include <RmlUi/Core/Dictionary.h>
#include <RmlUi/Core/Elements/ElementForm.h>

namespace Rml::SharpFormSubmission {

RMLUICORE_API Dictionary Collect(ElementForm& form, const String& name, const String& submit_value);

} // namespace Rml::SharpFormSubmission
