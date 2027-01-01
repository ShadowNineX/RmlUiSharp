using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_bind_dynamic_data_tree", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindDynamicDataTree(long id, string name, RmlDataVariableKind kind, long token, nuint access);
}
