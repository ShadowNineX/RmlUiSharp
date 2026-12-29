using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_register_plugin")]
    internal static partial long RegisterPlugin(long token, int events, [MarshalAs(UnmanagedType.U1)] bool trackElementIdentity);

    [LibraryImport(Library, EntryPoint = "rml_unregister_plugin")]
    internal static partial long UnregisterPlugin(long token);
}
