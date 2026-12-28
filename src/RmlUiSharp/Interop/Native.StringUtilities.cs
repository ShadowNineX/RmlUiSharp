using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_transform_entities")]
    internal static partial long TransformEntities(ReadOnlySpan<byte> text, nuint length, byte decode);

    [LibraryImport(Library, EntryPoint = "rml_expand_string")]
    internal static partial long ExpandString(ReadOnlySpan<byte> text, nuint length, byte delimiter, byte quote,
        byte unquote, byte ignoreRepeatedDelimiters, nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_convert_utf8_offset")]
    internal static partial long ConvertUtf8Offset(ReadOnlySpan<byte> text, nuint length, int offset, byte scalarToByte);
}
