using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp;

/// <summary>Font slant registered for a face.</summary>
public enum RmlFontStyle
{
    /// <summary>Upright style.</summary>
    Normal,
    /// <summary>Italic style.</summary>
    Italic
}
/// <summary>Font weight registered for a face.</summary>
public enum RmlFontWeight
{
    /// <summary>Use the engine default.</summary>
    Auto = 0,
    /// <summary>Normal weight.</summary>
    Normal = 400,
    /// <summary>Bold weight.</summary>
    Bold = 700
}
/// <summary>Text direction used for shaping and layout.</summary>
public enum RmlDirection
{
    /// <summary>Determine direction automatically.</summary>
    Auto,
    /// <summary>Left to right.</summary>
    LeftToRight,
    /// <summary>Right to left.</summary>
    RightToLeft
}
/// <summary>Kerning mode used for a text run.</summary>
public enum RmlKerning
{
    /// <summary>Use the engine default.</summary>
    Auto,
    /// <summary>Enable kerning.</summary>
    Normal,
    /// <summary>Disable kerning.</summary>
    None
}
/// <summary>Layer on which a font effect is rendered.</summary>
public enum RmlEffectLayer
{
    /// <summary>Behind glyphs.</summary>
    Back,
    /// <summary>In front of glyphs.</summary>
    Front
}

/// <summary>Describes a font face load request.</summary>
/// <param name="Path">File path, or <see langword="null"/> for memory data.</param>
/// <param name="FaceIndex">Face index in a collection.</param>
/// <param name="Family">Registered family override, or <see langword="null"/> to infer the family and style from the font.</param>
/// <param name="Style">Registered style.</param>
/// <param name="Weight">Registered weight.</param>
/// <param name="Fallback">Whether to use the face for fallback lookup.</param>
public readonly record struct RmlFontSource(string? Path, int FaceIndex, string? Family, RmlFontStyle Style,
    RmlFontWeight Weight, bool Fallback);

/// <summary>Font metrics expressed in pixels for a requested size.</summary>
/// <param name="Size">Requested font size.</param>
/// <param name="Ascent">Distance above the baseline.</param>
/// <param name="Descent">Distance below the baseline.</param>
/// <param name="LineSpacing">Recommended line spacing.</param>
/// <param name="XHeight">Height of the x glyph.</param>
/// <param name="UnderlinePosition">Underline offset from the baseline.</param>
/// <param name="UnderlineThickness">Underline thickness.</param>
/// <param name="HasEllipsis">Whether an ellipsis glyph is available.</param>
public readonly record struct RmlFontMetrics(int Size, float Ascent, float Descent, float LineSpacing,
    float XHeight, float UnderlinePosition, float UnderlineThickness, bool HasEllipsis = false);

/// <summary>Describes one font effect used while generating glyph geometry.</summary>
/// <param name="Fingerprint">Native hash of the effect type and properties used to generate geometry and texture data.</param>
/// <param name="Color">Effect color in straight-alpha RGBA.</param>
/// <param name="Layer">Effect layer.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlFontEffect(nuint Fingerprint, RmlColor Color, RmlEffectLayer Layer);

/// <summary>Text shaping input for one run.</summary>
/// <param name="Face">Font face handle.</param>
/// <param name="Text">Text to shape.</param>
/// <param name="Language">Language tag.</param>
/// <param name="Direction">Text direction.</param>
/// <param name="Kerning">Kerning mode.</param>
/// <param name="LetterSpacing">Additional spacing in pixels.</param>
public readonly record struct RmlTextRun(nuint Face, string Text, string Language, RmlDirection Direction,
    RmlKerning Kerning, float LetterSpacing);

/// <summary>Visual style used while generating a text run.</summary>
/// <param name="Effects">Prepared effect handle.</param>
/// <param name="Baseline">Baseline position in local pixels. The first line of ordinary text starts at the text element's origin.</param>
/// <param name="Color">Premultiplied text color with opacity already applied.</param>
/// <param name="Opacity">Opacity to apply to font effects, between zero and one.</param>
public readonly record struct RmlTextStyle(nuint Effects, Vector2 Baseline, RmlColor Color, float Opacity);

/// <summary>Replaces FreeType for one RmlUi session. Handles belong to the implementation. Zero means no match.</summary>
public interface IRmlFontEngine
{
    /// <summary>Initializes the engine before any other callback.</summary>
    void Initialize() { }
    /// <summary>Shuts down the engine after all callbacks finish.</summary>
    void Shutdown() { }
    /// <summary>Releases cached font resources and invalidates all previously returned face and effects handles.</summary>
    void ReleaseFontResources() { }

    /// <summary>Loads a font face from a path or from borrowed font bytes.</summary>
    /// <param name="source">Load metadata. A null path identifies a memory request.</param>
    /// <param name="data">Borrowed bytes for a memory request. Copy any bytes the engine needs after returning.</param>
    /// <returns>Whether the face was registered successfully.</returns>
    bool LoadFontFace(RmlFontSource source, ReadOnlySpan<byte> data) => false;

