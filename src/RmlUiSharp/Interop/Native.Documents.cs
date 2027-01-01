using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static unsafe partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_document_count", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DocumentCount(string name);

    [LibraryImport(Library, EntryPoint = "rml_document_by_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DocumentById(string name, string id);

    [LibraryImport(Library, EntryPoint = "rml_document_at", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DocumentAt(string name, int index);

    [LibraryImport(Library, EntryPoint = "rml_unload_all", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long UnloadAll(string name);

    [LibraryImport(Library, EntryPoint = "rml_documents_base_tag", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DocumentsBaseTag(string name);

    [LibraryImport(Library, EntryPoint = "rml_set_documents_base_tag", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetDocumentsBaseTag(string name, string tag);

    [LibraryImport(Library, EntryPoint = "rml_register_document_root_tag", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterDocumentRootTag(string tag);

    [LibraryImport(Library, EntryPoint = "rml_source_url")]
    internal static partial long SourceUrl(long id);

    [LibraryImport(Library, EntryPoint = "rml_is_modal")]
    internal static partial long IsModal(long id);

    [LibraryImport(Library, EntryPoint = "rml_pull_to_front")]
    internal static partial long PullToFront(long id);

    [LibraryImport(Library, EntryPoint = "rml_push_to_back")]
    internal static partial long PushToBack(long id);

    [LibraryImport(Library, EntryPoint = "rml_update_document")]
    internal static partial long UpdateDocument(long id);

    [LibraryImport(Library, EntryPoint = "rml_find_next_tab_element")]
    internal static partial long FindNextTabElement(long id, long current, [MarshalAs(UnmanagedType.U1)] bool forward, [MarshalAs(UnmanagedType.U1)] bool wrap);

    [LibraryImport(Library, EntryPoint = "rml_register_document_script_loader")]
    internal static partial long RegisterDocumentScriptLoader(nuint loader);

    [LibraryImport(Library, EntryPoint = "rml_load_inline_script", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadInlineScript(long id, string content, string path, int line);

    [LibraryImport(Library, EntryPoint = "rml_load_external_script", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadExternalScript(long id, string path);

    [LibraryImport(Library, EntryPoint = "rml_process_parsed_document_header", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ProcessParsedDocumentHeader(long id, string source, string title, nuint resources, nuint read);

    [LibraryImport(Library, EntryPoint = "rml_process_document_header", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ProcessDocumentHeader(long id, string source, string title, nuint resources, nuint read);
}
