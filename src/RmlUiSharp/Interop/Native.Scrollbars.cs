using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    internal enum ScrollbarActionKind { Enable, Disable, Position, Format, Properties, Arrows }

    [LibraryImport(Library, EntryPoint = "rml_scrollbar_action")]
    internal static partial long ScrollbarAction(long id, ScrollbarActionKind action, RmlScrollbarOrientation axis = default, float width = 0);

    [LibraryImport(Library, EntryPoint = "rml_scrollbar_snapshot")]
    internal static partial long ScrollbarSnapshot(long id, RmlScrollbarOrientation axis,
        [MarshalAs(UnmanagedType.U1)] bool includeBounds, out RmlBounds bounds, out float size);
}
