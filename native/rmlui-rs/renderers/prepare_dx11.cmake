function(sharp_prepare_dx11 source output)
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${source}")
    file(SHA256 "${source}" source_hash)
    if(NOT source_hash STREQUAL "4a2bdc0539fb54b02f1cb8d3644b694eb97dc2177d112abe0088cfe90eb235c8")
        message(FATAL_ERROR "The pinned RmlUi Direct3D 11 renderer changed. Review the postprocess resolve and copy adapter.")
    endif()
    file(READ "${source}" source_text)
    string(REGEX REPLACE
        "m_d3d_context->ResolveSubresource\\(([a-z_]+\\.render_target_texture), 0, ([a-z_]+\\.render_target_texture), 0, DXGI_FORMAT_R8G8B8A8_UNORM\\);"
        "sharp::copy_or_resolve_dx11(m_d3d_context, \\1, \\2);"
        source_text "${source_text}")
    string(REGEX MATCHALL "sharp::copy_or_resolve_dx11\\(" copies "${source_text}")
    list(LENGTH copies copy_count)
    if(NOT copy_count EQUAL 3)
        message(FATAL_ERROR "Unable to locate the three pinned Direct3D 11 resolve sites.")
    endif()
    file(CONFIGURE OUTPUT "${output}" CONTENT "${source_text}" @ONLY)
endfunction()
