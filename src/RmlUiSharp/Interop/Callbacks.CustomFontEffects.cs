using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct FontEffectConfiguration(RmlColor Color, RmlEffectLayer Layer, int UniqueTexture, uint Generation);

    private sealed class FontEffectSnapshotTransfer
    {
        internal IReadOnlyList<RmlFontEffect>? Effects { get; set; }
    }

    internal static bool TrySnapshotParsedFontEffects(RmlUi ui, long property, [NotNullWhen(true)] out IReadOnlyList<RmlFontEffect>? effects)
    {
        var transfer = new FontEffectSnapshotTransfer();
        using var handle = new GCHandle<FontEffectSnapshotTransfer>(transfer);
        var result = ui.Check(Native.ParsedPropertyFontEffects(property, (nuint)GCHandle<FontEffectSnapshotTransfer>.ToIntPtr(handle),
            (nuint)(delegate* unmanaged[Cdecl]<nint, RmlFontEffect*, nuint, int>)&WriteFontEffectSnapshot));
        effects = result == 0 ? null : transfer.Effects;
        return effects is not null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteFontEffectSnapshot(nint destination, RmlFontEffect* values, nuint count)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var transfer = GCHandle<FontEffectSnapshotTransfer>.FromIntPtr(destination).Target!;
            transfer.Effects = Array.AsReadOnly(new ReadOnlySpan<RmlFontEffect>(values, checked((int)count)).ToArray());
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GlyphView
    {
        public byte* Bitmap;
        public int BearingX, BearingY, Advance, Width, Height;
        public RmlGlyphBitmapFormat Format;
        public readonly RmlGlyphBitmap Borrow()
        {
            if (Width < 0 || Height < 0 || !Enum.IsDefined(Format)) throw new InvalidOperationException("Invalid native glyph bitmap.");
            var bytes = Bitmap == null ? 0 : checked(Width * Height * (Format == RmlGlyphBitmapFormat.A8 ? 1 : 4));
            return new(BearingX, BearingY, Advance, Width, Height, Format, new(Bitmap, bytes));
        }
    }

    internal static nuint FontEffectCreateCallback => (nuint)(delegate* unmanaged[Cdecl]<long, nint,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int>, FontEffectConfiguration*, long>)&CreateFontEffect;
    internal static nuint FontEffectReleaseCallback => (nuint)(delegate* unmanaged[Cdecl]<long, void>)&ReleaseCustomFontEffect;
    internal static nuint FontEffectMetricsCallback => (nuint)(delegate* unmanaged[Cdecl]<long, GlyphView*, RmlGlyphEffectMetrics*, int>)&FontEffectMetrics;
    internal static nuint FontEffectGenerateCallback => (nuint)(delegate* unmanaged[Cdecl]<long, GlyphView*, byte*, int, int, int, int>)&FontEffectGenerate;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static long CreateFontEffect(long factory, nint view,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int> read, FontEffectConfiguration* configuration)
    {
        using var scope = Host.EnterCallback();
        try
        {
            using var transfer = new StyleTransfer();
            if (read(view, transfer.Destination, &WriteStyleProperty) == 0) return 0;
            return Host.CreateCustomFontEffect(factory, transfer.Properties.ToDictionary(p => p.Name, StringComparer.Ordinal).AsReadOnly(), out *configuration);
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int FontEffectMetrics(long token, GlyphView* glyph, RmlGlyphEffectMetrics* metrics)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var result = Host.GetCustomFontEffect(token).GetGlyphMetrics(glyph->Borrow(), *metrics);
            if (result is not { } value) return 0;
            value.Validate();
            *metrics = value;
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int FontEffectGenerate(long token, GlyphView* glyph, byte* pixels, int width, int height, int stride)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (pixels == null || width is <= 0 or > 4096 || height is <= 0 or > 4096 || stride < width * 4)
                throw new InvalidOperationException("Invalid native glyph texture.");
            Host.GetCustomFontEffect(token).GenerateGlyphTexture(glyph->Borrow(), new(pixels, width, height, stride));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseCustomFontEffect(long token)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseCustomFontEffect(token); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
