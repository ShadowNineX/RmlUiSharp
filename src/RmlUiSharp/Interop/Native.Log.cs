using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_report_assertion", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ReportAssertion(string message, string fileName, int lineNumber);

    [LibraryImport(Library, EntryPoint = "rml_log_message", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LogMessage(RmlLogType type, string message);

    [LibraryImport(Library, EntryPoint = "rml_log_parse_error", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LogParseError(string fileName, int lineNumber, string message);
}
