using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using RmlUiSharp.Interop;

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

/// <summary>Shaping hints for measuring one run with the active font engine.</summary>
/// <param name="Language">Language tag, or null or empty when unspecified.</param>
/// <param name="Direction">Text direction.</param>
/// <param name="Kerning">Kerning mode.</param>
/// <param name="LetterSpacing">Additional spacing in pixels per glyph.</param>
public readonly record struct RmlTextShapingContext(string? Language = null, RmlDirection Direction = RmlDirection.Auto,
    RmlKerning Kerning = RmlKerning.Auto, float LetterSpacing = 0);

/// <summary>Snapshot of one measured run, independent of the font engine's caches.</summary>
/// <param name="Metrics">Metrics of the resolved face in pixels.</param>
/// <param name="Advance">Horizontal advance in pixels, including kerning and letter spacing.</param>
public readonly record struct RmlTextMeasurement(RmlFontMetrics Metrics, int Advance);

/// <summary>Describes one font effect used while generating glyph geometry.</summary>
/// <param name="Fingerprint">Native hash of the effect type and properties used to generate geometry and texture data.</param>
/// <param name="Color">Effect color in straight-alpha RGBA.</param>
/// <param name="Layer">Effect layer.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlFontEffect(nuint Fingerprint, RmlColor Color, RmlEffectLayer Layer)
{
    private readonly int _hasUniqueTexture;

    /// <summary>Creates an effect summary with its glyph texture requirement.</summary>
    /// <param name="fingerprint">Native effect fingerprint.</param>
    /// <param name="color">Straight-alpha RGBA color.</param>
    /// <param name="layer">Layer relative to the base glyph.</param>
    /// <param name="hasUniqueTexture">Whether the effect needs a separate glyph texture.</param>
    public RmlFontEffect(nuint fingerprint, RmlColor color, RmlEffectLayer layer, bool hasUniqueTexture)
        : this(fingerprint, color, layer) => _hasUniqueTexture = hasUniqueTexture ? 1 : 0;

    /// <summary>Gets whether the effect needs a separate glyph texture.</summary>
    public bool HasUniqueTexture => _hasUniqueTexture != 0;
}

/// <summary>Placement of a native font effect's bitmap relative to the glyph baseline.</summary>
/// <param name="Bounds">Pixel origin and dimensions for the effect quad.</param>
/// <param name="UsesBaseTexture">Whether the effect quad samples the original glyph atlas or needs a generated texture.</param>
public readonly record struct RmlGlyphEffectPlacement(RmlGlyphEffectMetrics Bounds, bool UsesBaseTexture);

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
    /// <returns>Implementation-owned effects handle, or zero to omit the effect list.</returns>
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

/// <summary>Supplies a lazily created glyph texture that RmlUi caches per render manager.</summary>
/// <remarks>Reuse an instance across lines and frames. The session retains sources until font resources are released or the session shuts down.</remarks>
public sealed class RmlGlyphTexture
{
    private static long _nextId;

    /// <summary>Creates a source that transfers a renderer texture to RmlUi on first use.</summary>
    /// <param name="createTexture">Receives the renderer for the current text draw and returns a fresh handle from that renderer with positive dimensions, or a zero handle to retry on a subsequent draw.</param>
    /// <remarks>The callback runs synchronously on the session's thread during rendering. It may use the renderer directly and must not re-enter RmlUi.
    /// RmlUi owns each nonzero handle returned and releases it through that renderer. Invalid dimensions reject the upload
    /// and release its handle immediately. Return a distinct handle for each upload, renderer and source.</remarks>
    public RmlGlyphTexture(Func<IRmlRenderBackend, RmlTexture> createTexture)
    {
        ArgumentNullException.ThrowIfNull(createTexture);
        CreateTexture = createTexture;
    }

    private RmlGlyphTexture() { }

