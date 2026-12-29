using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_parse_rml_xml", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParseRmlXml(nuint handle, string source, string cdataTags, string innerXmlAttributes,
        nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_parse_rml_document_header", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParseRmlDocumentHeader(nuint handle, string source, nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_register_xml_cdata_tag", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterXmlCDataTag(string tag);
}
