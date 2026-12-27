using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_bind_array", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindArray(long id, string name, int kind, long token);
}
