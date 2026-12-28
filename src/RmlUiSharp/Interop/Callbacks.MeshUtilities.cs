using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// The stateless generator lends tightly packed native buffers only during the copy callback.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private sealed class MeshTransfer
    {
        public RmlMesh? Mesh { get; set; }
        public ExceptionDispatchInfo? Error { get; set; }
    }

    internal static RmlMesh GenerateMesh(byte kind, ReadOnlySpan<float> data, ReadOnlySpan<uint> colors)
    {
        var target = new MeshTransfer();
        using var handle = new GCHandle<MeshTransfer>(target);
        var destination = (nuint)GCHandle<MeshTransfer>.ToIntPtr(handle);
        var visitor = (nuint)(delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, int>)&WriteGeneratedMesh;
        var status = Native.GenerateMesh(kind, data, (nuint)data.Length, colors, (nuint)colors.Length, destination, visitor);
        target.Error?.Throw();
        if (status < 0) throw new RmlException(Native.ReadOutput());
        return target.Mesh ?? throw new InvalidOperationException("The generated mesh did not return a value.");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteGeneratedMesh(nint destination, RmlVertex* vertices, nuint vertexCount, int* indices, nuint indexCount)
    {
        var target = GCHandle<MeshTransfer>.FromIntPtr(destination).Target!;
        try
        {
            target.Mesh = new(new ReadOnlySpan<RmlVertex>(vertices, checked((int)vertexCount)).ToArray(),
                new ReadOnlySpan<int>(indices, checked((int)indexCount)).ToArray());
            return 1;
        }
        catch (Exception error)
        {
            target.Error = ExceptionDispatchInfo.Capture(error);
            return 0;
        }
    }
}