    /// <summary>Creates a source that captures the current layer within the active scissor region when first sampled.</summary>
    /// <returns>A source cached separately for each renderer.</returns>
    /// <remarks>The renderer must support capture of the current layer. Draw the text with a nonempty scissor.
    /// A later draw may retry an unavailable capture. Releasing textures allows a fresh capture.</remarks>
    public static RmlGlyphTexture CaptureLayer() => new();

    internal ulong Id { get; } = unchecked((ulong)Interlocked.Increment(ref _nextId));
    internal Func<IRmlRenderBackend, RmlTexture>? CreateTexture { get; }
}

public sealed partial class RmlUi
{
    /// <summary>Resolves a font and measures one text run without a context, document or renderer.</summary>
    /// <param name="text">Text to measure as a single run, without wrapping or whitespace processing.</param>
    /// <param name="family">Family name. RmlUi lowercases ASCII letters before face lookup.</param>
    /// <param name="size">Positive font size in pixels. The bundled engine supports this query up to 4096 pixels.</param>
    /// <param name="measurement">Copied metrics and advance, or the default value when the face is unavailable.</param>
    /// <param name="style">Requested font slant.</param>
    /// <param name="weight">Requested font weight from 1 through 1000, or <see cref="RmlFontWeight.Auto"/>.</param>
    /// <param name="shaping">Language, direction, kerning and spacing for this run.</param>
    /// <param name="previousCharacter">Preceding Unicode scalar for kerning, or null at the start of a run.</param>
    /// <returns>True when a face was resolved, including for a zero advance.</returns>
    public bool TryMeasureText(string text, string family, int size, out RmlTextMeasurement measurement,
        RmlFontStyle style = RmlFontStyle.Normal, RmlFontWeight weight = RmlFontWeight.Normal,
        RmlTextShapingContext shaping = default, Rune? previousCharacter = null)
    {
        Guard();
        Text(text);
        string language = ValidateFontQuery(family, size, style, weight, shaping);

        var found = Check(Native.MeasureText(text, family, size, (int)style, (int)weight, language,
            (int)shaping.Direction, (int)shaping.Kerning, shaping.LetterSpacing, (uint)(previousCharacter?.Value ?? 0),
            out var metrics, out var advance)) != 0;
        measurement = found ? new(metrics.ToManaged(), advance) : default;
        return found;
    }

    internal string ValidateFontQuery(string family, int size, RmlFontStyle style, RmlFontWeight weight,
        RmlTextShapingContext shaping)
    {
        Name(family);
        string language = Text(shaping.Language ?? "", nameof(shaping));
        // The bundled engine eagerly rasterizes the ASCII set when opening a size.
        if (size < 1 || (FontEngine is null && size > 4096)) throw new ArgumentOutOfRangeException(nameof(size));
        if (!Enum.IsDefined(style)) throw new ArgumentOutOfRangeException(nameof(style));
        if ((uint)weight > 1000) throw new ArgumentOutOfRangeException(nameof(weight));
        if (!Enum.IsDefined(shaping.Direction) || !Enum.IsDefined(shaping.Kerning))
            throw new ArgumentOutOfRangeException(nameof(shaping));
        if (!float.IsFinite(shaping.LetterSpacing))
            throw new ArgumentOutOfRangeException(nameof(shaping));

        return language;
    }

    private readonly Dictionary<ulong, Func<IRmlRenderBackend, RmlTexture>> _fontTextureFactories = [];

    internal IRmlRenderBackend? FontRenderer(int id) => id < 0 ? null : _renderers[id];

    internal void RememberFontTexture(RmlGlyphTexture source)
    {
        if (source.CreateTexture is { } create) _fontTextureFactories.TryAdd(source.Id, create);
    }

    internal RmlTexture CreateFontTexture(int rendererId, ulong source) =>
        _renderers[rendererId] is { } renderer ? _fontTextureFactories[source](renderer) : default;

    internal void ClearFontTextureFactories() => _fontTextureFactories.Clear();
}

