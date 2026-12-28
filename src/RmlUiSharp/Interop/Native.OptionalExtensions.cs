using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_run_extension_element_operation")]
    internal static partial long RunExtensionElementOperation(long id, nuint operation);
}
