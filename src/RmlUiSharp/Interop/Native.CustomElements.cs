using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_has_element_instancer", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long HasElementInstancer(string tag);

    [LibraryImport(Library, EntryPoint = "rml_register_element_instancer_with_hit_test", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterElementInstancerWithHitTest(string tag, long token, nuint create, nuint release,
        nuint notify, nuint intrinsic, nuint defaultAction, nuint render, nuint baseline, nuint hitTest);

    [LibraryImport(Library, EntryPoint = "rml_replace_element_instancer", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ReplaceElementInstancer(string tag, long token, nuint create, nuint release,
        nuint notify, nuint intrinsic, nuint defaultAction, nuint render, nuint baseline, nuint hitTest);

    [LibraryImport(Library, EntryPoint = "rml_element_script_object")]
    internal static partial long ElementScriptObject(long id);

    [LibraryImport(Library, EntryPoint = "rml_invalidate_custom_layout")]
    internal static partial long InvalidateCustomLayout(long id);
}
