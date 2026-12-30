using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Native glyph bitmap format.</summary>
public enum RmlGlyphBitmapFormat
{
    /// <summary>Four RGBA channels per pixel.</summary>
    Rgba8,
    /// <summary>One alpha channel per pixel.</summary>
    A8
}

/// <summary>Borrowed glyph bitmap and metrics.</summary>
public readonly ref struct RmlGlyphBitmap
{
    internal RmlGlyphBitmap(int bearingX, int bearingY, int advance, int width, int height, RmlGlyphBitmapFormat format, ReadOnlySpan<byte> pixels)
    {
        BearingX = bearingX;
        BearingY = bearingY;
        Advance = advance;
        Width = width;
        Height = height;
        Format = format;
        Pixels = pixels;
    }

    /// <summary>Describes a glyph rasterized by a replacement font engine, borrowing its packed pixel buffer.</summary>
    /// <param name="pixels">Tightly packed A8 coverage or premultiplied RGBA8 bytes.</param>
    /// <param name="width">Bitmap width in pixels, from zero to 4096.</param>
    /// <param name="height">Bitmap height in pixels, from zero to 4096.</param>
    /// <param name="format">Pixel layout.</param>
    /// <param name="bearingX">Horizontal offset from the glyph cursor to the bitmap.</param>
    /// <param name="bearingY">Distance above the baseline to the top of the bitmap.</param>
    /// <param name="advance">Horizontal advance in pixels.</param>
    public RmlGlyphBitmap(ReadOnlySpan<byte> pixels, int width, int height, RmlGlyphBitmapFormat format,
        int bearingX = 0, int bearingY = 0, int advance = 0)
        : this(bearingX, bearingY, advance, width, height, format, pixels)
    {
        if (width is < 0 or > RmlGlyphEffectMetrics.MaximumSize) throw new ArgumentOutOfRangeException(nameof(width));
        if (height is < 0 or > RmlGlyphEffectMetrics.MaximumSize) throw new ArgumentOutOfRangeException(nameof(height));
        if (bearingX is < -RmlGlyphEffectMetrics.MaximumOrigin or > RmlGlyphEffectMetrics.MaximumOrigin)
            throw new ArgumentOutOfRangeException(nameof(bearingX));
        if (bearingY is < -RmlGlyphEffectMetrics.MaximumOrigin or > RmlGlyphEffectMetrics.MaximumOrigin)
            throw new ArgumentOutOfRangeException(nameof(bearingY));
        if (!Enum.IsDefined(format)) throw new ArgumentOutOfRangeException(nameof(format));
        if (pixels.Length != width * height * (format == RmlGlyphBitmapFormat.A8 ? 1 : 4))
            throw new ArgumentException("The buffer size must match the packed glyph bitmap.", nameof(pixels));
    }
    /// <summary>Horizontal bearing in pixels.</summary>
    public int BearingX { get; }
    /// <summary>Vertical bearing in pixels.</summary>
    public int BearingY { get; }
    /// <summary>Horizontal advance in pixels.</summary>
    public int Advance { get; }
    /// <summary>Bitmap width in pixels.</summary>
    public int Width { get; }
    /// <summary>Bitmap height in pixels.</summary>
    public int Height { get; }
    /// <summary>Native bitmap format; A8 has one byte per pixel and Rgba8 has four.</summary>
    public RmlGlyphBitmapFormat Format { get; }
    /// <summary>Packed bitmap bytes, empty if the glyph has no bitmap.</summary>
    public ReadOnlySpan<byte> Pixels { get; }
    /// <summary>Returns the alpha coverage of a glyph bitmap pixel.</summary>
    public byte GetAlpha(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) throw new ArgumentOutOfRangeException(nameof(x));
        if (Pixels.IsEmpty) return 0;
        var index = checked(y * Width + x);
        return Format == RmlGlyphBitmapFormat.A8 ? Pixels[index] : Pixels[checked(index * 4 + 3)];
    }
}

/// <summary>Pixel origin and dimensions of a glyph's effect bitmap, as used by native RmlUi.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlGlyphEffectMetrics(int OriginX, int OriginY, int Width, int Height)
{
    internal const int MaximumSize = 4096;
    internal const int MaximumOrigin = 1000000;

    internal void Validate()
    {
        if (Width is < 0 or > MaximumSize || Height is < 0 or > MaximumSize ||
            OriginX is < -MaximumOrigin or > MaximumOrigin || OriginY is < -MaximumOrigin or > MaximumOrigin)
            throw new ArgumentOutOfRangeException(nameof(RmlGlyphEffectMetrics), "Invalid glyph effect bounds.");
    }
}

/// <summary>Borrowed writable glyph rectangle in the native font atlas.</summary>
/// <remarks>Each row is tightly bounded to this glyph only, although the native atlas has a wider stride.
/// Write RGBA8 premultiplied bytes. Pixels initially contain zero.</remarks>
// Only the checked width of one atlas row is exposed; the ref struct borrows native memory during generation.
public readonly unsafe ref struct RmlGlyphEffectTexture // sonda-ignore: cs/unsafe-code
{
    private readonly byte* _data;
    private readonly int _stride;
    internal RmlGlyphEffectTexture(byte* data, int width, int height, int stride)
    {
        _data = data;
        Width = width;
        Height = height;
        _stride = stride;
    }
    /// <summary>Glyph rectangle width in pixels.</summary>
    public int Width { get; }
    /// <summary>Glyph rectangle height in pixels.</summary>
    public int Height { get; }
    /// <summary>Returns the writable RGBA8 bytes of one row, excluding atlas padding and neighboring glyphs.</summary>
    public Span<byte> GetRow(int row)
    {
        if ((uint)row >= (uint)Height || _data == null) throw new ArgumentOutOfRangeException(nameof(row));
        return new(_data + checked((nint)row * _stride), checked(Width * 4));
    }
}

