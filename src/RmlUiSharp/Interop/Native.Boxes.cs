using System.Numerics;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_box_count")]
    internal static partial long BoxCount(long id);

    [LibraryImport(Library, EntryPoint = "rml_element_box")]
    internal static partial long ElementBox(long id, int index, out RmlBox box, out Vector2 offset);

    [LibraryImport(Library, EntryPoint = "rml_element_render_box")]
    internal static partial long ElementRenderBox(long id, RmlBoxArea area, int index, out RmlRenderBox box);

    [LibraryImport(Library, EntryPoint = "rml_set_element_box")]
    internal static partial long SetElementBox(long id, in RmlBox box, [MarshalAs(UnmanagedType.U1)] bool append, float x, float y);

    [LibraryImport(Library, EntryPoint = "rml_clip_area")]
    internal static partial long ClipArea(long id);

    [LibraryImport(Library, EntryPoint = "rml_set_clip_area")]
    internal static partial long SetClipArea(long id, RmlBoxArea area);

    [LibraryImport(Library, EntryPoint = "rml_set_overflow_rectangle")]
    internal static partial long SetOverflowRectangle(long id, float width, float height, [MarshalAs(UnmanagedType.U1)] bool clamp);

    [LibraryImport(Library, EntryPoint = "rml_set_element_offset")]
    internal static partial long SetElementOffset(long id, float x, float y, long parent, [MarshalAs(UnmanagedType.U1)] bool fixedPosition);

    [LibraryImport(Library, EntryPoint = "rml_element_offset")]
    internal static partial long ElementOffset(long id, RmlBoxArea area, [MarshalAs(UnmanagedType.U1)] bool absolute, out Vector2 offset);

    [LibraryImport(Library, EntryPoint = "rml_font_face_handle")]
    internal static partial long FontFaceHandle(long id, out nuint handle);
}
