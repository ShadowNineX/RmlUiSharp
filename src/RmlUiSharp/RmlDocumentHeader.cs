using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Describes a document title and the ordered resources in its RML header.</summary>
public sealed class RmlDocumentHeader
{
    /// <summary>Gets the document source URL used for relative template, stylesheet, and script links.</summary>
    public string SourceUrl { get; }
    /// <summary>Gets the title to set on the document.</summary>
    public string Title { get; }
    /// <summary>Gets the template paths in native merge order.</summary>
    public IReadOnlyList<string> TemplateResources { get; }
    /// <summary>Gets the inline and linked stylesheets in cascade order.</summary>
    public IReadOnlyList<RmlDocumentResource> StyleSheets { get; }
    /// <summary>Gets the inline and linked scripts in execution order.</summary>
    public IReadOnlyList<RmlDocumentResource> Scripts { get; }

    /// <summary>Creates a header and snapshots the resource sequences.</summary>
    /// <param name="sourceUrl">The document source URL.</param>
    /// <param name="title">The document title, which may be empty.</param>
    /// <param name="templateResources">Template paths relative to the document source, or absolute paths.</param>
    /// <param name="styleSheets">Inline or external RCSS resources.</param>
    /// <param name="scripts">Inline or external resources for the active document scripting plugin.</param>
    public RmlDocumentHeader(string sourceUrl, string title = "", IEnumerable<string>? templateResources = null,
        IEnumerable<RmlDocumentResource>? styleSheets = null, IEnumerable<RmlDocumentResource>? scripts = null)
    {
        SourceUrl = RmlContext.SourceUrl(sourceUrl);
        Title = RmlUi.Text(title);
        TemplateResources = Array.AsReadOnly(templateResources?.Select(path => RmlUi.Name(path)).ToArray() ?? []);
        StyleSheets = Snapshot(styleSheets);
        Scripts = Snapshot(scripts);
    }

    private static IReadOnlyList<RmlDocumentResource> Snapshot(IEnumerable<RmlDocumentResource>? resources) =>
        Array.AsReadOnly(resources?.Select(resource =>
        {
            ArgumentNullException.ThrowIfNull(resource);
            return resource;
        }).ToArray() ?? []);
}

/// <summary>A stylesheet or script resource in an RML document header.</summary>
public sealed class RmlDocumentResource
{
    /// <summary>Gets the inline content, or <see langword="null"/> for a linked resource.</summary>
    public string? Content { get; }
    /// <summary>Gets the link path or the inline source URL. A null inline source uses the document source.</summary>
    public string? Path { get; }
    /// <summary>Gets the one-based opening line of inline content, or zero for a linked resource.</summary>
    public int SourceLine { get; }
    /// <summary>Gets whether this resource contains inline RCSS or script text.</summary>
    public bool IsInline => Content is not null;

    private RmlDocumentResource(string? path, string? content, int sourceLine)
    {
        Path = path;
        Content = content;
        SourceLine = sourceLine;
    }

    /// <summary>Creates a link whose path is resolved from the document source URL.</summary>
    /// <param name="path">Relative or absolute resource path.</param>
    public static RmlDocumentResource External(string path) => new(RmlUi.Name(path), null, 0);

    /// <summary>Creates inline RCSS or script text with source information for diagnostics.</summary>
    /// <param name="content">The inline resource text.</param>
    /// <param name="sourceUrl">The source URL, or null to use the document source.</param>
    /// <param name="sourceLine">The one-based opening line.</param>
    public static RmlDocumentResource Inline(string content, string? sourceUrl = null, int sourceLine = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceLine);
        return new(sourceUrl is null ? null : RmlContext.SourceUrl(sourceUrl), RmlUi.Text(content), sourceLine);
    }
}

