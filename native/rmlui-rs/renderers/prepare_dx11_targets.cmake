function(sharp_prepare_dx11_targets source)
    set(text "${${source}}")

    # Keep partial allocations scoped until the target is complete.
    string(FIND "${text}" "static bool CreateRenderTarget(" begin)
    string(FIND "${text}" "static void DestroyRenderTarget(" end)
    math(EXPR length "${end} - ${begin}")
    string(SUBSTRING "${text}" 0 ${begin} prefix)
    string(SUBSTRING "${text}" ${end} -1 suffix)
    string(SUBSTRING "${text}" ${begin} ${length} create_target)
    string(REGEX REPLACE "(ID3D11[A-Za-z0-9]+)\\* ([a-z_]+) = nullptr;" "Microsoft::WRL::ComPtr<\\1> \\2;"
        create_target "${create_target}")
    string(REPLACE "CreateRenderTargetView(rt_texture," "CreateRenderTargetView(rt_texture.Get()," create_target "${create_target}")
    string(REPLACE "CreateShaderResourceView(rt_texture," "CreateShaderResourceView(rt_texture.Get()," create_target "${create_target}")
    string(REPLACE "CreateDepthStencilView(depth_stencil_texture," "CreateDepthStencilView(depth_stencil_texture.Get()," create_target "${create_target}")
    string(REGEX REPLACE "\n\t+[a-z_]+->(AddRef|Release)\\(\\);[^\n]*" "" create_target "${create_target}")
    string(REGEX REPLACE "(out_rt\\.[a-z_]+ = )(render_target_view|rt_texture|render_target_shader_resource_view|depth_stencil_view);"
        "\\1\\2.Detach();" create_target "${create_target}")
    string(CONCAT text "${prefix}" "${create_target}" "${suffix}")

    # Allocate the required frame targets before upstream retains or modifies host pipeline state.
    string(REPLACE "\n\tm_render_layers.BeginFrame(m_viewport_width, m_viewport_height);" "" text "${text}")
    string(REPLACE "\n\t// Backup DX11 state" "\n\tm_render_layers.BeginFrame(m_viewport_width, m_viewport_height);\n\n\t// Backup DX11 state"
        text "${text}")
    string(REPLACE [=[		Gfx::CreateRenderTarget(m_d3d_device, m_rt_layers.back(), m_width, m_height, NUM_MSAA_SAMPLES, Gfx::RenderTargetAttachment::DepthStencil,
			shared_depth_stencil);]=] [=[		try
		{
			if (!Gfx::CreateRenderTarget(m_d3d_device, m_rt_layers.back(), m_width, m_height, NUM_MSAA_SAMPLES, Gfx::RenderTargetAttachment::DepthStencil,
					shared_depth_stencil))
				throw std::runtime_error("Failed to allocate a Direct3D 11 color layer.");
		}
		catch (...)
		{
			m_rt_layers.pop_back();
			throw;
		}]=] text "${text}")
    string(REPLACE "\n\tPushLayer();\n}" [=[
	PushLayer();
	try { GetPostprocessPrimary(); }
	catch (...)
	{
		PopLayer();
		DestroyRenderTargets();
		throw;
	}
}]=] text "${text}")
    string(REPLACE "if (!rt.render_target_view)\n\t\tGfx::CreateRenderTarget(m_d3d_device, rt, m_width, m_height, 0, Gfx::RenderTargetAttachment::None, nullptr);"
        "if (!rt.render_target_view && !Gfx::CreateRenderTarget(m_d3d_device, rt, m_width, m_height, 0, Gfx::RenderTargetAttachment::None, nullptr))\n\t\tthrow std::runtime_error(\"Failed to allocate a Direct3D 11 postprocess surface.\");"
        text "${text}")

    # Retain saved bindings and captures safely across the blit's fallible allocations.
    string(REPLACE "ID3D11RenderTargetView* original_render_target_view = nullptr;" "Microsoft::WRL::ComPtr<ID3D11RenderTargetView> original_render_target_view;" text "${text}")
    string(REPLACE "ID3D11DepthStencilView* original_depth_stencil_view = nullptr;" "Microsoft::WRL::ComPtr<ID3D11DepthStencilView> original_depth_stencil_view;" text "${text}")
    string(REPLACE "OMSetRenderTargets(1, &original_render_target_view, original_depth_stencil_view)"
        "OMSetRenderTargets(1, original_render_target_view.GetAddressOf(), original_depth_stencil_view.Get())" text "${text}")
    string(REPLACE "\n\t\tDx11CleanupResourceIfCreated(original_render_target_view);\n\t\tDx11CleanupResourceIfCreated(original_depth_stencil_view);" "" text "${text}")
    string(REPLACE "\n\tBlitLayerToPostprocessPrimary(m_render_layers.GetTopLayerHandle());\n\n\tEnableScissorRegion(false);"
        "\n\tMicrosoft::WRL::ComPtr<ID3D11ShaderResourceView> capture;\n\tcapture.Attach(reinterpret_cast<ID3D11ShaderResourceView*>(render_texture));\n\tBlitLayerToPostprocessPrimary(m_render_layers.GetTopLayerHandle());\n\n\tEnableScissorRegion(false);"
        text "${text}")
    string(REPLACE "\n\treturn render_texture;" "\n\treturn reinterpret_cast<Rml::TextureHandle>(capture.Detach());" text "${text}")
    string(REPLACE [=[	RMLUI_ASSERT(m_scissor_state.Valid());
	const Rml::Rectanglei bounds = m_scissor_state;

	Rml::TextureHandle render_texture = GenerateTexture({}, bounds.Size());
	if (!render_texture)
	{
		return {};
	}]=] [=[	const Rml::Rectanglei bounds = m_scissor_state;
	if (!bounds.Valid() || bounds.Width() <= 0 || bounds.Height() <= 0) return {};

	Rml::TextureHandle render_texture = GenerateTexture({}, bounds.Size());
	if (!render_texture) throw std::runtime_error("Failed to allocate a Direct3D 11 layer capture.");]=] text "${text}")

    # The pinned blit paths use temporary quads directly, so a failed buffer allocation must stop the frame.
    string(REGEX REPLACE "\n(\t+)const Rml::CompiledGeometryHandle geometry = CompileGeometry\\(mesh.vertices, mesh.indices\\);"
        "\n\\1const Rml::CompiledGeometryHandle geometry = CompileGeometry(mesh.vertices, mesh.indices);\n\\1if (!geometry) throw std::runtime_error(\"Failed to allocate a Direct3D 11 blit quad.\");"
        text "${text}")

    string(REPLACE [=[	Rml::Mesh mesh;
	Rml::MeshUtilities::GenerateQuad(mesh, Rml::Vector2f(-1), Rml::Vector2f(2), {});
	m_fullscreen_quad_geometry = RenderInterface_DX11::CompileGeometry(mesh.vertices, mesh.indices);]=] [=[	try
	{
		Rml::Mesh mesh;
		Rml::MeshUtilities::GenerateQuad(mesh, Rml::Vector2f(-1), Rml::Vector2f(2), {});
		m_fullscreen_quad_geometry = RenderInterface_DX11::CompileGeometry(mesh.vertices, mesh.indices);
		if (!m_fullscreen_quad_geometry) throw std::runtime_error("Failed to allocate the Direct3D 11 fullscreen quad.");
	}
	catch (...)
	{
		Dx11CleanupResourceIfCreated(m_d3d_context);
		Dx11CleanupResourceIfCreated(m_d3d_device_1);
		Dx11CleanupResourceIfCreated(m_d3d_device);
		throw;
	}]=] text "${text}")
    string(REPLACE [=[	DX11_GeometryData* geometryData = new DX11_GeometryData;

	geometryData->vertex_buffer = vertex_buffer;
	geometryData->index_buffer = index_buffer;]=] [=[	Microsoft::WRL::ComPtr<ID3D11Buffer> vertex_owner, index_owner;
	vertex_owner.Attach(vertex_buffer);
	index_owner.Attach(index_buffer);
	DX11_GeometryData* geometryData = new DX11_GeometryData;

	geometryData->vertex_buffer = vertex_owner.Detach();
	geometryData->index_buffer = index_owner.Detach();]=] text "${text}")

    # End a discarded frame by restoring tracked state without compositing partial output.
    string(REPLACE "RMLUI_ASSERTMSG(p_render_target_view, \"p_render_target_view cannot be nullptr!\");" "if (p_render_target_view)\n\t{" text "${text}")
    string(REPLACE "\n\tm_render_layers.EndFrame();" "\n\t}\n\n\tm_render_layers.EndFrame();" text "${text}")

    set(${source} "${text}" PARENT_SCOPE)
endfunction()
