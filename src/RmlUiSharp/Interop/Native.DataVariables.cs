using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_snapshot_data_variable_kinds")]
    internal static partial long SnapshotDataVariableKinds(long id, nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_snapshot_named_data_variable_kinds", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SnapshotNamedDataVariableKinds(string contextName, string modelName, nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_read_named_data_variable", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ReadNamedDataVariable(string contextName, string modelName, string root,
        nuint transfer, nuint read, nuint write);

    [LibraryImport(Library, EntryPoint = "rml_model_access_variable", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelAccessVariable(long id, string root, RmlDataVariable.Operation operation,
        nuint transfer, nuint read, nuint write);
}
