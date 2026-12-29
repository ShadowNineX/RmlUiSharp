using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlUi
{
    /// <summary>Reports a failed assertion through the active RmlUi system interface.</summary>
    /// <param name="message">Literal assertion text.</param>
    /// <param name="fileName">Source file name.</param>
    /// <param name="lineNumber">Source line number, printed even when negative.</param>
    /// <returns>True to continue execution or false if the logger requests a debugger break.</returns>
    /// <remarks>
    /// RmlUi sends <see cref="RmlLogType.Assert"/> with the message, a newline and <c>fileName:lineNumber</c>.
    /// This method returns the decision without triggering a breakpoint. The default desktop Windows
    /// logger displays a modal dialog. Return a Boolean from <see cref="IRmlSystemInterface.LogMessage"/>
    /// to handle the assertion without invoking the native default. Callback exceptions propagate.
    /// </remarks>
    /// <exception cref="ArgumentException">The message or file name contains an embedded NUL or malformed UTF-16.</exception>
    public bool ReportAssertion(string message, string fileName, int lineNumber)
    {
        Guard();
        return Check(Native.ReportAssertion(Utf8Text(message), Utf8Text(fileName), lineNumber)) != 0;
    }

    /// <summary>Writes a diagnostic through the active RmlUi system interface.</summary>
    /// <param name="type">Severity of the diagnostic.</param>
    /// <param name="message">Literal message text.</param>
    /// <remarks>
    /// RmlUi retains up to 1,021 UTF-8 bytes of the message. Managed callbacks receive a replacement
    /// character if truncation splits a UTF-8 sequence. Exceptions from the callback propagate to the caller.
    /// The default Windows handler displays a modal dialog for <see cref="RmlLogType.Assert"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> is undefined.</exception>
    /// <exception cref="ArgumentException"><paramref name="message"/> contains an embedded NUL or malformed UTF-16.</exception>
    public void LogMessage(RmlLogType type, string message)
    {
        Guard();
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
        Check(Native.LogMessage(type, Utf8Text(message)));
    }

    /// <summary>Writes a parse error through the active RmlUi system interface.</summary>
    /// <param name="fileName">File name to include in the diagnostic.</param>
    /// <param name="lineNumber">Line number to print. A negative value omits the line number.</param>
    /// <param name="message">Literal error text.</param>
    /// <remarks>
    /// RmlUi uses error severity and retains up to 1,021 UTF-8 bytes, including the source prefix.
    /// Managed callbacks receive a replacement character if truncation splits a UTF-8 sequence.
    /// Exceptions from the callback propagate to the caller.
    /// </remarks>
    /// <exception cref="ArgumentException">A text argument contains an embedded NUL or malformed UTF-16.</exception>
    public void LogParseError(string fileName, int lineNumber, string message)
    {
        Guard();
        Check(Native.LogParseError(Utf8Text(fileName), lineNumber, Utf8Text(message)));
    }
}
