using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_run_convolution_filter")]
    internal static partial long RunConvolutionFilter(ReadOnlySpan<float> kernel, nuint kernelLength,
        int radiusX, int radiusY, int operation, ReadOnlySpan<byte> source, nuint sourceLength,
        int sourceWidth, int sourceHeight, int sourceFormat, Span<byte> destination, nuint destinationLength,
        int destinationWidth, int destinationHeight, int destinationStride, int destinationFormat, int offsetX, int offsetY);
}
