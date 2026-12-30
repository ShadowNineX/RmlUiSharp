using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_tree_node")]
    internal static partial long ModelTreeNode(long id, long token, int type, long secondary, int kind,
        [MarshalAs(UnmanagedType.U1)] bool writable);

    [LibraryImport(Library, EntryPoint = "rml_model_tree_registered_scalar")]
    internal static partial long ModelTreeRegisteredScalar(long id, long token, long definition, nuint read, nuint write);

    [LibraryImport(Library, EntryPoint = "rml_model_tree_variant_scalar")]
    internal static partial long ModelTreeVariantScalar(long id, long token, nuint read, nuint write);

    [LibraryImport(Library, EntryPoint = "rml_model_tree_add", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelTreeAdd(long id, long parent, long child, string name);

    [LibraryImport(Library, EntryPoint = "rml_model_tree_bind", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelTreeBind(long id, long token, long definition, string name);

    [LibraryImport(Library, EntryPoint = "rml_model_tree_cancel")]
    internal static partial long ModelTreeCancel(long id);
}
