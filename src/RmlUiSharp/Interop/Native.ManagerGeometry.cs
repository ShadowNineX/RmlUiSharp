using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// Both pinned buffers are borrowed for a synchronous native copy.
internal static unsafe partial class Native // sonda-ignore: cs/unsafe-code
{
    [LibraryImport(Library, EntryPoint = "rml_make_manager_geometry", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MakeManagerGeometry(string context, long manager, byte* vertices, nuint vertexLength, int* indices, nuint indexCount);

    [LibraryImport(Library, EntryPoint = "rml_replace_manager_geometry")]
    internal static partial long ReplaceManagerGeometry(long manager, long geometry, byte* vertices, nuint vertexLength,
        int* indices, nuint indexCount);

    [LibraryImport(Library, EntryPoint = "rml_release_manager_geometry")]
    internal static partial long ReleaseManagerGeometry(long manager, long geometry);
}
