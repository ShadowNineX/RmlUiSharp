using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_parse_resource_url", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParseResourceUrl(string value, nuint destination, nuint parts, nuint parameter);
}
