using System.Numerics;
using System.Runtime.InteropServices;

namespace RmlUiSharp;

/// <summary>RGBA8 color. Rendering vertices use premultiplied channels. Attribute and event values preserve the supplied channels.</summary>
/// <param name="Red">Red channel.</param>
/// <param name="Green">Green channel.</param>
/// <param name="Blue">Blue channel.</param>
/// <param name="Alpha">Alpha channel.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlColor(byte Red, byte Green, byte Blue, byte Alpha = 255)
{
    /// <summary>Creates a grayscale RGBA8 color.</summary>
    /// <param name="value">The value of each RGB channel.</param>
    /// <param name="alpha">The alpha channel, defaulting to full opacity.</param>
    public RmlColor(byte value, byte alpha = 255) : this(value, value, value, alpha) { }

    /// <summary>Adds corresponding RGBA8 channels, wrapping each result modulo 256.</summary>
    public RmlColor AddWrapping(RmlColor other) => unchecked(new(
        (byte)(Red + other.Red), (byte)(Green + other.Green), (byte)(Blue + other.Blue), (byte)(Alpha + other.Alpha)));

    /// <summary>Subtracts corresponding RGBA8 channels, wrapping each result modulo 256.</summary>
    public RmlColor SubtractWrapping(RmlColor other) => unchecked(new(
        (byte)(Red - other.Red), (byte)(Green - other.Green), (byte)(Blue - other.Blue), (byte)(Alpha - other.Alpha)));

    /// <summary>Multiplies each RGBA8 channel by a scalar and truncates toward zero.</summary>
    /// <exception cref="OverflowException">A channel result is nonfinite or its truncated value is outside the byte range.</exception>
    public RmlColor MultiplyChecked(float scalar) => checked(new(
        (byte)(Red * scalar), (byte)(Green * scalar), (byte)(Blue * scalar), (byte)(Alpha * scalar)));

    /// <summary>Divides each RGBA8 channel directly by a scalar and truncates toward zero.</summary>
    /// <remarks>Use <c>MultiplyChecked(1f / scalar)</c> for the reciprocal scaling used by native in-place division.</remarks>
    /// <exception cref="OverflowException">A channel result is nonfinite or its truncated value is outside the byte range.</exception>
    public RmlColor DivideChecked(float scalar) => checked(new(
        (byte)(Red / scalar), (byte)(Green / scalar), (byte)(Blue / scalar), (byte)(Alpha / scalar)));

    /// <summary>Multiplies straight RGB channels by alpha for use in rendering vertices.</summary>
    /// <returns>A premultiplied color with each product truncated to a byte.</returns>
    public RmlColor ToPremultiplied() => new(
        (byte)(Red * Alpha / 255), (byte)(Green * Alpha / 255), (byte)(Blue * Alpha / 255), Alpha);

    /// <summary>Applies opacity to straight alpha before premultiplying the RGB channels.</summary>
    /// <param name="opacity">A finite factor from zero through one.</param>
    /// <returns>A premultiplied color calculated using the unrounded effective alpha.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The opacity is outside the permitted range or is NaN.</exception>
    public RmlColor ToPremultiplied(float opacity)
    {
        if (!(opacity >= 0 && opacity <= 1))
            throw new ArgumentOutOfRangeException(nameof(opacity));

        var alpha = Alpha * opacity;
        var scale = alpha / 255f;
        return new((byte)(Red * scale), (byte)(Green * scale), (byte)(Blue * scale), (byte)alpha);
    }

    /// <summary>Converts premultiplied RGB channels back to straight color using integer division.</summary>
    /// <returns>Transparent black for zero alpha. Earlier byte truncation can lose color precision.</returns>
    public RmlColor ToNonPremultiplied() => Alpha == 0 ? default : new(
        (byte)(Red * 255 / Alpha), (byte)(Green * 255 / Alpha), (byte)(Blue * 255 / Alpha), Alpha);
}

