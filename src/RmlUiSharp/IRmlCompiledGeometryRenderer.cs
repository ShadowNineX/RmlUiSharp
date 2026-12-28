using System.Numerics;

namespace RmlUiSharp;

/// <summary>Opts into renderer-owned handles for geometry that RmlUi compiles and caches.</summary>
/// <remarks>Callbacks are synchronous on the UI thread. Clip mask and shader callbacks continue to receive borrowed spans.</remarks>
public interface IRmlCompiledGeometryRenderer : IRmlRenderer
{
    /// <summary>Compiles immutable indexed geometry into a renderer-owned resource.</summary>
    /// <param name="vertices">Borrowed vertices. Copy or upload any data needed after this callback returns.</param>
    /// <param name="indices">Borrowed triangle indices. Copy or upload any data needed after this callback returns.</param>
    /// <returns>A nonzero handle, or zero to use <see cref="IRmlRenderer.Draw"/> for this geometry until the native cache is invalidated.</returns>
    nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices);

    /// <summary>Draws a compiled geometry handle with the current renderer state.</summary>
    /// <param name="geometry">A nonzero handle from <see cref="CompileGeometry"/>.</param>
    /// <param name="translation">Translation to apply to vertex positions.</param>
    /// <param name="texture">Renderer texture handle, or zero for no texture.</param>
    void RenderGeometry(nuint geometry, Vector2 translation, nuint texture);

    /// <summary>Releases a nonzero handle when RmlUi invalidates its cache or destroys the geometry.</summary>
    /// <param name="geometry">The handle returned by <see cref="CompileGeometry"/>.</param>
    void ReleaseGeometry(nuint geometry);
}
