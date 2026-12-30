using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_retain_element_style_property")]
    internal static partial long RetainElementStyleProperty(long element, int property,
        [MarshalAs(UnmanagedType.U1)] bool local, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_inspect_element_style", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InspectElementStyle(long element, int kind, int key, string name, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_inspect_resolved_keyframe_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InspectResolvedKeyframeProperty(long element, string name, int index, int key, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_copy_element_inline_styles")]
    internal static partial long CopyElementInlineStyles(long element, long dictionary);

    [LibraryImport(Library, EntryPoint = "rml_element_style_is_dirty")]
    internal static partial long ElementStyleIsDirty(long element);

    [LibraryImport(Library, EntryPoint = "rml_resolve_element_relative_length")]
    internal static partial long ResolveElementRelativeLength(long element, float number, RmlUnit unit,
        RmlRelativeTarget target, out float value);

    [LibraryImport(Library, EntryPoint = "rml_resolve_property_relative_length")]
    internal static partial long ResolvePropertyRelativeLength(long element, int property, float number, RmlUnit unit, out float value);
}
