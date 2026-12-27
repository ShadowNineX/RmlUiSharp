using System.Numerics;

namespace RmlUiSharp;

/// <summary>Severity of a native RmlUi diagnostic.</summary>
public enum RmlLogType
{
    /// <summary>An unconditional message.</summary>
    Always,
    /// <summary>An operation failed.</summary>
    Error,
    /// <summary>An assertion failed.</summary>
    Assert,
    /// <summary>An operation recovered from a problem.</summary>
    Warning,
    /// <summary>Diagnostic information.</summary>
    Info,
    /// <summary>Debug information.</summary>
    Debug
}

/// <summary>Hooks for the host clock, localization, logging, clipboard, cursor and on-screen keyboard.</summary>
/// <remarks>Callbacks are synchronous on the UI thread. Avoid re-entering the session.</remarks>
public interface IRmlSystemInterface
{
    /// <summary>Returns monotonic elapsed seconds, or null to use the native clock.</summary>
    double? GetElapsedTime() => null;

    /// <summary>Returns translated text and a replacement count, or null to keep the original.</summary>
    (string Text, int Count)? TranslateString(string input) => null;

    /// <summary>Resolves an asset path relative to a document or stylesheet, or returns null for native resolution.</summary>
    string? JoinPath(string documentPath, string path) => null;

    /// <summary>Receives a diagnostic. Return false to request a debugger break or null for native logging.</summary>
    bool? LogMessage(RmlLogType type, string message) => null;

    /// <summary>Requests a named mouse cursor.</summary>
    void SetMouseCursor(string name) { }

    /// <summary>Receives copied text. The default in-process clipboard also retains the value.</summary>
    void SetClipboardText(string text) { }

    /// <summary>Returns clipboard text, or null for the default in-process clipboard.</summary>
    string? GetClipboardText() => null;

    /// <summary>Requests an on-screen keyboard for a caret in window coordinates.</summary>
    void ActivateKeyboard(Vector2 caret, float lineHeight) { }

    /// <summary>Requests that the on-screen keyboard close.</summary>
    void DeactivateKeyboard() { }
}
