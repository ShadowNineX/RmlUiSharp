using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// Each unmanaged entry point consumes only the spans borrowed for the duration of a draw.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    // This nested sequential table is embedded once at the end of Callbacks so partial
    // declarations cannot change the native ABI field order.
    [StructLayout(LayoutKind.Sequential)]
    internal struct EffectCallbacks
    {
        private delegate* unmanaged[Cdecl]<int, int, void> _enableClip = &EffectEnableClip;
        private delegate* unmanaged[Cdecl]<int, int, RmlVertex*, nuint, int*, nuint, float, float, void> _renderClip = &EffectRenderClip;
        private delegate* unmanaged[Cdecl]<int, nuint> _pushLayer = &EffectPushLayer;
        private delegate* unmanaged[Cdecl]<int, nuint, nuint, int, nuint*, nuint, void> _composite = &EffectComposite;
        private delegate* unmanaged[Cdecl]<int, void> _popLayer = &EffectPopLayer;
        private delegate* unmanaged[Cdecl]<int, nuint> _saveTexture = &EffectSaveTexture;
        private delegate* unmanaged[Cdecl]<int, nuint> _saveMask = &EffectSaveMask;
        private delegate* unmanaged[Cdecl]<int, byte*, RmlFilterParameters*, nint,
            delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, nuint, int>, int>,
            nuint> _compileFilter = &EffectCompileFilter;
        private delegate* unmanaged[Cdecl]<int, nuint, void> _releaseFilter = &EffectReleaseFilter;
        private delegate* unmanaged[Cdecl]<int, byte*, ShaderParameters*, nint,
            delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, nuint, int>, int>,
            nuint> _compileShader = &EffectCompileShader;
        private delegate* unmanaged[Cdecl]<int, nuint, RmlVertex*, nuint, int*, nuint, float, float, nuint, double, void> _renderShader = &EffectRenderShader;
        private delegate* unmanaged[Cdecl]<int, nuint, void> _releaseShader = &EffectReleaseShader;
        public EffectCallbacks() { }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShaderParameters
    {
        public int Repeating;
        public Vector2 P0, P1, Center, Radius;
        public float Angle;
        public byte* Value;
        public Vector2 Dimensions;
        public RmlColorStop* Stops;
        public nuint StopCount;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectEnableClip(int rendererId, int enabled)
    {
        using var scope = Host.EnterCallback();
        try { Host.RendererFor(rendererId)?.EnableClipMask(enabled != 0); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectRenderClip(int rendererId, int operation, RmlVertex* vertices, nuint vertexCount, int* indices, nuint indexCount, float x, float y)
    {
        using var scope = Host.EnterCallback();
        try { Host.RendererFor(rendererId)?.RenderToClipMask((RmlClipMaskOperation)operation, new(vertices, checked((int)vertexCount)), new(indices, checked((int)indexCount)), new(x, y)); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectPushLayer(int rendererId)
    {
        using var scope = Host.EnterCallback();
        try { return Host.RendererFor(rendererId)?.PushLayer() ?? 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectComposite(int rendererId, nuint source, nuint destination, int blend, nuint* filters, nuint count)
    {
        using var scope = Host.EnterCallback();
        try { Host.RendererFor(rendererId)?.CompositeLayers(source, destination, (RmlBlendMode)blend, new(filters, checked((int)count))); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectPopLayer(int rendererId)
    {
        using var scope = Host.EnterCallback();
        try { Host.RendererFor(rendererId)?.PopLayer(); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectSaveTexture(int rendererId)
    {
        using var scope = Host.EnterCallback();
        try { return Host.RendererFor(rendererId)?.SaveLayerAsTexture() ?? 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectSaveMask(int rendererId)
    {
        using var scope = Host.EnterCallback();
        try { return Host.RendererFor(rendererId)?.SaveLayerAsMaskImage() ?? 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectCompileFilter(int rendererId, byte* name, RmlFilterParameters* parameters,
        nint dictionary, delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, nuint, int>, int> read)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var renderer = Host.RendererFor(rendererId);
            if (renderer is not IRmlFilterParameterRenderer named)
                return renderer?.CompileFilter(Utf8(name), *parameters) ?? 0;

            return named.CompileFilterWithParameters(Utf8(name), *parameters, SnapshotEffectParameters(dictionary, read, "filter"));
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static IReadOnlyDictionary<string, object?> SnapshotEffectParameters(nint dictionary,
        delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, nuint, int>, int> read, string effect)
    {
        var transfer = new AttributeTransfer();
        using var handle = new GCHandle<AttributeTransfer>(transfer);
        if (read(dictionary, GCHandle<AttributeTransfer>.ToIntPtr(handle), &WriteValues) == 0)
            throw new RmlException($"Could not read native {effect} parameters.");
        return transfer.Values!;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectReleaseFilter(int rendererId, nuint filter)
    {
        using var scope = Host.EnterCallback();
        try { Host.RendererFor(rendererId)?.ReleaseFilter(filter); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectCompileShader(int rendererId, byte* name, ShaderParameters* parameters,
        nint dictionary, delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, nuint, int>, int> read)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var renderer = Host.RendererFor(rendererId);
            if (renderer is null) return 0;
            var shader = Utf8(name);
            var p = *parameters;
            var stops = new ReadOnlySpan<RmlColorStop>(p.Stops, checked((int)p.StopCount)).ToArray();
            var standard = new RmlShaderParameters(p.Repeating != 0, p.P0, p.P1, p.Center, p.Radius,
                p.Angle, Utf8(p.Value), p.Dimensions, stops);
            return renderer is IRmlShaderParameterRenderer named
                ? named.CompileShaderWithParameters(shader, standard, SnapshotEffectParameters(dictionary, read, "shader"))
                : renderer.CompileShader(shader, standard);
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectRenderShader(int rendererId, nuint shader, RmlVertex* vertices, nuint vertexCount, int* indices, nuint indexCount, float x, float y, nuint texture, double elapsedTime)
    {
        using var scope = Host.EnterCallback();
        try { Host.RendererFor(rendererId)?.RenderShader(shader, new(vertices, checked((int)vertexCount)), new(indices, checked((int)indexCount)), new(x, y), texture, elapsedTime); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectReleaseShader(int rendererId, nuint shader)
    {
        using var scope = Host.EnterCallback();
        try { Host.RendererFor(rendererId)?.ReleaseShader(shader); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
