function(sharp_stage_rmlui_ime_max_length original staged)
    set(file "Source/Core/Elements/WidgetTextInput.cpp")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${original}/${file}")
    sharp_read_pinned_rmlui_source("${original}/${file}"
        "37d769504add303236a1b5844edbc964bb9cde62b761ae495f03159288b347df" source)
    string(REPLACE [=[		// The requested text value would exceed the length restriction after replacing the original value.
		if (value_length + composition_length - (start - end) > owner->GetMaxLength())
		{
			int new_length = owner->GetMaxLength() - (value_length - composition_length);
			int new_length_byte = StringUtilities::ConvertCharacterOffsetToByteOffset(composition, new_length);]=]
        [=[		// The prefix and suffix are retained. Fit only the replacement into the remaining capacity.
		const int retained_length = value_length - (end - start);
		const int available_length = Math::Max(owner->GetMaxLength() - retained_length, 0);
		if (composition_length > available_length)
		{
			int new_length_byte = StringUtilities::ConvertCharacterOffsetToByteOffset(composition, available_length);]=] source "${source}")
    sharp_write_guarded_rmlui_source("${staged}/${file}" "${source}"
        "74d35f4d290dca36e7d0cf813f38fdbb81d62ae5a0bdff9f6b2e6003a1eaf79a")
endfunction()