public sealed partial class RmlUi
{
    /// <summary>Reads the native semantic header of an RML document or a standalone head element.</summary>
    /// <param name="stream">A caller-owned, readable UTF-8 stream, read from its current position.</param>
    /// <param name="sourceUrl">A source URL for relative links and diagnostics. Overrides the stream's source when supplied.</param>
    /// <returns>An owned snapshot of the accumulated head sections, or <see langword="null"/> if no head was found.</returns>
    /// <remarks>
    /// RmlUi buffers the input and reads direct head children of the rml root, or a head root.
    /// Repeated heads accumulate resources in order and later titles replace earlier titles.
    /// Native title translation and stylesheet and script path resolution run during parsing.
    /// No document is created, linked files are not opened and scripts are not executed.
    /// Parsing ignores registered node handlers outside head and fails on a separately registered handler inside head.
    /// The input stream stays open. Managed callback exceptions propagate to the caller.
    /// </remarks>
    public RmlXmlDocumentHeaderSnapshot? ParseDocumentHeader(Stream stream, string? sourceUrl = null)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(stream);
        string source;
        nuint handle;
        using (EnterCallback())
        {
            source = RmlContext.StreamSourceUrl(stream, sourceUrl, "[RML header from stream]");
            handle = Streams.Open(stream, owned: false);
        }
        try { return Callbacks.ParseDocumentHeader(this, handle, source); }
        finally { Streams.Close(handle); }
    }
}

public sealed partial class RmlDocument
{
    /// <summary>Applies an RML header to this document through RmlUi's native header processor.</summary>
    /// <param name="header">The source, title, templates, stylesheets, and scripts to process.</param>
    /// <returns>This document.</returns>
    /// <remarks>
    /// Processing sets the source URL and title and hides the document.
    /// Call <see cref="Show(RmlModalFlag, RmlFocusFlag, RmlScrollFlag)"/> to display it again.
    /// If one or more stylesheets load, their cascade replaces the existing stylesheet.
    /// An installed scripting plugin handles scripts through the native document. Managed resource callback
    /// exceptions propagate to the caller. Native processing can already have applied part of the header.
    /// </remarks>
    public RmlDocument ProcessHeader(RmlDocumentHeader header)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(header);
        return ProcessHeaderCore(header, resolveLinks: true);
    }

    /// <summary>Applies an owned header snapshot captured from native RML parsing.</summary>
    /// <param name="header">A parser snapshot with a source URL and the accumulated header resources.</param>
    /// <returns>This document.</returns>
    /// <remarks>
    /// Linked stylesheets and scripts use the paths already resolved by the parser. Templates still use the
    /// native template resolver. Resolved links with an empty path are skipped.
    /// Capture after the closing head tag to replay the complete header. As with <see cref="ProcessHeader"/>,
    /// processing updates the source and title, runs scripts through the active plugin, and hides the document.
    /// </remarks>
    public RmlDocument ProcessParsedHeader(RmlXmlDocumentHeaderSnapshot header)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(header);
        RmlDocumentHeader prepared;
        using (Context.Ui.EnterCallback())
            prepared = new(header.SourceUrl, header.Title, header.TemplateResources,
                PrepareParsedResources(header.StyleSheets), PrepareParsedResources(header.Scripts));
        return ProcessHeaderCore(prepared, resolveLinks: false);
    }

    private static IEnumerable<RmlDocumentResource> PrepareParsedResources(IEnumerable<RmlXmlHeaderResource> resources)
    {
        foreach (var resource in resources)
        {
            ArgumentNullException.ThrowIfNull(resource);
            if (resource.Content is { } content)
                yield return RmlDocumentResource.Inline(content, resource.Path, resource.SourceLine);
            else if (resource.Path != string.Empty)
                yield return RmlDocumentResource.External(resource.Path);
        }
    }

    private RmlDocument ProcessHeaderCore(RmlDocumentHeader header, bool resolveLinks)
    {
        var resources = GCHandle.Alloc(header);
        try
        {
            var id = Root.Id;
            var resourceHandle = (nuint)GCHandle.ToIntPtr(resources);
            var read = Callbacks.DocumentHeaderReadCallback;
            Context.Ui.Check(resolveLinks
                ? Native.ProcessDocumentHeader(id, header.SourceUrl, header.Title, resourceHandle, read)
                : Native.ProcessParsedDocumentHeader(id, header.SourceUrl, header.Title, resourceHandle, read));
        }
        finally
        {
            resources.Free();
        }
        return this;
    }
}
