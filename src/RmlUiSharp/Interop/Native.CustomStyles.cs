using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_register_style_parser", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterStyleParser(string name, long token, nuint callback);

    [LibraryImport(Library, EntryPoint = "rml_has_property_parser", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long HasPropertyParser(string name);

    [LibraryImport(Library, EntryPoint = "rml_register_style_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterStyleProperty(string name, string value, string parser, string parameters,
        [MarshalAs(UnmanagedType.U1)] bool inherited, [MarshalAs(UnmanagedType.U1)] bool layout, RmlRelativeTarget relative);

    [LibraryImport(Library, EntryPoint = "rml_register_style_shorthand", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterStyleShorthand(string name, string properties, RmlShorthandType type);
}
