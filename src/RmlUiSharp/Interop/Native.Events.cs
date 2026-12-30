using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_listen_with_elements", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ListenWithElements(long id, string owner, string kind, ulong token,
        [MarshalAs(UnmanagedType.U1)] bool capture);

    [LibraryImport(Library, EntryPoint = "rml_event_element_document", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long EventElementDocument(string name, long id);

    [LibraryImport(Library, EntryPoint = "rml_event_element_attachment")]
    internal static partial long EventElementAttachment(long id);

    [LibraryImport(Library, EntryPoint = "rml_default_scroll", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DefaultScroll(string name, int behavior, float speed);

    [LibraryImport(Library, EntryPoint = "rml_scroll_into_view")]
    internal static partial long ScrollIntoView(long id, int vertical, int horizontal, int behavior, int parentage);

    [LibraryImport(Library, EntryPoint = "rml_scroll_to")]
    internal static partial long ScrollTo(long id, float x, float y, int behavior);

    [LibraryImport(Library, EntryPoint = "rml_unfocus_document", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long UnfocusDocument(string name, long id);

    [LibraryImport(Library, EntryPoint = "rml_dispatch_parameters_with_flags", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DispatchParametersWithFlags(long id, string kind, nuint source,
        [MarshalAs(UnmanagedType.U1)] bool interruptible, [MarshalAs(UnmanagedType.U1)] bool bubbles);

    [LibraryImport(Library, EntryPoint = "rml_dispatch_parameters_by_id")]
    internal static partial long DispatchParametersById(long id, int eventId, nuint source);

    [LibraryImport(Library, EntryPoint = "rml_dispatch_parameters", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DispatchParameters(long id, string kind, nuint source);
}
