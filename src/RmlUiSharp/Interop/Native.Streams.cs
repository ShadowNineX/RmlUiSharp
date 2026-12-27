using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static unsafe partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_load_document_stream", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadDocumentStream(string name, nuint handle, string source);

    [LibraryImport(Library, EntryPoint = "rml_load_font_stream", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LoadFontStream(nuint handle, string family, int style, int weight, [MarshalAs(UnmanagedType.U1)] bool fallback, int index);
}
