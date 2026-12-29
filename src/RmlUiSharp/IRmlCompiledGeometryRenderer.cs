using System.Numerics;

namespace RmlUiSharp;

/// <summary>Opts into renderer-owned handles for geometry that RmlUi compiles and caches.</summary>
/// <remarks>Callbacks are synchronous on the UI thread. Implement <see cref="IRmlCompiledClipMaskRenderer"/>
/// or <see cref="IRmlCompiledShaderRenderer"/> to use compiled handles in clip mask or shader draws.</remarks>
public interface IRmlCompiledGeometryRenderer : IRmlRenderer
{
    /// <summary>Compiles immutable indexed geometry into a renderer-owned resource.</summary>
    /// <param name="vertices">Borrowed vertices. Copy or upload any data needed after this callback returns.</param>
    /// <param name="indices">Borrowed triangle indices. Copy or upload any data needed after this callback returns.</param>
    /// <returns>A nonzero handle, or zero to use borrowed spans for draws of this geometry until the native cache is invalidated.</returns>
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

/// <summary>Opts into renderer-owned geometry handles for clip mask draws.</summary>
/// <remarks>If compilation returns zero, RmlUi uses <see cref="IRmlRenderer.RenderToClipMask"/> with borrowed mesh spans.
/// Compiled and borrowed draws can both occur in one mask.</remarks>
public interface IRmlCompiledClipMaskRenderer : IRmlCompiledGeometryRenderer
{
    /// <summary>Updates the mask with compiled geometry using the current scissor and transform.</summary>
    /// <param name="operation">How the geometry affects the active clip mask.</param>
    /// <param name="geometry">A nonzero handle from <see cref="IRmlCompiledGeometryRenderer.CompileGeometry"/>.</param>
    /// <param name="translation">Translation to apply to vertex positions.</param>
    void RenderCompiledToClipMask(RmlClipMaskOperation operation, nuint geometry, Vector2 translation);
}

/// <summary>Opts into renderer-owned geometry handles for shader draws.</summary>
/// <remarks>If compilation returns zero, RmlUi uses <see cref="IRmlRenderer.RenderShader"/> with borrowed mesh spans.</remarks>
public interface IRmlCompiledShaderRenderer : IRmlCompiledGeometryRenderer
{
    /// <summary>Draws a compiled geometry handle with the requested shader and current renderer state.</summary>
    /// <param name="shader">The renderer handle of the compiled shader.</param>
    /// <param name="geometry">A nonzero handle from <see cref="IRmlCompiledGeometryRenderer.CompileGeometry"/>.</param>
    /// <param name="translation">Translation to apply to vertex positions.</param>
    /// <param name="texture">Renderer texture handle, or zero for no texture.</param>
    /// <param name="elapsedTime">Time in seconds from the RmlUi system clock at this draw.</param>
    void RenderCompiledShader(nuint shader, nuint geometry, Vector2 translation, nuint texture, double elapsedTime);
}
