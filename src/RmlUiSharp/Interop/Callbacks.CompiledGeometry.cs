using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// Borrowed native mesh spans are valid only while the synchronous callback runs.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    [StructLayout(LayoutKind.Sequential)]
    private struct GeometryCallbacks
    {
        private delegate* unmanaged[Cdecl]<int, RmlVertex*, nuint, int*, nuint, nuint*, int> _compile = &CompileGeometry;
        private delegate* unmanaged[Cdecl]<int, nuint, float, float, nuint, void> _render = &RenderGeometry;
        private delegate* unmanaged[Cdecl]<int, nuint, void> _release = &ReleaseGeometry;

        public GeometryCallbacks() { }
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
    private static void ReleaseGeometry(int rendererId, nuint geometry)
    {
        using var scope = Host.EnterCallback();
        try { ((IRmlCompiledGeometryRenderer)Host.RendererFor(rendererId)!).ReleaseGeometry(geometry); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
