using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_element_font_metrics")]
    internal static partial long ElementFontMetrics(long id, out Callbacks.FontMetrics metrics);

    [LibraryImport(Library, EntryPoint = "rml_element_measure_text", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ElementMeasureText(long id, string text, uint previousCharacter, out int width);

    [LibraryImport(Library, EntryPoint = "rml_element_window_bounds")]
    internal static partial long ElementWindowBounds(long id, int area, out RmlBounds bounds);

    [LibraryImport(Library, EntryPoint = "rml_element_scissor_region")]
    internal static partial long ElementScissorRegion(long id, [MarshalAs(UnmanagedType.U1)] bool forceClipSelf, out RmlClip region);

    [LibraryImport(Library, EntryPoint = "rml_format_element_layout")]
    internal static partial long FormatElementLayout(long id, float width, float height);

    [LibraryImport(Library, EntryPoint = "rml_build_element_box")]
    internal static partial long BuildElementBox(long id, float width, float height, [MarshalAs(UnmanagedType.U1)] bool inline, out RmlBox box);

    [LibraryImport(Library, EntryPoint = "rml_position_element_in_parent")]
    internal static partial long PositionElementInParent(long id, float x, float y, RmlPositionAnchor anchor);
}
