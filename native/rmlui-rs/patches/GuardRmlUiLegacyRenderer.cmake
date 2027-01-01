set(sharp_legacy_renderer_header "Include/RmlUi/Core/RenderInterfaceCompatibility.h")

# Keep the reverse index private to each native compatibility adapter. All modules
# consume the same staged definition, including the bridge using GetAdaptedInterface.
function(sharp_stage_rmlui_legacy_renderer original staged)
    set(header "${sharp_legacy_renderer_header}")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${original}/${header}")
    sharp_read_pinned_rmlui_source("${original}/${header}"
        "d3e5b4b9eba33c2f6fa0aef2b53d7e9479341395f57518fa32b9fa3855cd666e" source)
    string(REPLACE [=[	RenderInterfaceCompatibility& legacy;]=] [=[	RenderInterfaceCompatibility& legacy;
	UnorderedMap<TextureHandle, UnorderedSet<AdaptedGeometry*>> texture_geometries;
	void ForgetTextureDependency(TextureHandle texture, AdaptedGeometry* geometry);]=] source "${source}")
    sharp_write_guarded_rmlui_source("${staged}/${header}" "${source}"
        "ff79eb5d72e7e0974da5d86f645530066065aa27c540ce718fe7e6c6fd12fb14")
endfunction()

function(sharp_guard_rmlui_legacy_renderer source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/RenderInterfaceCompatibility.cpp"
        "833b5a2cf4bc822def31dc448514f7cff212f199d4aa26c86ed75698639739bf" source)
    string(PREPEND source "#include <algorithm>\n#include <climits>\n#include <cmath>\n#include <utility>\n#include <RmlUi/Core/Debug.h>\n")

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
			try
			{
				if (texture)
					texture_geometries[texture].insert(geometry);
				geometry->textures.emplace(texture, legacy_geometry);
			}
			catch (...)
			{
				ForgetTextureDependency(texture, geometry);
				legacy.ReleaseCompiledGeometry(legacy_geometry);
				throw;
			}
		}
	}]=] source "${source}")

    # A mesh can outlive any number of file reloads. Unlink on either release
    # path before releasing the corresponding acquisition to the host.
    string(REPLACE [=[	for (auto& pair : geometry->textures)
		legacy.ReleaseCompiledGeometry(pair.second);]=] [=[	for (auto& pair : geometry->textures)
	{
		ForgetTextureDependency(pair.first, geometry);
		legacy.ReleaseCompiledGeometry(pair.second);
	}]=] source "${source}")
    string(REPLACE [=[void RenderInterfaceAdapter::ReleaseTexture(TextureHandle texture_handle)
{
	legacy.ReleaseTexture(texture_handle);
}]=] [=[void RenderInterfaceAdapter::ForgetTextureDependency(TextureHandle texture, AdaptedGeometry* geometry)
{
	const auto it = texture_geometries.find(texture);
	if (it == texture_geometries.end())
		return;
	it->second.erase(geometry);
	if (it->second.empty())
		texture_geometries.erase(it);
}

void RenderInterfaceAdapter::ReleaseTexture(TextureHandle texture_handle)
{
	const auto it = texture_geometries.find(texture_handle);
	if (it != texture_geometries.end())
	{
		auto geometries = std::move(it->second);
		texture_geometries.erase(it);
		for (AdaptedGeometry* geometry : geometries)
		{
			const auto variant = geometry->textures.find(texture_handle);
			RMLUI_ASSERT(variant != geometry->textures.end());
			const auto handle = variant->second;
			geometry->textures.erase(variant);
			legacy.ReleaseCompiledGeometry(handle);
		}
	}
	legacy.ReleaseTexture(texture_handle);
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
        "62d882f2df6ac920a9ea39a6a6bb89618ee85a46d59a14a4f059a527a70b06f0")
endfunction()
