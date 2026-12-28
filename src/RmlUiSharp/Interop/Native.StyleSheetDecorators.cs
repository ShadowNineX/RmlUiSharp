using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_instance_element_decorators")]
    internal static partial long InstanceElementDecorators(long element, long declaration);
}
