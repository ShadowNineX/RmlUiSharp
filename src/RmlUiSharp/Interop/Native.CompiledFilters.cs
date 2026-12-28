using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_compile_manager_filter", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long CompileManagerFilter(string context, long manager, string name, nuint parameters);

    [LibraryImport(Library, EntryPoint = "rml_release_manager_filter")]
    internal static partial long ReleaseManagerFilter(long manager, long filter);
}
