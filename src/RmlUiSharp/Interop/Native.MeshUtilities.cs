using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_generate_mesh")]
    internal static partial long GenerateMesh(byte kind, ReadOnlySpan<float> data, nuint count,
        ReadOnlySpan<uint> colors, nuint colorCount, nuint destination, nuint visitor);
}
