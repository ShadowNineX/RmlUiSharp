using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_snapshot_data_variable_kinds")]
    internal static partial long SnapshotDataVariableKinds(long id, nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_snapshot_named_data_variable_kinds", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SnapshotNamedDataVariableKinds(string contextName, string modelName, nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_named_data_variable_dirty", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long NamedDataVariableDirty(string contextName, string modelName, string root,
        [MarshalAs(UnmanagedType.U1)] bool mark);

    [LibraryImport(Library, EntryPoint = "rml_inspect_named_data_variable", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InspectNamedDataVariable(string contextName, string modelName, string root,
        RmlDataVariable.Operation operation, nuint transfer, nuint read, nuint write);

    [LibraryImport(Library, EntryPoint = "rml_write_named_data_variable", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long WriteNamedDataVariable(string contextName, string modelName, string root,
        nuint transfer, nuint read);

    [LibraryImport(Library, EntryPoint = "rml_materialize_named_lua_data_variable", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long MaterializeNamedLuaDataVariable(string contextName, string modelName, string root,
        nuint transfer, nuint read);

    [LibraryImport(Library, EntryPoint = "rml_register_lua_data_variable_path_materializer")]
    internal static partial long RegisterLuaDataVariablePathMaterializer(nuint materializer);

    [LibraryImport(Library, EntryPoint = "rml_register_lua_data_variable_writer")]
    internal static partial long RegisterLuaDataVariableWriter(nuint writer);

    [LibraryImport(Library, EntryPoint = "rml_register_lua_data_variable_inspector")]
    internal static partial long RegisterLuaDataVariableInspector(nuint inspector);

    [LibraryImport(Library, EntryPoint = "rml_register_lua_data_variable_path_writer")]
    internal static partial long RegisterLuaDataVariablePathWriter(nuint writer);

    [LibraryImport(Library, EntryPoint = "rml_model_access_variable", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelAccessVariable(long id, string root, RmlDataVariable.Operation operation,
        nuint transfer, nuint read, nuint write);
}