/// <summary>Managed implementation of a native RCSS font effect such as a custom outline or shadow.</summary>
/// <remarks>All callbacks are synchronous and must not re-enter RmlUi. Within one factory generation,
/// equivalent RCSS properties must produce equivalent effects because RmlUi can reuse their glyph textures.</remarks>
public interface IRmlCustomFontEffect
{
    /// <summary>Effect geometry color, in straight-alpha RGBA8.</summary>
    RmlColor Color => new(255, 255, 255);
    /// <summary>Layer behind or in front of the base glyphs.</summary>
    RmlEffectLayer Layer => RmlEffectLayer.Back;
    /// <summary>Whether this effect generates a separate native glyph atlas instead of sharing the base texture.</summary>
    bool HasUniqueTexture => false;
    /// <summary>Returns the updated glyph metrics, or null to omit this glyph. Dimensions are ignored for shared textures.</summary>
    RmlGlyphEffectMetrics? GetGlyphMetrics(RmlGlyphBitmap glyph, RmlGlyphEffectMetrics original) => original;
    /// <summary>Writes pixels of a unique glyph texture. Called only for effects that generate a unique texture.</summary>
    void GenerateGlyphTexture(RmlGlyphBitmap glyph, RmlGlyphEffectTexture texture) { }
    /// <summary>Called when RmlUi releases the font effect instance.</summary>
    void OnRelease() { }
}

public sealed partial class RmlUi
{
    private readonly record struct FontEffectFactory(Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomFontEffect?> Create,
        uint Generation);
    private readonly Dictionary<long, FontEffectFactory> _fontEffectFactories = [];
    private readonly Dictionary<string, long> _fontEffectRegistrations = new(StringComparer.Ordinal);
    private readonly Dictionary<long, IRmlCustomFontEffect> _customFontEffects = [];
    private long _nextFontEffectFactory, _nextCustomFontEffect;

    /// <summary>Registers a custom native font effect and its ordered RCSS shorthand.</summary>
    /// <remarks>Register before loading sheets using the effect. All properties contribute to the native effect fingerprint.
    /// The default native font engine calls the glyph hooks. Replacement engines can invoke them through their mesh writer.</remarks>
    public RmlUi RegisterFontEffectInstancer(string name, IReadOnlyList<RmlEffectProperty> properties,
        Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomFontEffect?> factory,
        RmlShorthandType shorthand = RmlShorthandType.FallThrough)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(factory);
        var token = checked(++_nextFontEffectFactory);
        _fontEffectFactories.Add(token, new(factory, 0));
        bool reservedName = false;
        bool registered = false;
        try
        {
            RegisterEffectSchema("font-effect", properties, shorthand, (ptr, count) =>
            {
                reservedName = _fontEffectRegistrations.TryAdd(name, token);
                if (!reservedName)
                    throw new RmlException("Font effect instancer name is already registered or invalid.");
                var result = Native.RegisterFontEffectInstancer(name, token, ptr, count, shorthand,
                    Callbacks.FontEffectCreateCallback, Callbacks.FontEffectReleaseCallback, Callbacks.FontEffectMetricsCallback, Callbacks.FontEffectGenerateCallback);
                // A managed parser error can be surfaced after the native factory commits.
                registered = result >= 0;
                Check(result);
            });
        }
        catch when (!registered)
        {
            if (reservedName) _fontEffectRegistrations.Remove(name);
            _fontEffectFactories.Remove(token);
            throw;
        }
        return this;
    }

    /// <summary>Replaces the factory used when parsing future declarations of a managed font effect.</summary>
    /// <param name="name">The registered custom RCSS font effect name.</param>
    /// <param name="factory">Creates a font effect from properties parsed by the existing registration.</param>
    /// <returns>This session.</returns>
    /// <remarks>Existing declarations retain their instances and glyph textures. The replacement keeps the
    /// original property definitions, parsers and shorthand, and starts a new native fingerprint generation.</remarks>
    /// <exception cref="RmlException">The name has no managed font effect registration.</exception>
    public RmlUi ReplaceFontEffectInstancer(string name, Func<IReadOnlyDictionary<string, RmlStyleProperty>, IRmlCustomFontEffect?> factory)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(factory);
        if (!_fontEffectRegistrations.TryGetValue(name, out long token))
            throw new RmlException("The font effect has no managed instancer registration.");
        _fontEffectFactories[token] = new(factory, checked(_fontEffectFactories[token].Generation + 1));
        return this;
    }

    internal long CreateCustomFontEffect(long factory, IReadOnlyDictionary<string, RmlStyleProperty> properties,
        out Callbacks.FontEffectConfiguration configuration)
    {
        configuration = default;
        var registration = _fontEffectFactories[factory];
        var effect = registration.Create(properties);
        if (effect is null) return 0;
        var layer = effect.Layer;
        if (!Enum.IsDefined(layer)) throw new ArgumentOutOfRangeException(nameof(layer));
        configuration = new(effect.Color, layer, effect.HasUniqueTexture ? 1 : 0, registration.Generation);
        var token = checked(++_nextCustomFontEffect);
        _customFontEffects.Add(token, effect);
        return token;
    }
    internal IRmlCustomFontEffect GetCustomFontEffect(long token) => _customFontEffects[token];
    internal void ReleaseCustomFontEffect(long token)
    {
        if (_customFontEffects.Remove(token, out var effect)) effect.OnRelease();
    }
}
