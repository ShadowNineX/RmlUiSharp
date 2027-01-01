using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_get_xml_node_handler", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long GetXmlNodeHandler(string tag, out nuint managedToken);

    [LibraryImport(Library, EntryPoint = "rml_unregister_xml_node_handler", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long UnregisterXmlNodeHandler(string tag, nuint token);

    [LibraryImport(Library, EntryPoint = "rml_replace_xml_node_handler", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ReplaceXmlNodeHandler(string tag, nuint expectedToken, nuint token, nuint visitor,
        nuint startVisitor, nuint elementStartVisitor, [MarshalAs(UnmanagedType.U1)] bool includeContext,
        string childHandler);

    [LibraryImport(Library, EntryPoint = "rml_register_xml_node_handler", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterXmlNodeHandler(string tag, nuint token, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_register_xml_node_handler_with_context", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterXmlNodeHandlerWithContext(string tag, nuint token, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_register_xml_node_handler_with_children", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterXmlNodeHandlerWithChildren(string tag, nuint token, nuint visitor,
        [MarshalAs(UnmanagedType.U1)] bool includeContext, string childHandler);

    [LibraryImport(Library, EntryPoint = "rml_register_xml_node_handler_with_child_selector", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterXmlNodeHandlerWithChildSelector(string tag, nuint token, nuint visitor,
        nuint startVisitor, [MarshalAs(UnmanagedType.U1)] bool includeContext, string childHandler);

    [LibraryImport(Library, EntryPoint = "rml_register_xml_node_handler_with_element_selector", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterXmlNodeHandlerWithElementSelector(string tag, nuint token, nuint visitor,
        nuint startVisitor, [MarshalAs(UnmanagedType.U1)] bool includeContext, string childHandler);
}
