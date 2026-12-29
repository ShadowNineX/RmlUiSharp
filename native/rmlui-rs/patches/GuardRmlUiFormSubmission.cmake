# Keep native submit and inspection on the same field-collection path.
function(sharp_guard_rmlui_form_submission source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/Elements/ElementForm.cpp"
        "88657a58b3c8d3bcd15b5c08c5b3865694cd4336f9b4df07319d849f4732cb94" form)

    string(REPLACE [=[#include "../../../Include/RmlUi/Core/Elements/ElementForm.h"]=] [=[#include "form_submission.hpp"]=]
        form "${form}")
    string(REPLACE [=[void ElementForm::Submit(const String& name, const String& submit_value)]=] [=[Dictionary SharpFormSubmission::Collect(ElementForm& form, const String& name, const String& submit_value)]=]
        form "${form}")
    string(REPLACE [=[	ElementUtilities::GetElementsByTagName(form_controls, this, "input");
	ElementUtilities::GetElementsByTagName(form_controls, this, "textarea");
	ElementUtilities::GetElementsByTagName(form_controls, this, "select");]=] [=[	ElementUtilities::GetElementsByTagName(form_controls, &form, "input");
	ElementUtilities::GetElementsByTagName(form_controls, &form, "textarea");
	ElementUtilities::GetElementsByTagName(form_controls, &form, "select");]=]
        form "${form}")
    string(REPLACE [=[	DispatchEvent(EventId::Submit, values);]=] [=[	return values;
}

void ElementForm::Submit(const String& name, const String& submit_value)
{
	DispatchEvent(EventId::Submit, SharpFormSubmission::Collect(*this, name, submit_value));]=]
        form "${form}")

    sharp_write_guarded_rmlui_source("${output_core}/Elements/ElementForm.cpp" "${form}"
        "8fa0984168cd0c2a36338d958a42776f55a9704917bf3e9a4742a167f0e89a53")
endfunction()
