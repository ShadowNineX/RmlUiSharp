using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static unsafe partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_create", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelCreate(string contextName, string name);
    [LibraryImport(Library, EntryPoint = "rml_model_create_allow_missing", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelCreateAllowMissing(string contextName, string name);
    [LibraryImport(Library, EntryPoint = "rml_register_data_model_registry")]
    internal static partial long RegisterDataModelRegistry(long id);
    [LibraryImport(Library, EntryPoint = "rml_model_create_with_registry", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelCreateWithRegistry(string contextName, string name, long registryId,
        [MarshalAs(UnmanagedType.U1)] bool allowMissingVariables);
    [LibraryImport(Library, EntryPoint = "rml_snapshot_data_model_names", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SnapshotDataModelNames(string contextName, nuint destination, nuint visitor);
    [LibraryImport(Library, EntryPoint = "rml_model_remove")]
    internal static partial long ModelRemove(long id);
    [LibraryImport(Library, EntryPoint = "rml_remove_named_data_model", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RemoveNamedDataModel(string contextName, string name);
    [LibraryImport(Library, EntryPoint = "rml_model_bind", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBind(long id, string name, int kind, string text, double number, [MarshalAs(UnmanagedType.U1)] bool boolean);
    [LibraryImport(Library, EntryPoint = "rml_model_bind_int_constant", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindIntConstant(long id, string name, int value);
    [LibraryImport(Library, EntryPoint = "rml_model_bind_map", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindMap(long id, string name, nuint source, [MarshalAs(UnmanagedType.U1)] bool writable);
    [LibraryImport(Library, EntryPoint = "rml_model_replace_map", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelReplaceMap(long id, string name, nuint source);
    [LibraryImport(Library, EntryPoint = "rml_model_bind_map_rows", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindMapRows(long id, string name, nuint source, nuint read, [MarshalAs(UnmanagedType.U1)] bool writable);
    [LibraryImport(Library, EntryPoint = "rml_model_replace_map_rows", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelReplaceMapRows(long id, string name, nuint source, nuint read);
    [LibraryImport(Library, EntryPoint = "rml_model_register_list_map_definition", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelRegisterListMapDefinition(long id, string name, nuint source, nuint read);
    [LibraryImport(Library, EntryPoint = "rml_model_bind_list_map", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindListMap(long id, string name, string definition, nuint source, nuint read);
    [LibraryImport(Library, EntryPoint = "rml_model_replace_list_map", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelReplaceListMap(long id, string name, nuint source, nuint read);
    [LibraryImport(Library, EntryPoint = "rml_model_set", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelSet(long id, string name, int kind, string text, double number, [MarshalAs(UnmanagedType.U1)] bool boolean);
    [LibraryImport(Library, EntryPoint = "rml_model_text", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelText(long id, string name);
    [LibraryImport(Library, EntryPoint = "rml_model_number", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelNumber(long id, string name, out double value);
    [LibraryImport(Library, EntryPoint = "rml_model_bool", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBool(long id, string name);
    [LibraryImport(Library, EntryPoint = "rml_model_dirty", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelDirty(long id, string name);
    [LibraryImport(Library, EntryPoint = "rml_model_dirty_all")]
    internal static partial long ModelDirtyAll(long id);
}
