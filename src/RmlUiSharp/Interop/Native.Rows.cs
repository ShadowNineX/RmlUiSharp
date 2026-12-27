using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_row_begin")]
    internal static partial long ModelRowBegin(long id, long token);

    [LibraryImport(Library, EntryPoint = "rml_model_row_member", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelRowMember(long id, long token, string name, int kind, long member, [MarshalAs(UnmanagedType.U1)] bool writable);

    [LibraryImport(Library, EntryPoint = "rml_model_row_bind", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelRowBind(long id, long token, string name);

    [LibraryImport(Library, EntryPoint = "rml_model_row_cancel")]
    internal static partial long ModelRowCancel(long id, long token);
}
