using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static unsafe partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_control_int")]
    internal static partial long ControlInt(long id, int op, out int result);
    [LibraryImport(Library, EntryPoint = "rml_control_float")]
    internal static partial long ControlFloat(long id, int op, out float result);
    [LibraryImport(Library, EntryPoint = "rml_control_name")]
    internal static partial long ControlName(long id);
    [LibraryImport(Library, EntryPoint = "rml_control_selection")]
    internal static partial long ControlSelection(long id, out int start, out int end);
    [LibraryImport(Library, EntryPoint = "rml_control_option")]
    internal static partial long ControlOption(long id, int index);
    [LibraryImport(Library, EntryPoint = "rml_control_add_option", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ControlAddOption(long id, string rml, string value, int before, [MarshalAs(UnmanagedType.U1)] bool selectable, out int result);
    [LibraryImport(Library, EntryPoint = "rml_control_add_option_element")]
    internal static partial long ControlAddOptionElement(long id, long element, int before, out int result);
    [LibraryImport(Library, EntryPoint = "rml_control_set_tab_element")]
    internal static partial long ControlSetTabElement(long id, int index, long element, [MarshalAs(UnmanagedType.U1)] bool panel);
    [LibraryImport(Library, EntryPoint = "rml_control_process_tab_click")]
    internal static partial long ControlProcessTabClick(long id, long target);
    [LibraryImport(Library, EntryPoint = "rml_control_set_float")]
    internal static partial long ControlSetFloat(long id, int op, float value);
    [LibraryImport(Library, EntryPoint = "rml_snapshot_form_submission", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SnapshotFormSubmission(long id, string name, string value, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_control_set", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ControlSet(long id, int op, int a, int b, string text, string extra);
}
