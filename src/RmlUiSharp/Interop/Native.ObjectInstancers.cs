using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_register_context_instancer")]
    internal static partial long RegisterContextInstancer(nuint create, nuint release);

    [LibraryImport(Library, EntryPoint = "rml_register_event_instancer")]
    internal static partial long RegisterEventInstancer(nuint create, nuint release);
}
