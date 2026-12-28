using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_register_inline_event_instancer")]
    internal static partial long RegisterInlineEventInstancer(nuint create, nuint notify, nuint process);
}
