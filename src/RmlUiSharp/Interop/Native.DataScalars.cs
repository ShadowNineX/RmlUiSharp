using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_register_scalar")]
    internal static partial long ModelRegisterScalar(long id, long token, int kind, nuint read, nuint write);

    [LibraryImport(Library, EntryPoint = "rml_model_bind_scalar", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindScalar(long id, string name, long definition, long token, [MarshalAs(UnmanagedType.U1)] bool writable);

    [LibraryImport(Library, EntryPoint = "rml_model_bind_typed_func", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelBindTypedFunc(long id, string name, long token, int kind, nuint read, nuint write,
        [MarshalAs(UnmanagedType.U1)] bool writable);
}
