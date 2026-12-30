namespace RmlUiSharp;

/// <summary>A trusted script requested by an RML document.</summary>
/// <param name="ContextName">The owning context name, or null for a native parse without an attached context.</param>
/// <param name="DocumentSourceUrl">The document's source URL, which may be empty for a programmatically created document.</param>
/// <param name="SourcePath">The inline source location or the external path passed to the native script loader.</param>
/// <param name="SourceLine">The native inline source line, or zero for an external script.</param>
/// <param name="Content">The inline script text, or null for an external script.</param>
public readonly record struct RmlDocumentScript(string? ContextName, string DocumentSourceUrl, string SourcePath,
    int SourceLine, string? Content)
{
    /// <summary>Whether this request contains inline source text.</summary>
    public bool IsInline => Content is not null;
}
