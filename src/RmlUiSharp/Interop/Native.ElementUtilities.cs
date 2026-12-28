using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_element_measure_text", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ElementMeasureText(long id, string text, uint previousCharacter, out int width);

    [LibraryImport(Library, EntryPoint = "rml_element_window_bounds")]
    internal static partial long ElementWindowBounds(long id, int area, out RmlBounds bounds);

    [LibraryImport(Library, EntryPoint = "rml_element_scissor_region")]
    internal static partial long ElementScissorRegion(long id, [MarshalAs(UnmanagedType.U1)] bool forceClipSelf, out RmlClip region);
}