    /// <summary>Resolves a face handle for a family, style, weight, and size.</summary>
    /// <param name="family">Family name.</param>
    /// <param name="style">Style.</param>
    /// <param name="weight">Weight.</param>
    /// <param name="size">Requested font size in pixels.</param>
    /// <returns>Implementation-owned face handle, or zero when unavailable.</returns>
    nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size);
    /// <summary>Prepares effects for a face.</summary>
    /// <param name="face">Face handle.</param>
    /// <param name="effects">Borrowed effect summaries ordered by RmlUi.</param>
    /// <returns>Implementation-owned effects handle, or zero on failure.</returns>
    nuint PrepareEffects(nuint face, ReadOnlySpan<RmlFontEffect> effects) => 0;
    /// <summary>Returns metrics for a face.</summary>
    /// <param name="face">Face handle.</param>
    /// <returns>Face metrics.</returns>
    RmlFontMetrics GetMetrics(nuint face);

    /// <summary>Returns the advance in pixels. The previous Unicode scalar is zero at the start of a run.</summary>
    /// <param name="run">Text shaping input.</param>
    /// <param name="previousCharacter">Previous Unicode scalar, or zero at run start.</param>
    /// <returns>Advance in pixels.</returns>
    int MeasureText(in RmlTextRun run, int previousCharacter);

    /// <summary>Emits triangles for one line at the given baseline and returns the advance in pixels.</summary>
    /// <remarks>If this callback throws, RmlUiSharp discards meshes submitted by that call and retries the geometry on the next render.</remarks>
    /// <param name="run">Text shaping input.</param>
    /// <param name="style">Visual text style.</param>
    /// <param name="meshes">Synchronous mesh writer.</param>
    /// <returns>Advance in pixels.</returns>
    int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes);

    /// <summary>Returns the current geometry version for a face. Change the value to invalidate its cached geometry.</summary>
    /// <param name="face">Face handle.</param>
    /// <returns>Version number.</returns>
    int GetVersion(nuint face) => 0;
}

/// <summary>Immutable premultiplied RGBA8 glyph atlas for a replacement font engine.</summary>
/// <remarks>Reuse an instance across glyph runs. RmlUi caches its texture separately for each renderer and retains the source until font resources are released or the session shuts down.</remarks>
public sealed class RmlGlyphAtlas
{
    private static long _nextId;
    private readonly byte[] _pixels;

    /// <summary>Creates an atlas by copying the pixel buffer.</summary>
    /// <param name="width">Positive width in pixels.</param>
    /// <param name="height">Positive height in pixels.</param>
    /// <param name="pixels">Tightly packed premultiplied RGBA8 pixels in row order.</param>
    public RmlGlyphAtlas(int width, int height, ReadOnlySpan<byte> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length % 4 != 0 || (long)width * height != pixels.Length / 4)
            throw new ArgumentException("The buffer must contain exactly four bytes per pixel.", nameof(pixels));

        Width = width;
        Height = height;
        _pixels = pixels.ToArray();
        Id = unchecked((ulong)Interlocked.Increment(ref _nextId));
    }

    /// <summary>Width in pixels.</summary>
    public int Width { get; }
    /// <summary>Height in pixels.</summary>
    public int Height { get; }
    internal ulong Id { get; }
    internal ReadOnlySpan<byte> Pixels => _pixels;
}

/// <summary>Writes glyph meshes during GenerateText. RmlUi copies the supplied buffers synchronously.</summary>
public readonly unsafe ref struct RmlMeshWriter
{
    private readonly nint _writer;
    private readonly delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> _submit;
    private readonly delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, ulong, byte*, nuint, int, int, int> _submitAtlas;

    internal RmlMeshWriter(nint writer, delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> submit,
        delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, ulong, byte*, nuint, int, int, int> submitAtlas)
    {
        _writer = writer;
        _submit = submit;
        _submitAtlas = submitAtlas;
    }

    /// <summary>Use a texture source understood by IRmlRenderer.LoadTexture, or omit it for untextured triangles.</summary>
    /// <param name="vertices">Temporary vertex data copied before this method returns.</param>
    /// <param name="indices">Triangle indices in groups of three.</param>
    /// <param name="textureSource">Texture source understood by the renderer, or <see langword="null"/> for untextured triangles.</param>
    public void Add(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, string? textureSource = null)
    {
        ValidateMesh(vertices, indices);
        ReadOnlySpan<byte> source = textureSource is null ? [] : Encoding.UTF8.GetBytes(RmlUi.Text(textureSource));
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
        fixed (byte* s = source)
            if (_submit(_writer, v, (nuint)vertices.Length, i, (nuint)indices.Length, s, (nuint)source.Length) == 0)
                throw new RmlException("RmlUi rejected the glyph mesh.");
    }

    /// <summary>Emits triangles sampling a generated glyph atlas.</summary>
    /// <param name="vertices">Temporary vertex data copied before this method returns.</param>
    /// <param name="indices">Triangle indices in groups of three.</param>
    /// <param name="atlas">Immutable atlas to upload lazily using the renderer's texture generation callback.</param>
    public void AddWithAtlas(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, RmlGlyphAtlas atlas)
    {
        ArgumentNullException.ThrowIfNull(atlas);
        ValidateMesh(vertices, indices);
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
        fixed (byte* pixels = atlas.Pixels)
            if (_submitAtlas(_writer, v, (nuint)vertices.Length, i, (nuint)indices.Length,
                atlas.Id, pixels, (nuint)atlas.Pixels.Length, atlas.Width, atlas.Height) == 0)
                throw new RmlException("RmlUi rejected the glyph atlas mesh.");
    }

    private void ValidateMesh(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
    {
        if (_writer == 0)
            throw new InvalidOperationException("A mesh writer is available only during GenerateText.");
        if (indices.IsEmpty || indices.Length % 3 != 0)
            throw new ArgumentException("Expected a non-empty list of triangles.", nameof(indices));
        foreach (var index in indices)
            if ((uint)index >= (uint)vertices.Length)
                throw new ArgumentOutOfRangeException(nameof(indices));
    }
}
