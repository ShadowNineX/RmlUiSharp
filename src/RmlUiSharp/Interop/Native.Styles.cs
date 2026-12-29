using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_resolve_style_value")]
    internal static partial long ResolveStyleValue(long id, float number, RmlUnit unit, float baseValue,
        [MarshalAs(UnmanagedType.U1)] bool length, out float result);

    [LibraryImport(Library, EntryPoint = "rml_element_position")]
    internal static partial long ElementPosition(long id);

    [LibraryImport(Library, EntryPoint = "rml_element_display")]
    internal static partial long ElementDisplay(long id);

    [LibraryImport(Library, EntryPoint = "rml_element_float")]
    internal static partial long ElementFloat(long id);

    [LibraryImport(Library, EntryPoint = "rml_style_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long StyleProperty(long id, string name, [MarshalAs(UnmanagedType.U1)] bool local, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_local_style_properties")]
    internal static partial long LocalStyleProperties(long id, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_iterate_local_properties")]
    internal static partial long IterateLocalProperties(long id, long filter, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_parse_property_declaration", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParsePropertyDeclaration(string name, string value, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_parse_property_declaration_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParsePropertyDeclarationId(int id, [MarshalAs(UnmanagedType.U1)] bool shorthand,
        string value, nuint destination);
}
