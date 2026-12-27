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
        private delegate* unmanaged[Cdecl]<int, void> _enableClip = &EffectEnableClip;
        private delegate* unmanaged[Cdecl]<int, RmlVertex*, nuint, int*, nuint, float, float, void> _renderClip = &EffectRenderClip;
        private delegate* unmanaged[Cdecl]<nuint> _pushLayer = &EffectPushLayer;
        private delegate* unmanaged[Cdecl]<nuint, nuint, int, nuint*, nuint, void> _composite = &EffectComposite;
        private delegate* unmanaged[Cdecl]<void> _popLayer = &EffectPopLayer;
        private delegate* unmanaged[Cdecl]<nuint> _saveTexture = &EffectSaveTexture;
        private delegate* unmanaged[Cdecl]<nuint> _saveMask = &EffectSaveMask;
        private delegate* unmanaged[Cdecl]<byte*, RmlFilterParameters*, nuint> _compileFilter = &EffectCompileFilter;
        private delegate* unmanaged[Cdecl]<nuint, void> _releaseFilter = &EffectReleaseFilter;
        private delegate* unmanaged[Cdecl]<byte*, ShaderParameters*, nuint> _compileShader = &EffectCompileShader;
        private delegate* unmanaged[Cdecl]<nuint, RmlVertex*, nuint, int*, nuint, float, float, nuint, double, void> _renderShader = &EffectRenderShader;
        private delegate* unmanaged[Cdecl]<nuint, void> _releaseShader = &EffectReleaseShader;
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
    private static void EffectEnableClip(int enabled)
    {
        using var scope = Host.EnterCallback();
        try { Host.Renderer?.EnableClipMask(enabled != 0); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectRenderClip(int operation, RmlVertex* vertices, nuint vertexCount, int* indices, nuint indexCount, float x, float y)
    {
        using var scope = Host.EnterCallback();
        try { Host.Renderer?.RenderToClipMask((RmlClipMaskOperation)operation, new(vertices, checked((int)vertexCount)), new(indices, checked((int)indexCount)), new(x, y)); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectPushLayer()
    {
        using var scope = Host.EnterCallback();
        try { return Host.Renderer?.PushLayer() ?? 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectComposite(nuint source, nuint destination, int blend, nuint* filters, nuint count)
    {
        using var scope = Host.EnterCallback();
        try { Host.Renderer?.CompositeLayers(source, destination, (RmlBlendMode)blend, new(filters, checked((int)count))); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectPopLayer()
    {
        using var scope = Host.EnterCallback();
        try { Host.Renderer?.PopLayer(); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectSaveTexture()
    {
        using var scope = Host.EnterCallback();
        try { return Host.Renderer?.SaveLayerAsTexture() ?? 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectSaveMask()
    {
        using var scope = Host.EnterCallback();
        try { return Host.Renderer?.SaveLayerAsMaskImage() ?? 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectCompileFilter(byte* name, RmlFilterParameters* parameters)
    {
        using var scope = Host.EnterCallback();
        try { return Host.Renderer?.CompileFilter(Utf8(name), *parameters) ?? 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectReleaseFilter(nuint filter)
    {
        using var scope = Host.EnterCallback();
        try { Host.Renderer?.ReleaseFilter(filter); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint EffectCompileShader(byte* name, ShaderParameters* parameters)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var p = *parameters;
            var stops = new ReadOnlySpan<RmlColorStop>(p.Stops, checked((int)p.StopCount)).ToArray();
            return Host.Renderer?.CompileShader(Utf8(name), new(p.Repeating != 0, p.P0, p.P1, p.Center, p.Radius,
                p.Angle, Utf8(p.Value), p.Dimensions, stops)) ?? 0;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectRenderShader(nuint shader, RmlVertex* vertices, nuint vertexCount, int* indices, nuint indexCount, float x, float y, nuint texture, double elapsedTime)
    {
        using var scope = Host.EnterCallback();
        try { Host.Renderer?.RenderShader(shader, new(vertices, checked((int)vertexCount)), new(indices, checked((int)indexCount)), new(x, y), texture, elapsedTime); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void EffectReleaseShader(nuint shader)
    {
        using var scope = Host.EnterCallback();
        try { Host.Renderer?.ReleaseShader(shader); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
