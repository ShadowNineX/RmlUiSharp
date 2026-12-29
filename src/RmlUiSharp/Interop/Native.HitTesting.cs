using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_context_root_element", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ContextRootElement(string name);

    [LibraryImport(Library, EntryPoint = "rml_context_element", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ContextElement(string name, [MarshalAs(UnmanagedType.U1)] bool focus);

    [LibraryImport(Library, EntryPoint = "rml_element_at_point", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ElementAtPoint(string name, float x, float y, long ignore, long root);

    [LibraryImport(Library, EntryPoint = "rml_context_target", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ContextTarget(string name, [MarshalAs(UnmanagedType.U1)] bool focus, ref long handle);

    [LibraryImport(Library, EntryPoint = "rml_context_hit_test", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ContextHitTest(string name, float x, float y, long ignore, long root, ref long handle);

    [LibraryImport(Library, EntryPoint = "rml_element_document", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ElementDocument(string name, long id);
}
