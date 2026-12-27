using System.Numerics;
using System.Runtime.InteropServices;

namespace RmlUiSharp;

/// <summary>How geometry affects the active clip mask.</summary>
public enum RmlClipMaskOperation
{
    /// <summary>Keep pixels inside the geometry.</summary>
    Set,
    /// <summary>Keep pixels outside the geometry.</summary>
    SetInverse,
    /// <summary>Keep the intersection of the previous mask and this geometry.</summary>
    Intersect
}

/// <summary>How filtered source pixels combine with a destination layer.</summary>
public enum RmlBlendMode
{
    /// <summary>Use premultiplied source-over blending.</summary>
    Blend,
    /// <summary>Replace destination pixels with source pixels.</summary>
    Replace
}

/// <summary>One resolved gradient stop with a normalized position and premultiplied color.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlColorStop(float Position, RmlColor Color);

/// <summary>Parameters of RmlUi's built-in filters. Shadow colors use straight alpha.</summary>
/// <param name="Value">Filter amount, or angle in radians for hue rotation.</param>
/// <param name="Sigma">Gaussian standard deviation in pixels.</param>
/// <param name="Color">Shadow color.</param>
/// <param name="Offset">Shadow offset in pixels.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlFilterParameters(float Value, float Sigma, RmlColor Color, Vector2 Offset);

/// <summary>Resolved parameters for gradient and named shader decorators.</summary>
/// <param name="Repeating">Whether the gradient repeats.</param>
/// <param name="P0">Start point of a linear gradient.</param>
/// <param name="P1">End point of a linear gradient.</param>
/// <param name="Center">Center of the radial or conic gradient.</param>
/// <param name="Radius">Horizontal and vertical radii.</param>
/// <param name="Angle">Conic gradient angle in radians.</param>
/// <param name="Value">Name of a custom shader.</param>
/// <param name="Dimensions">Shader box size in pixels.</param>
/// <param name="ColorStops">Ordered gradient stops. Empty for named shaders.</param>
public readonly record struct RmlShaderParameters(bool Repeating, Vector2 P0, Vector2 P1, Vector2 Center,
    Vector2 Radius, float Angle, string Value, Vector2 Dimensions, IReadOnlyList<RmlColorStop> ColorStops);

public partial interface IRmlRenderer
{
    /// <summary>Enables or disables the clip mask for draws and layer composites.</summary>
    void EnableClipMask(bool enable) { }

    /// <summary>Updates the mask with transformed, translated triangles. Both spans are borrowed.</summary>
    void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation) { }

    /// <summary>Pushes a transparent layer and returns its handle. Zero identifies the base layer.</summary>
    nuint PushLayer() => 0;

    /// <summary>Applies filters in order and composites onto the destination. Source and destination can be the same layer.</summary>
    void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters) { }

    /// <summary>Releases the top layer and restores the previous rendering target.</summary>
    void PopLayer() { }

    /// <summary>Copies the scissored part of the current layer into a new texture, or returns zero on failure.</summary>
    nuint SaveLayerAsTexture() => 0;

    /// <summary>Captures the current layer as a mask filter, or returns zero on failure.</summary>
    nuint SaveLayerAsMaskImage() => 0;

    /// <summary>Creates a filter and returns its handle, or zero for an unsupported effect.</summary>
    nuint CompileFilter(string name, RmlFilterParameters parameters) => 0;

    /// <summary>Releases a filter or mask image.</summary>
    void ReleaseFilter(nuint filter) { }

    /// <summary>Creates a shader and returns its handle, or zero for an unsupported shader.</summary>
    nuint CompileShader(string name, RmlShaderParameters parameters) => 0;

    /// <summary>Draws transformed geometry with a compiled shader. Both spans are borrowed.</summary>
    /// <remarks><paramref name="elapsedTime"/> is the RmlUi system clock in seconds at draw time.</remarks>
    void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture, double elapsedTime = 0) { }

    /// <summary>Releases a compiled shader.</summary>
    void ReleaseShader(nuint shader) { }
}