/// <summary>Writes glyph meshes during GenerateText. RmlUi copies the supplied buffers synchronously.</summary>
public readonly unsafe ref struct RmlMeshWriter
{
    private readonly RmlUi _owner;
    private readonly nint _writer;
    private readonly delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> _submit;
    private readonly delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, ulong, byte*, nuint, int, int, int> _submitAtlas;
    private readonly delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, ulong, int, int> _submitCallbackTexture;
    private readonly delegate* unmanaged[Cdecl]<nint, nuint, GlyphInput*, GlyphPlacement*, GlyphPlacement*, int, byte*, nuint, int> _evaluateGlyph;

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct GlyphInput(byte* pixels, RmlGlyphBitmap glyph)
    {
        public readonly byte* Pixels = pixels;
        public readonly nuint Length = (nuint)glyph.Pixels.Length;
        public readonly int BearingX = glyph.BearingX;
        public readonly int BearingY = glyph.BearingY;
        public readonly int Advance = glyph.Advance;
        public readonly int Width = glyph.Width;
        public readonly int Height = glyph.Height;
        public readonly RmlGlyphBitmapFormat Format = glyph.Format;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct GlyphPlacement(RmlGlyphEffectMetrics Bounds, int UsesBaseTexture);

    internal RmlMeshWriter(RmlUi owner, nint writer, delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> submit,
        delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, ulong, byte*, nuint, int, int, int> submitAtlas,
        delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, ulong, int, int> submitCallbackTexture,
        delegate* unmanaged[Cdecl]<nint, nuint, GlyphInput*, GlyphPlacement*, GlyphPlacement*, int, byte*, nuint, int> evaluateGlyph,
        ReadOnlySpan<RmlFontEffect> fontEffects, IRmlRenderBackend? renderer)
    {
        _owner = owner;
        _writer = writer;
        _submit = submit;
        _submitAtlas = submitAtlas;
        _submitCallbackTexture = submitCallbackTexture;
        _evaluateGlyph = evaluateGlyph;
        FontEffects = fontEffects;
        Renderer = renderer;
    }

    /// <summary>Gets the backend for this run, or null when no renderer is associated with its native manager.</summary>
    /// <remarks>Use the backend identity to select per-renderer glyph resources. Submit geometry through this writer.</remarks>
    public IRmlRenderBackend? Renderer { get; }

    /// <summary>Gets the ordered effects prepared for this text run. The span is borrowed during <see cref="IRmlFontEngine.GenerateText"/> only.</summary>
    public ReadOnlySpan<RmlFontEffect> FontEffects { get; }

    /// <summary>Measures the effect quad for a glyph by calling the selected native font effect.</summary>
    /// <param name="effectIndex">Index in <see cref="FontEffects"/>.</param>
    /// <param name="glyph">Rasterized glyph and its baseline-relative bearings.</param>
    /// <returns>Baseline-relative placement, or <see langword="null"/> if the effect omits the glyph.</returns>
    public RmlGlyphEffectPlacement? MeasureGlyphEffect(int effectIndex, scoped RmlGlyphBitmap glyph)
    {
        GlyphPlacement measured = default;
        return EvaluateGlyph(effectIndex, glyph, null, &measured, 0, [])
            ? new(measured.Bounds, measured.UsesBaseTexture != 0)
            : null;
    }

    /// <summary>Generates tightly packed premultiplied RGBA8 pixels for a unique native glyph effect.</summary>
    /// <param name="effectIndex">Index in <see cref="FontEffects"/>.</param>
    /// <param name="glyph">The same bitmap and metrics used to measure the effect.</param>
    /// <param name="placement">The result of <see cref="MeasureGlyphEffect"/> for this glyph and effect.</param>
    /// <param name="destination">Exactly four bytes per effect pixel, with no row padding. Must not overlap the glyph bitmap.</param>
    public void GenerateGlyphEffectTexture(int effectIndex, scoped RmlGlyphBitmap glyph,
        RmlGlyphEffectPlacement placement, scoped Span<byte> destination) =>
        GenerateGlyphEffectTextureCore(effectIndex, glyph, placement, destination, null);

    /// <summary>Generates a unique native glyph effect directly into a rectangle of a premultiplied RGBA8 atlas.</summary>
    /// <param name="effectIndex">Index in <see cref="FontEffects"/>.</param>
    /// <param name="glyph">The same bitmap and metrics used to measure the effect.</param>
    /// <param name="placement">The result of <see cref="MeasureGlyphEffect"/> for this glyph and effect.</param>
    /// <param name="destination">Starts at the rectangle's top-left pixel and includes its final row. Keep its pixels separate from the input glyph.</param>
    /// <param name="destinationStride">Byte distance between rows of the atlas. Must be at least four bytes per effect pixel in a row.</param>
    /// <remarks>Each active row starts clear. Bytes between and beyond rows retain their values.</remarks>
    public void GenerateGlyphEffectTexture(int effectIndex, scoped RmlGlyphBitmap glyph,
        RmlGlyphEffectPlacement placement, scoped Span<byte> destination, int destinationStride) =>
        GenerateGlyphEffectTextureCore(effectIndex, glyph, placement, destination, destinationStride);

    private void GenerateGlyphEffectTextureCore(int effectIndex, scoped RmlGlyphBitmap glyph,
        RmlGlyphEffectPlacement placement, scoped Span<byte> destination, int? destinationStride)
    {
        if (placement.UsesBaseTexture) throw new ArgumentException("This effect uses the base glyph texture.", nameof(placement));
        placement.Bounds.Validate();
        if (placement.Bounds.Width == 0 || placement.Bounds.Height == 0)
            throw new ArgumentException("The effect bitmap must have positive dimensions.", nameof(placement));

        int rowBytes = placement.Bounds.Width * 4;
        int stride = destinationStride ?? rowBytes;
        if (stride < rowBytes) throw new ArgumentOutOfRangeException(nameof(destinationStride));
        long required = (long)(placement.Bounds.Height - 1) * stride + rowBytes;
        if (required > destination.Length || (destinationStride is null && required != destination.Length))
            throw new ArgumentException("The buffer must contain the complete effect bitmap.", nameof(destination));

        var region = destination[..(int)required];
        if (glyph.Pixels.Overlaps(region))
            throw new ArgumentException("The effect bitmap must not overlap the input glyph.", nameof(destination));

        var expected = new GlyphPlacement(placement.Bounds, 0);
        if (!EvaluateGlyph(effectIndex, glyph, &expected, null, stride, region))
            throw new RmlException("RmlUi omitted the glyph effect during rasterization.");
    }

    private bool EvaluateGlyph(int effectIndex, scoped RmlGlyphBitmap glyph, GlyphPlacement* expected, GlyphPlacement* result,
        int stride, scoped Span<byte> destination)
    {
        if (_writer == 0) throw new InvalidOperationException("A mesh writer is available only during GenerateText.");
        if ((uint)effectIndex >= (uint)FontEffects.Length) throw new ArgumentOutOfRangeException(nameof(effectIndex));
        fixed (byte* pixels = glyph.Pixels)
        fixed (byte* output = destination)
        {
            var input = new GlyphInput(pixels, glyph);
            int status = _evaluateGlyph(_writer, (nuint)effectIndex, &input, expected, result, stride, output, (nuint)destination.Length);
            if (status < 0) throw new RmlException("RmlUi rejected the glyph effect bitmap or placement.");
            return status != 0;
        }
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

    /// <summary>Emits triangles sampling a lazily transferred renderer texture or layer capture.</summary>
    /// <param name="vertices">Temporary vertex data copied before this method returns.</param>
    /// <param name="indices">Triangle indices in groups of three.</param>
    /// <param name="texture">Source shared across draws and cached independently per renderer.</param>
    public void AddWithTexture(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, RmlGlyphTexture texture)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ValidateMesh(vertices, indices);
        _owner.RememberFontTexture(texture);
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
            if (_submitCallbackTexture(_writer, v, (nuint)vertices.Length, i, (nuint)indices.Length,
                texture.Id, texture.CreateTexture is null ? 1 : 0) == 0)
                throw new RmlException("RmlUi rejected the glyph texture mesh.");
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
