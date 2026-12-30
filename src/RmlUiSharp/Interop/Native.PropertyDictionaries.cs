using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_create")]
    internal static partial long PropertyDictionaryCreate();

    [InlineArray(255)]
    internal struct LocalShorthandIds
    {
        private byte _first;
    }

    [LibraryImport(Library, EntryPoint = "rml_local_property_dictionary_create", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LocalPropertyDictionaryCreate(int kind, string name);
    [LibraryImport(Library, EntryPoint = "rml_local_property_dictionary_snapshot")]
    internal static partial long LocalPropertyDictionarySnapshot(long id, nuint properties, nuint custom, nuint shorthands,
        out PropertyIds ids, out LocalShorthandIds shorthandIds);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_release")]
    internal static partial long PropertyDictionaryRelease(long id);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_count")]
    internal static partial long PropertyDictionaryCount(long id);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_empty")]
    internal static partial long PropertyDictionaryEmpty(long id);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_prepare_parse", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long PropertyDictionaryPrepareParse(long id, string name, string value);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_prepare_parse_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long PropertyDictionaryPrepareParseId(long id, int key, [MarshalAs(UnmanagedType.U1)] bool shorthand, string value);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_set_defaults")]
    internal static partial long PropertyDictionarySetDefaults(long id);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_replace")]
    internal static partial long PropertyDictionaryReplace(long target, long source);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_set")]
    internal static partial long PropertyDictionarySet(long id, long property);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_retain_property")]
    internal static partial long PropertyDictionaryRetainProperty(long id, int property, nuint destination);
    [LibraryImport(Library, EntryPoint = "rml_element_apply_property_dictionary")]
    internal static partial long ElementApplyPropertyDictionary(long id, long dictionary);
    [LibraryImport(Library, EntryPoint = "rml_element_replace_inline_style_dictionary")]
    internal static partial long ElementReplaceInlineStyleDictionary(long id, long dictionary);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_read", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long PropertyDictionaryRead(long id, string name, nuint destination);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_remove", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long PropertyDictionaryRemove(long id, string name);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_copy", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long PropertyDictionaryCopy(long target, long source, string name);
    [LibraryImport(Library, EntryPoint = "rml_local_property_dictionary_read_id")]
    internal static partial long LocalPropertyDictionaryReadId(long dictionary, int id,
        [MarshalAs(UnmanagedType.U1)] bool shorthand, nuint destination);
    [LibraryImport(Library, EntryPoint = "rml_local_property_dictionary_remove_id")]
    internal static partial long LocalPropertyDictionaryRemoveId(long dictionary, int id,
        [MarshalAs(UnmanagedType.U1)] bool shorthand);
    [LibraryImport(Library, EntryPoint = "rml_local_property_dictionary_copy_id")]
    internal static partial long LocalPropertyDictionaryCopyId(long target, long source, int id,
        [MarshalAs(UnmanagedType.U1)] bool shorthand);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_snapshot")]
    internal static partial long PropertyDictionarySnapshot(long id, nuint destination);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_format")]
    internal static partial long PropertyDictionaryFormat(long id, [MarshalAs(UnmanagedType.U1)] bool includeNames, byte delimiter);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_import")]
    internal static partial long PropertyDictionaryImport(long target, long source, int specificity);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_merge")]
    internal static partial long PropertyDictionaryMerge(long target, long source, int offset);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_clear")]
    internal static partial long PropertyDictionaryClear(long id);
    [LibraryImport(Library, EntryPoint = "rml_property_dictionary_source", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long PropertyDictionarySource(long id, string path, int line, string rule);
}
