using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_computed_style_properties")]
    internal static partial long ComputedStyleProperties(long element, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_computed_style_motion")]
    internal static partial long ComputedStyleMotion(long element, nuint destination, nuint writeAnimation, nuint writeTransition, nuint writeTransform);

    [LibraryImport(Library, EntryPoint = "rml_parsed_property_transform")]
    internal static partial long ParsedPropertyTransform(long property, nuint destination, nuint writer);
}
