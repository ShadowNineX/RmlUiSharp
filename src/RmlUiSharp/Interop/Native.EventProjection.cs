using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_project_event", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ProjectEvent(long target, long current, string type, RmlEventPhase phase,
        nuint source, nuint destination, nuint visitor);
}
