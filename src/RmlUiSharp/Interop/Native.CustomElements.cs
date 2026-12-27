using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_has_element_instancer", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long HasElementInstancer(string tag);

    [LibraryImport(Library, EntryPoint = "rml_register_element_instancer", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterElementInstancer(string tag, long token, nuint create, nuint release,
        nuint notify, nuint intrinsic, nuint defaultAction, nuint render);
}
