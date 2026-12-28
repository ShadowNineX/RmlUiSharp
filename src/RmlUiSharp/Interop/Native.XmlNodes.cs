using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_register_xml_node_handler", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterXmlNodeHandler(string tag, nuint token, nuint visitor);
}
