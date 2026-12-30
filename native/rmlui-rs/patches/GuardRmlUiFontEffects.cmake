# Keep a failed custom font preparation pending on its ElementText until render.
function(sharp_guard_rmlui_font_effects source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/ElementText.cpp"
        "40f2c958c52d5030f140fbe8004dc2a6e2f03c50dadd16866d0eb1e8cd673657" element_text)

    string(REPLACE "#include \"TransformState.h\""
        "#include \"TransformState.h\"\n#include \"font_effects_retry.hpp\"" element_text "${element_text}")
    string(REPLACE [=[	if (font_effects_dirty && UpdateFontEffects())
		geometry_dirty = true;]=] [=[	if (font_effects_dirty && UpdateFontEffects())
		geometry_dirty = true;
	if (font_effects_handle == sharp::font_effects_retry)
		return;]=] element_text "${element_text}")
    string(REPLACE [=[void ElementText::AddLine(Vector2f line_position, String line)
{
	if (font_effects_dirty)]=] [=[void ElementText::AddLine(Vector2f line_position, String line)
{
	// An element with a failed preparation tries again on its next render.
	if (font_effects_dirty && font_effects_handle != sharp::font_effects_retry)]=] element_text "${element_text}")
    string(REPLACE [=[	if (new_font_effects_handle != font_effects_handle)]=] [=[	if (new_font_effects_handle == sharp::font_effects_retry)
	{
		font_effects_handle = new_font_effects_handle;
		font_effects_dirty = true;
		return false;
	}
	if (new_font_effects_handle != font_effects_handle)]=] element_text "${element_text}")

    sharp_write_guarded_rmlui_source("${output_core}/ElementText.cpp" "${element_text}"
        "0265fb9f64df88fcafb22dd345f7803f0c12c42938f6c471d500c39879ba216d")

    # Pinned 6.3 initializes every built-in effect with fingerprint zero. Only
    # ManagedFontEffect seeds it before parsing, and only after replacement.
    # Keep the original type/property hash unchanged for all unseeded effects.
    sharp_read_pinned_rmlui_source("${source_core}/FontEffect.cpp"
        "b3e3fa7c18629f11f08ec9ece69f81a2a5ff133c1d662da14b4eec472883b7f4" font_effect)
    sharp_read_pinned_rmlui_source("${source_core}/PropertyParserFontEffect.cpp"
        "f341077dcbc6775f35bbb3dda666c23fdcf92ee2672c94ed9aa11f24bef33329" parser)
    string(REPLACE "font_effect->SetFingerprint(fingerprint);"
        [=[if (const size_t generation = font_effect->GetFingerprint())
					Utilities::HashCombine(fingerprint, generation);
				font_effect->SetFingerprint(fingerprint);]=] parser "${parser}")
    sharp_write_guarded_rmlui_source("${output_core}/PropertyParserFontEffect.cpp" "${parser}"
        "7fdfd26cbce37371761ce490fb7469a8bdc8e3a444f261d6f56660d7c0d922a9")
endfunction()
