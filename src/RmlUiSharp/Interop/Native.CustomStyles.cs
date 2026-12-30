using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct StyleParserDescriptor(nint Name, nint Parameters);

    [LibraryImport(Library, EntryPoint = "rml_register_style_parser", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterStyleParser(string name, long token, nuint callback);

    [LibraryImport(Library, EntryPoint = "rml_has_property_parser", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long HasPropertyParser(string name);

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct StyleParserParameter(nint Name, int Value);

    [LibraryImport(Library, EntryPoint = "rml_parse_style_value", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParseStyleValue(string name, string value, nuint arguments, nuint count, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_register_style_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterStyleProperty(string name, string value, string parser, string parameters,
        [MarshalAs(UnmanagedType.U1)] bool inherited, [MarshalAs(UnmanagedType.U1)] bool layout, RmlRelativeTarget relative);

    [LibraryImport(Library, EntryPoint = "rml_register_style_property_with_parsers", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterStylePropertyWithParsers(string name, string value, nuint parsers, nuint count,
        [MarshalAs(UnmanagedType.U1)] bool inherited, [MarshalAs(UnmanagedType.U1)] bool layout, RmlRelativeTarget relative);

    [LibraryImport(Library, EntryPoint = "rml_add_style_property_parser", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long AddStylePropertyParser(int id, string parser, string parameters);

    [LibraryImport(Library, EntryPoint = "rml_set_style_property_relative_target")]
    internal static partial long SetStylePropertyRelativeTarget(int id, RmlRelativeTarget target);

    [LibraryImport(Library, EntryPoint = "rml_register_style_shorthand", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterStyleShorthand(string name, string properties, RmlShorthandType type);

    [LibraryImport(Library, EntryPoint = "rml_create_local_specification", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long CreateLocalSpecification(string name);

    [LibraryImport(Library, EntryPoint = "rml_register_local_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterLocalProperty(string specification, string name, string value, nuint parsers, nuint count,
        [MarshalAs(UnmanagedType.U1)] bool inherited, [MarshalAs(UnmanagedType.U1)] bool layout, RmlRelativeTarget relative);

    [LibraryImport(Library, EntryPoint = "rml_register_local_shorthand", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterLocalShorthand(string specification, string name, string properties, RmlShorthandType type);

    [LibraryImport(Library, EntryPoint = "rml_register_local_property_with_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterLocalPropertyWithId(string specification, string name, string value, nuint parsers, nuint count,
        [MarshalAs(UnmanagedType.U1)] bool inherited, [MarshalAs(UnmanagedType.U1)] bool layout, RmlRelativeTarget relative, int id);

    [LibraryImport(Library, EntryPoint = "rml_register_local_shorthand_with_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterLocalShorthandWithId(string specification, string name, string properties,
        RmlShorthandType type, int id);

    [LibraryImport(Library, EntryPoint = "rml_add_local_property_parser", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long AddLocalPropertyParser(string specification, int id, string parser, string parameters);

    [LibraryImport(Library, EntryPoint = "rml_set_local_property_relative_target", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetLocalPropertyRelativeTarget(string specification, int id, RmlRelativeTarget target);
}
