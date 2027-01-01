using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_publish_data_tree", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelPublishDataTree(long id, string name, nuint source, nuint read,
        [MarshalAs(UnmanagedType.U1)] bool replace);

    [LibraryImport(Library, EntryPoint = "rml_model_bind_writable_data_tree", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindWritableDataTree(long id, string name, nuint source, nuint read);

    [LibraryImport(Library, EntryPoint = "rml_model_publish_live_data_tree", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelPublishLiveDataTree(long id, string name, nuint source, nuint read,
        nuint readScalar, nuint writeScalar, [MarshalAs(UnmanagedType.U1)] bool replace);
}
