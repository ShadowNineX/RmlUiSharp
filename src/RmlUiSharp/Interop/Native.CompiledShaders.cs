using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_compile_manager_shader", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long CompileManagerShader(string context, long manager, string name, nuint parameters);

    [LibraryImport(Library, EntryPoint = "rml_release_manager_shader")]
    internal static partial long ReleaseManagerShader(long manager, long shader);
}
