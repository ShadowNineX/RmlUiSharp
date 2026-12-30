using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_set_text_input_handler")]
    internal static partial long SetTextInputHandler(int binding);

    [LibraryImport(Library, EntryPoint = "rml_context_text_input_binding", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ContextTextInputBinding(string name);

    [LibraryImport(Library, EntryPoint = "rml_text_input_character", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long TextInputCharacter(string name, int scalar);

    [LibraryImport(Library, EntryPoint = "rml_text_input_ascii", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long TextInputAscii(string name, byte ascii);

    [LibraryImport(Library, EntryPoint = "rml_input_bounds")]
    internal static partial long InputBounds(long id, out float x, out float y, out float width, out float height);

    [LibraryImport(Library, EntryPoint = "rml_input_selection")]
    internal static partial long InputSelection(long id, out int start, out int end);

    [LibraryImport(Library, EntryPoint = "rml_input_set_selection")]
    internal static partial long InputSetSelection(long id, int start, int end);

    [LibraryImport(Library, EntryPoint = "rml_input_set_cursor")]
    internal static partial long InputSetCursor(long id, int position);

    [LibraryImport(Library, EntryPoint = "rml_input_set_text", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InputSetText(long id, string text, int start, int end);

    [LibraryImport(Library, EntryPoint = "rml_input_set_composition")]
    internal static partial long InputSetComposition(long id, int start, int end);

    [LibraryImport(Library, EntryPoint = "rml_input_commit_composition", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InputCommitComposition(long id, string text);
}
