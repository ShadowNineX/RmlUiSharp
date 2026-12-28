using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_model_access_variable", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ModelAccessVariable(long id, string root, RmlDataVariable.Operation operation,
        nuint transfer, nuint read, nuint write);
}
