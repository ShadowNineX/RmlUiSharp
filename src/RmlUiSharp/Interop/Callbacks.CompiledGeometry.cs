using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// Borrowed native mesh spans are valid only while the synchronous callback runs.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    // Matches the native RendererCapability bits in host.hpp.
    [Flags]
    private enum RendererCapabilities
    {
        None = 0,
        Compile = 1,
        ClipMask = 2,
        Shader = 4,
        Layers = 8,
        Legacy = 16
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GeometryCallbacks
    {
        private delegate* unmanaged[Cdecl]<int, RmlVertex*, nuint, int*, nuint, nuint*, int> _compile = &CompileGeometry;
        private delegate* unmanaged[Cdecl]<int, nuint, float, float, nuint, void> _render = &RenderGeometry;
        private delegate* unmanaged[Cdecl]<int, nuint, void> _release = &ReleaseGeometry;
        private delegate* unmanaged[Cdecl]<int, int, nuint, float, float, void> _renderClip = &RenderCompiledClipMask;
        private delegate* unmanaged[Cdecl]<int, nuint, nuint, float, float, nuint, double, void> _renderShader = &RenderCompiledShader;
        private delegate* unmanaged[Cdecl]<int, RmlLegacyVertex*, int, int*, int, nuint, nuint*, int> _compileLegacy = &CompileLegacyGeometry;
        private delegate* unmanaged[Cdecl]<int, nuint, float, float, void> _renderLegacy = &RenderLegacyGeometry;
        private delegate* unmanaged[Cdecl]<int, nuint, void> _releaseLegacy = &ReleaseLegacyGeometry;

        public GeometryCallbacks() { }
    }

    private static RmlLegacyRendererAdapter.NativeInterface LegacyBackend(int rendererId) =>
        (RmlLegacyRendererAdapter.NativeInterface)Host.BackendFor(rendererId)!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CompileLegacyGeometry(int rendererId, RmlLegacyVertex* vertices, int count, int* indices,
        int indexCount, nuint texture, nuint* handle)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var backend = LegacyBackend(rendererId);
            *handle = backend.Host.CompileGeometry(new(vertices, count), new(indices, indexCount), backend.ResolveTexture(texture));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RenderLegacyGeometry(int rendererId, nuint geometry, float x, float y)
    {
        using var scope = Host.EnterCallback();
        try { LegacyBackend(rendererId).Host.DrawCompiledGeometry(geometry, new(x, y)); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseLegacyGeometry(int rendererId, nuint geometry)
    {
        using var scope = Host.EnterCallback();
        try { LegacyBackend(rendererId).Host.ReleaseCompiledGeometry(geometry); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CompileGeometry(int rendererId, RmlVertex* vertices, nuint count, int* indices, nuint indexCount, nuint* handle)
    {
        using var scope = Host.EnterCallback();
        try
        {
            *handle = ((IRmlCompiledGeometryRenderer)Host.RendererFor(rendererId)!)
                .CompileGeometry(new(vertices, checked((int)count)), new(indices, checked((int)indexCount)));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RenderGeometry(int rendererId, nuint geometry, float x, float y, nuint texture)
    {
        using var scope = Host.EnterCallback();
        try { ((IRmlCompiledGeometryRenderer)Host.RendererFor(rendererId)!).RenderGeometry(geometry, new(x, y), texture); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RenderCompiledClipMask(int rendererId, int operation, nuint geometry, float x, float y)
    {
        using var scope = Host.EnterCallback();
        try
        {
            ((IRmlCompiledClipMaskRenderer)Host.RendererFor(rendererId)!)
                .RenderCompiledToClipMask((RmlClipMaskOperation)operation, geometry, new(x, y));
        }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RenderCompiledShader(int rendererId, nuint shader, nuint geometry, float x, float y,
        nuint texture, double elapsedTime)
    {
        using var scope = Host.EnterCallback();
        try
        {
            ((IRmlCompiledShaderRenderer)Host.RendererFor(rendererId)!)
                .RenderCompiledShader(shader, geometry, new(x, y), texture, elapsedTime);
        }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseGeometry(int rendererId, nuint geometry)
    {
        using var scope = Host.EnterCallback();
        try { ((IRmlCompiledGeometryRenderer)Host.RendererFor(rendererId)!).ReleaseGeometry(geometry); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
