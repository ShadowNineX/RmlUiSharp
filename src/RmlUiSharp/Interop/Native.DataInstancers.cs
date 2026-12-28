using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_register_data_binding", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterDataBinding(string type, ulong registration, nuint create, nuint release, nuint view, nuint controller);

    [LibraryImport(Library, EntryPoint = "rml_register_structural_data_view", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterStructuralDataView(string type, ulong registration, nuint create, nuint release, nuint view);
}
