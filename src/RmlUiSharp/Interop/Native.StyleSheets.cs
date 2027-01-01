using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct SpriteInfo
    {
        public RmlBounds Rectangle;
        public float DisplayScale;
    }

    [LibraryImport(Library, EntryPoint = "rml_load_style_sheet_memory", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadStyleSheetMemory(ReadOnlySpan<byte> data, nuint len, string source, int line);

    [LibraryImport(Library, EntryPoint = "rml_keyframes", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long Keyframes(int kind, long id, string name, out PropertyIds ids, out int blockCount);

    [LibraryImport(Library, EntryPoint = "rml_keyframe_at", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long KeyframeAt(int kind, long id, string name, int index, nuint destination, out float time);

    [LibraryImport(Library, EntryPoint = "rml_named_decorator", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long NamedDecorator(int kind, long id, string name, nuint destination, out PropertyIds ids);

    [LibraryImport(Library, EntryPoint = "rml_sheet_sprite", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SheetSprite(int kind, long id, string name, out SpriteInfo info, out int line);

    [LibraryImport(Library, EntryPoint = "rml_load_style_sheet", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadStyleSheet(string path);

    [LibraryImport(Library, EntryPoint = "rml_load_style_sheet_stream", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadStyleSheetStream(nuint handle, string source, int line);

    [LibraryImport(Library, EntryPoint = "rml_load_style_sheet_text", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadStyleSheetText(string text, string source, int line);

    [LibraryImport(Library, EntryPoint = "rml_clear_style_sheet_cache")]
    internal static partial long ClearStyleSheetCache();

    [LibraryImport(Library, EntryPoint = "rml_clear_template_cache")]
    internal static partial long ClearTemplateCache();

    [LibraryImport(Library, EntryPoint = "rml_release_style_sheet_container")]
    internal static partial long ReleaseStyleSheetContainer(long handle);

    [LibraryImport(Library, EntryPoint = "rml_combine_sheet_containers")]
    internal static partial long CombineSheetContainers(long first, long second);

    [LibraryImport(Library, EntryPoint = "rml_merge_sheet_container")]
    internal static partial long MergeSheetContainer(long first, long second);

    [LibraryImport(Library, EntryPoint = "rml_update_compiled_style_sheet", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long UpdateCompiledStyleSheet(long handle, string context);

    [LibraryImport(Library, EntryPoint = "rml_document_style_sheet_container")]
    internal static partial long DocumentStyleSheetContainer(long id);

    [LibraryImport(Library, EntryPoint = "rml_media_query_block_count")]
    internal static partial long MediaQueryBlockCount(long id, [MarshalAs(UnmanagedType.U1)] bool documentOwned,
        out int compiled);

    [LibraryImport(Library, EntryPoint = "rml_media_query_block")]
    internal static partial long MediaQueryBlock(long id, [MarshalAs(UnmanagedType.U1)] bool documentOwned,
        int index, nuint destination, out int active, out int negated);

    [LibraryImport(Library, EntryPoint = "rml_media_style_sheet_block")]
    internal static partial long MediaStyleSheetBlock(long id, [MarshalAs(UnmanagedType.U1)] bool documentOwned,
        int index, nuint destination, out int active, out int negated);

    [LibraryImport(Library, EntryPoint = "rml_open_media_block_style_sheet")]
    internal static partial long OpenMediaBlockStyleSheet(long id, [MarshalAs(UnmanagedType.U1)] bool documentOwned,
        int index);

    [LibraryImport(Library, EntryPoint = "rml_set_document_style_sheet_container")]
    internal static partial long SetDocumentStyleSheetContainer(long id, long handle);

    [LibraryImport(Library, EntryPoint = "rml_has_style_sheet")]
    internal static partial long HasStyleSheet(int kind, long id);

    [LibraryImport(Library, EntryPoint = "rml_sprite_source", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SpriteSource(int kind, long id, string name, [MarshalAs(UnmanagedType.U1)] bool definition);

    [LibraryImport(Library, EntryPoint = "rml_sheet_properties")]
    internal static partial long SheetProperties(int kind, long id, long element, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_copy_sheet_element_declarations")]
    internal static partial long CopySheetElementDeclarations(int kind, long id, long element, long dictionary);

    [LibraryImport(Library, EntryPoint = "rml_combine_style_sheets")]
    internal static partial long CombineStyleSheets(int kind, long id, int otherKind, long otherId);

    [LibraryImport(Library, EntryPoint = "rml_merge_style_sheet")]
    internal static partial long MergeStyleSheet(long owned, int otherKind, long otherId);

    [LibraryImport(Library, EntryPoint = "rml_build_node_index")]
    internal static partial long BuildNodeIndex(long owned);

    [LibraryImport(Library, EntryPoint = "rml_release_style_sheet")]
    internal static partial long ReleaseStyleSheet(long owned);
}
