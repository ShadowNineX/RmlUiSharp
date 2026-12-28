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

    [LibraryImport(Library, EntryPoint = "rml_transform_string")]
    internal static partial long TransformString(Span<byte> text, nuint length, byte operation);

    [LibraryImport(Library, EntryPoint = "rml_compare_ascii_ignore_case")]
    internal static partial long CompareAsciiIgnoreCase(ReadOnlySpan<byte> first, nuint firstLength,
        ReadOnlySpan<byte> second, nuint secondLength);

    [LibraryImport(Library, EntryPoint = "rml_seek_utf8_boundary")]
    internal static partial long SeekUtf8Boundary(ReadOnlySpan<byte> text, nuint length, int offset, byte forward);
}
