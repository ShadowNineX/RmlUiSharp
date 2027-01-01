function(sharp_guard_rmlui_legacy_renderer source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/RenderInterfaceCompatibility.cpp"
        "833b5a2cf4bc822def31dc448514f7cff212f199d4aa26c86ed75698639739bf" source)
    string(PREPEND source "#include <algorithm>\n#include <climits>\n#include <cmath>\n")

    # Every reload has its own texture identity. Immediate-mode hosts must not
    # accumulate a cache entry for every declined compilation on a retained mesh.
    string(REPLACE [=[	LegacyCompiledGeometryHandle& legacy_geometry = geometry->textures[texture];
	if (!legacy_geometry)
	{
		legacy_geometry = legacy.CompileGeometry(geometry->vertices.data(), (int)geometry->vertices.size(), geometry->indices.data(),
			(int)geometry->indices.size(), texture);
	}]=] [=[	const auto cached = geometry->textures.find(texture);
	LegacyCompiledGeometryHandle legacy_geometry = {};
	if (cached != geometry->textures.end())
		legacy_geometry = cached->second;
	else
	{
		legacy_geometry = legacy.CompileGeometry(geometry->vertices.data(), (int)geometry->vertices.size(), geometry->indices.data(),
			(int)geometry->indices.size(), texture);
		if (legacy_geometry)
		{
			try { geometry->textures.emplace(texture, legacy_geometry); }
			catch (...) { legacy.ReleaseCompiledGeometry(legacy_geometry); throw; }
		}
	}]=] source "${source}")

    # Even finite vertices can exceed int limits or span more than INT_MAX pixels.
    string(REPLACE [=[	Rectanglef rectangle = Rectanglef::FromPosition(geometry->vertices[0].position);
	for (const Vertex& vertex : geometry->vertices)
		rectangle = rectangle.Join(vertex.position);

	const Rectanglei scissor = Rectanglei(rectangle.Translate(translation));
	legacy.SetScissorRegion(scissor.Left(), scissor.Top(), scissor.Width(), scissor.Height());]=] [=[	if (geometry->vertices.empty())
		return legacy.SetScissorRegion(0, 0, 0, 0);
	Rectanglef rectangle = Rectanglef::FromPosition(geometry->vertices[0].position);
	for (const Vertex& vertex : geometry->vertices)
	{
		if (!std::isfinite(vertex.position.x) || !std::isfinite(vertex.position.y))
			return legacy.SetScissorRegion(0, 0, 0, 0);
		rectangle = rectangle.Join(vertex.position);
	}

	const Rectanglef bounds = rectangle.Translate(translation);
	if (!std::isfinite(bounds.Left()) || !std::isfinite(bounds.Top()) || !std::isfinite(bounds.Right()) || !std::isfinite(bounds.Bottom()))
		return legacy.SetScissorRegion(0, 0, 0, 0);
	const auto pixel = [](float value) { return int(std::clamp(double(value), double(INT_MIN), double(INT_MAX))); };
	const auto extent = [](int start, int end) { return int(std::clamp<long long>(static_cast<long long>(end) - start, 0, INT_MAX)); };
	const int left = pixel(bounds.Left()), top = pixel(bounds.Top());
	legacy.SetScissorRegion(left, top, extent(left, pixel(bounds.Right())), extent(top, pixel(bounds.Bottom())));]=]
        source "${source}")

    string(REPLACE [=[	const int num_bytes = source_dimensions.x * source_dimensions.y * 4;]=]
        [=[	if (source_dimensions.x <= 0 || source_dimensions.y <= 0 || source_dimensions.x > INT_MAX / 4 / source_dimensions.y)
		return {};
	const int num_bytes = source_dimensions.x * source_dimensions.y * 4;
	if (source_data.size() != size_t(num_bytes))
		return {};]=] source "${source}")

    sharp_write_guarded_rmlui_source("${output_core}/RenderInterfaceCompatibility.cpp" "${source}"
        "0576efb8f6c657a5851b48bacfe3d1281fc643bbc8468e67bd2e5c999d9bed78")
endfunction()
