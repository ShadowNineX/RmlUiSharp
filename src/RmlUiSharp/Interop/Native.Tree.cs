using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_create_element", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long CreateElement(long doc, string tag);

    [LibraryImport(Library, EntryPoint = "rml_create_text_node", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long CreateTextNode(long doc, string text);

    [LibraryImport(Library, EntryPoint = "rml_clone_element")]
    internal static partial long CloneElement(long id);

    [LibraryImport(Library, EntryPoint = "rml_import_element")]
    internal static partial long ImportElement(long destination, long source);

    [LibraryImport(Library, EntryPoint = "rml_append_child")]
    internal static partial long AppendChild(long parent, long child, [MarshalAs(UnmanagedType.U1)] bool dom);

    [LibraryImport(Library, EntryPoint = "rml_insert_before")]
    internal static partial long InsertBefore(long parent, long child, long adjacent);

    [LibraryImport(Library, EntryPoint = "rml_replace_child")]
    internal static partial long ReplaceChild(long parent, long inserted, long replaced);

    [LibraryImport(Library, EntryPoint = "rml_remove_child")]
    internal static partial long RemoveChild(long parent, long child);

    [LibraryImport(Library, EntryPoint = "rml_is_detached")]
    internal static partial long IsDetached(long id);

    [LibraryImport(Library, EntryPoint = "rml_release_detached")]
    internal static partial long ReleaseDetached(long id);

    [LibraryImport(Library, EntryPoint = "rml_get_text")]
    internal static partial long GetText(long id);
}
