using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_computed_style_properties")]
    internal static partial long ComputedStyleProperties(long element, nuint destination);
}
