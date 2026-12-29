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
endfunction()
