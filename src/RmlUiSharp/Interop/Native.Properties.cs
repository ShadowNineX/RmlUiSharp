using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_bind_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindProperty(long id, string name, int kind, long token, [MarshalAs(UnmanagedType.U1)] bool writable);

    [LibraryImport(Library, EntryPoint = "rml_model_dirty_variable", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelDirtyVariable(long id, string name);
}