/// <summary>Floating-point RGBA color used in RmlUi variants.</summary>
/// <param name="Red">Red channel.</param>
/// <param name="Green">Green channel.</param>
/// <param name="Blue">Blue channel.</param>
/// <param name="Alpha">Alpha channel, with one representing full opacity.</param>
public readonly record struct RmlColorF(float Red, float Green, float Blue, float Alpha = 1)
{
    /// <summary>Creates a grayscale floating-point RGBA color.</summary>
    /// <param name="value">The value of each RGB channel.</param>
    /// <param name="alpha">The alpha channel, defaulting to full opacity.</param>
    public RmlColorF(float value, float alpha = 1) : this(value, value, value, alpha) { }

    /// <summary>Adds corresponding RGBA channels without clamping.</summary>
    public static RmlColorF operator +(RmlColorF left, RmlColorF right) =>
        new(left.Red + right.Red, left.Green + right.Green, left.Blue + right.Blue, left.Alpha + right.Alpha);

    /// <summary>Subtracts corresponding RGBA channels without clamping.</summary>
    public static RmlColorF operator -(RmlColorF left, RmlColorF right) =>
        new(left.Red - right.Red, left.Green - right.Green, left.Blue - right.Blue, left.Alpha - right.Alpha);

    /// <summary>Multiplies each RGBA channel by a scalar without clamping.</summary>
    public static RmlColorF operator *(RmlColorF color, float scalar) =>
        new(color.Red * scalar, color.Green * scalar, color.Blue * scalar, color.Alpha * scalar);

    /// <summary>Divides each RGBA channel directly by a scalar without clamping.</summary>
    public static RmlColorF operator /(RmlColorF color, float scalar) =>
        new(color.Red / scalar, color.Green / scalar, color.Blue / scalar, color.Alpha / scalar);
}

/// <summary>Vertex position, premultiplied color, and texture coordinates.</summary>
/// <param name="Position">Position in pixels.</param>
/// <param name="Color">Premultiplied RGBA color.</param>
/// <param name="TexCoord">Texture coordinate.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlVertex(Vector2 Position, RmlColor Color, Vector2 TexCoord = default);

/// <summary>Renderer texture handle and dimensions.</summary>
/// <param name="Handle">Renderer-owned texture handle.</param>
/// <param name="Width">Texture width.</param>
/// <param name="Height">Texture height.</param>
public readonly record struct RmlTexture(nuint Handle, int Width, int Height);
/// <summary>Integer scissor rectangle.</summary>
/// <param name="X">Left coordinate.</param>
/// <param name="Y">Top coordinate.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
public readonly partial record struct RmlClip(int X, int Y, int Width, int Height);
/// <summary>Element layout bounds in pixels.</summary>
/// <param name="X">Left coordinate.</param>
/// <param name="Y">Top coordinate.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
public readonly partial record struct RmlBounds(float X, float Y, float Width, float Height);

/// <summary>Common capabilities of managed and native renderers used by an RmlUi context.</summary>
/// <remarks>Implement <see cref="IRmlRenderer"/> to supply a managed renderer.</remarks>
public interface IRmlRenderBackend
{
    /// <summary>Rendering features supported by this implementation.</summary>
    RmlRendererCapabilities Capabilities => RmlRendererCapabilities.None;
}

/// <summary>Receives synchronous draw calls on the UI thread. Spans are valid only during each callback.</summary>
public partial interface IRmlRenderer : IRmlRenderBackend
{
    /// <summary>Draws indexed triangles synchronously on the UI thread.</summary>
    /// <param name="vertices">Temporary vertex span valid only during this call.</param>
    /// <param name="indices">Temporary triangle index span valid only during this call.</param>
    /// <param name="translation">Translation to apply to vertex positions.</param>
    /// <param name="texture">Renderer texture handle, or zero for no texture.</param>
    void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture);

    /// <summary>Loads a texture synchronously.</summary>
    /// <param name="source">Source identifier or path.</param>
    /// <returns>A nonzero handle and dimensions, or default when unavailable.</returns>
    RmlTexture LoadTexture(string source) => default;

    /// <summary>Uploads premultiplied RGBA8 pixels, including glyph atlases.</summary>
    /// <param name="pixels">Temporary pixel data in RGBA8 order.</param>
    /// <param name="width">Pixel width.</param>
    /// <param name="height">Pixel height.</param>
    /// <returns>A nonzero texture handle, or zero on failure.</returns>
    nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height) => 0;

    /// <summary>Releases a texture previously returned by a load or generation callback.</summary>
    /// <param name="texture">Texture handle.</param>
    void ReleaseTexture(nuint texture) { }
    /// <summary>Sets or clears the scissor region.</summary>
    /// <param name="region">Scissor rectangle, or <see langword="null"/> to disable scissoring.</param>
    void SetScissor(RmlClip? region) { }
    /// <summary>Sets the current transform matrix.</summary>
    /// <param name="transform">Column-major transform matrix.</param>
    void SetTransform(Matrix4x4 transform) { }
}
