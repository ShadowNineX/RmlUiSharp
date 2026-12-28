using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_is_text_node")]
    internal static partial long IsTextNode(long id);

    [LibraryImport(Library, EntryPoint = "rml_get_text_node_text")]
    internal static partial long GetTextNodeText(long id);

    [LibraryImport(Library, EntryPoint = "rml_generate_text_line")]
    internal static partial long GenerateTextLine(long id, int offset, float maximumWidth, float rightSpacing, byte flags,
        nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_clear_text_lines")]
    internal static partial long ClearTextLines(long id);

    [LibraryImport(Library, EntryPoint = "rml_add_text_line", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long AddTextLine(long id, string text, float x, float y);

    [LibraryImport(Library, EntryPoint = "rml_suppress_text_auto_layout")]
    internal static partial long SuppressTextAutoLayout(long id);

    [LibraryImport(Library, EntryPoint = "rml_snapshot_text_lines")]
    internal static partial long SnapshotTextLines(long id, nuint destination, nuint visitor);
}
