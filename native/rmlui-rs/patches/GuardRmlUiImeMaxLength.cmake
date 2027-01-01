function(sharp_stage_rmlui_ime_max_length original staged)
    set(file "Source/Core/Elements/WidgetTextInput.cpp")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${original}/${file}")
    sharp_read_pinned_rmlui_source("${original}/${file}"
        "37d769504add303236a1b5844edbc964bb9cde62b761ae495f03159288b347df" source)
    string(REPLACE [=[void WidgetTextInputContext::CommitComposition(StringView composition)
{
	int start_byte, end_byte;
	owner->GetCompositionRange(start_byte, end_byte);

	// No composition to commit.
	if (start_byte == 0 && end_byte == 0)
		return;

	String value = owner->GetAttributeValue();

	// If the text input has a length restriction, we have to shorten the composition string.
	if (owner->GetMaxLength() >= 0)
	{
		int start = StringUtilities::ConvertByteOffsetToCharacterOffset(value, start_byte);
		int end = StringUtilities::ConvertByteOffsetToCharacterOffset(value, end_byte);

		int value_length = (int)StringUtilities::LengthUTF8(value);
		int composition_length = (int)StringUtilities::LengthUTF8(composition);

		// The requested text value would exceed the length restriction after replacing the original value.
		if (value_length + composition_length - (start - end) > owner->GetMaxLength())
		{
			int new_length = owner->GetMaxLength() - (value_length - composition_length);
			int new_length_byte = StringUtilities::ConvertCharacterOffsetToByteOffset(composition, new_length);
			composition = StringView(composition.begin(), composition.begin() + new_length_byte);
		}
	}

	RMLUI_ASSERTMSG(end_byte >= start_byte, "Invalid end character offset.");
	value.replace(start_byte, end_byte - start_byte, composition.begin(), composition.size());

	element->SetValue(value);
}]=]
        [=[void WidgetTextInputContext::CommitComposition(StringView composition)
{
	owner->CommitComposition(composition);
}

void WidgetTextInput::CommitComposition(StringView composition)
{
	int display_start, display_end;
	GetCompositionRange(display_start, display_end);
	if (display_start == 0 && display_end == 0)
		return;

	String value = GetAttributeValue();
	const int start = DisplayIndexToAttributeIndex(display_start, value);
	const int end = DisplayIndexToAttributeIndex(display_end, value);
	RMLUI_ASSERTMSG(end >= start, "Invalid end character offset.");

	String replacement(composition.begin(), composition.end());
	SanitizeValue(replacement);
	const int max_length = GetMaxLength();
	if (max_length >= 0)
	{
		const size_t selected_length = StringUtilities::LengthUTF8(StringView(value, start, end - start));
		const size_t retained_length = StringUtilities::LengthUTF8(value) - selected_length;
		const int available_length = retained_length < (size_t)max_length ? max_length - (int)retained_length : 0;
		ClampValue(replacement, available_length);
	}

	value.replace(start, end - start, replacement);
	parent->SetValue(value);
}]=] source "${source}")
    sharp_write_guarded_rmlui_source("${staged}/${file}" "${source}"
        "ed4b5ddba93b41df623b7221d7e26bb518bc936f2d7ade12ac8a60fd77e8a712")
endfunction()
