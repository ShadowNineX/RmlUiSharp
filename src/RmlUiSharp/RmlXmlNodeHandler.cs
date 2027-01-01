using System.Runtime.CompilerServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Controls how RmlUi handles the opening tag of a registered XML node.</summary>
public enum RmlXmlNodeCreation
{
    /// <summary>Creates and appends the element with RmlUi's element factory.</summary>
    CreateElement,
    /// <summary>Uses the existing parent for the node's children and forwarded data.</summary>
    UseParent
}

/// <summary>Controls whether the native node handler processes reported markup data.</summary>
public enum RmlXmlNodeDataAction
{
    /// <summary>Processes the data using RmlUi's ordinary DOM node rules.</summary>
    Forward,
    /// <summary>Consumes the reported data in the callback.</summary>
    Suppress
}

/// <summary>A closing event delivered to a registered XML node handler.</summary>
/// <param name="Location">The native parser location when the closing was reported.</param>
/// <param name="OpeningName">The handler's registration tag. An inherited handler can close a different tag.</param>
/// <param name="ClosingName">The encountered close tag. Use it to identify the closed node in well-formed markup.</param>
public sealed record RmlXmlNodeEnd(RmlXmlLocation Location, string OpeningName, string ClosingName)
{
    /// <summary>Gets the parent parse frame and header when requested. RmlUi has already popped the closing node's frame.</summary>
    public RmlXmlNodeContext? ParserContext { get; init; }
}

/// <summary>Data reported inside the registered markup node.</summary>
/// <param name="Location">The native parser location when the data was reported.</param>
/// <param name="OpeningName">The handler's registration tag. Request <see cref="RmlXmlNodeHandler.IncludeParserContext"/>
/// to read the current node's tag when handling inherited children.</param>
/// <param name="Text">The markup data reported by RmlUi.</param>
/// <param name="Kind">How RmlUi classified the data.</param>
public sealed record RmlXmlNodeData(RmlXmlLocation Location, string OpeningName, string Text, RmlXmlDataKind Kind)
{
    /// <summary>Gets the data node's current parse frame and header when requested.</summary>
    public RmlXmlNodeContext? ParserContext { get; init; }
}

/// <summary>Owned snapshots of the parser state when a registered XML node handler runs.</summary>
/// <param name="Frame">The top frame at the time of the callback.</param>
/// <param name="Header">The document header accumulated by this parser up to the callback.</param>
public sealed record RmlXmlNodeContext(RmlXmlParseFrameSnapshot Frame, RmlXmlDocumentHeaderSnapshot Header);

/// <summary>Describes the top XML parser frame without retaining the native element or handlers.</summary>
/// <param name="TagName">The tag of the parse frame. On start or end this is the parent frame.</param>
/// <param name="ElementTagName">The associated element tag, or null if the frame has no element.</param>
/// <param name="ElementId">The associated element ID, or null if the frame has no element. An element without an ID gives an empty string.</param>
/// <param name="HasNodeHandler">Whether RmlUi assigned a handler to the frame.</param>
/// <param name="HasChildHandler">Whether RmlUi assigned a default handler to its children.</param>
public sealed record RmlXmlParseFrameSnapshot(string TagName, string? ElementTagName, string? ElementId,
    bool HasNodeHandler, bool HasChildHandler);

/// <summary>Metadata and resources currently collected by one native document parser.</summary>
/// <param name="SourceUrl">The native header source URL, which remains empty until RmlUi processes a head tag.</param>
/// <param name="Title">The title collected so far.</param>
/// <param name="TemplateResources">The template links in their original header order.</param>
/// <param name="StyleSheets">Inline or resolved linked stylesheets in header order.</param>
/// <param name="Scripts">Inline or resolved linked scripts in header order.</param>
public sealed record RmlXmlDocumentHeaderSnapshot(string SourceUrl, string Title, IReadOnlyList<string> TemplateResources,
    IReadOnlyList<RmlXmlHeaderResource> StyleSheets, IReadOnlyList<RmlXmlHeaderResource> Scripts);

/// <summary>A stylesheet or script resource as observed in the native parser header.</summary>
/// <param name="Path">The inline source URL or resolved linked resource path.</param>
/// <param name="Content">The inline markup text, or null for a link.</param>
/// <param name="SourceLine">The opening line of inline content, or zero for a link.</param>
public sealed record RmlXmlHeaderResource(string Path, string? Content, int SourceLine)
{
    /// <summary>Gets whether this resource contains inline content.</summary>
    public bool IsInline => Content is not null;
}

/// <summary>Selects which handler the native XML parser uses for unregistered child tags.</summary>
public readonly struct RmlXmlChildHandlerSelection
{
    // The length-delimited native writer reserves a NUL prefix for built-ins. XmlName rejects NUL in user tags.
    private const string HeadTag = "\0head";
    private const string TextAreaTag = "\0textarea";
    internal bool UsesHead => Tag == HeadTag;
    internal bool UsesTextArea => Tag == TextAreaTag;
    internal bool OverridesConfiguration { get; }
    internal string? Tag { get; }

    private RmlXmlChildHandlerSelection(string? tag) => (OverridesConfiguration, Tag) = (true, tag);

    /// <summary>Keeps the registration's configured child handler.</summary>
    public static RmlXmlChildHandlerSelection UseConfigured => default;

    /// <summary>Selects the native default handler for this element's children.</summary>
    public static RmlXmlChildHandlerSelection UseDefault => new(null);

    /// <summary>Forwards the children of a transparent group directly inside the document head to the registered head handler.</summary>
    /// <remarks>Return <see cref="RmlXmlNodeCreation.UseParent"/> from the opening callback. The enclosing head
    /// processes the accumulated title, stylesheets and scripts when it closes.</remarks>
    public static RmlXmlChildHandlerSelection UseHead => new(HeadTag);

    /// <summary>Forwards the children of a transparent group directly inside a textarea to its native handler.</summary>
    /// <remarks>Return <see cref="RmlXmlNodeCreation.UseParent"/> from the opening callback. The native handler
    /// uses text from inherited child nodes to set the textarea's translated value.</remarks>
    public static RmlXmlChildHandlerSelection UseTextArea => new(TextAreaTag);

    /// <summary>Selects an existing managed node handler for this element's children.</summary>
    /// <param name="tag">The registered tag name, compared without ASCII case distinctions.</param>
    /// <returns>A selection that the session validates when the opening callback returns.</returns>
    public static RmlXmlChildHandlerSelection UseManaged(string tag) => new(RmlUi.XmlName(tag));
}

/// <summary>Managed callbacks for a native, tag-specific XML node handler.</summary>
/// <param name="OnStart">An optional opening callback. The default creates the element.</param>
/// <param name="OnEnd">An optional closing callback.</param>
/// <param name="OnData">An optional data callback. The default forwards data to the existing native behavior.</param>
/// <remarks>Callbacks are synchronous on the session thread. Snapshots can be retained. Do not re-enter RmlUi from a callback.</remarks>
public sealed record RmlXmlNodeHandler(Func<RmlXmlElementStart, RmlXmlNodeCreation>? OnStart = null,
    Action<RmlXmlNodeEnd>? OnEnd = null, Func<RmlXmlNodeData, RmlXmlNodeDataAction>? OnData = null)
{
    /// <summary>Gets whether callback events include owned snapshots of the parse frame and document header.</summary>
    public bool IncludeParserContext { get; init; }

    /// <summary>Returns the registered factory tag to create for an opening node, or null to use its markup tag.</summary>
    /// <remarks>Receives the same start snapshot as <see cref="OnStart"/>. A tag override requires
    /// <see cref="RmlXmlNodeCreation.CreateElement"/> and an explicit element instancer without its own XML node handler.
    /// Native head, textarea, select and tabset handler frames reject overrides. The original markup tag remains in
    /// the XML parser frame and callbacks. An invalid override fails the parse.</remarks>
    public Func<RmlXmlElementStart, string?>? SelectElementTag { get; init; }

    /// <summary>Replaces the attributes supplied to the element factory for this opening node.</summary>
    /// <remarks>Receives the original markup snapshot after creation and handler selection. Return null to preserve the
    /// original attributes or an empty dictionary to remove them all. Runs only for <see cref="RmlXmlNodeCreation.CreateElement"/>.
    /// Supported values include scalars, strings, vectors, colors, decoration lists and null for a native empty variant.
    /// The parser still uses the original markup attributes for tokenization, including structural inner XML capture.</remarks>
    public Func<RmlXmlElementStart, IReadOnlyDictionary<string, object?>?>? TransformElementAttributes { get; init; }

    /// <summary>Gets the managed handler tag that the parser selects for children without an explicit handler.</summary>
    /// <remarks>Use the registration tag to inherit this handler or an already registered managed tag to select another.
    /// When null, the parser uses its default handler. Explicit native handlers still take precedence.</remarks>
    public string? ChildHandler { get; init; }

    /// <summary>Chooses a child handler for this opening tag after the creation callback.</summary>
    /// <remarks>The selector and creation callback receive the same owned start snapshot. Return
    /// <see cref="RmlXmlChildHandlerSelection.UseConfigured"/> to use <see cref="ChildHandler"/>.
    /// Explicit native handlers still take priority. Named tags must be registered managed handlers.
    /// For transparent groups, use <see cref="RmlXmlChildHandlerSelection.UseHead"/> in the document head or
    /// <see cref="RmlXmlChildHandlerSelection.UseTextArea"/> in a textarea.</remarks>
    public Func<RmlXmlElementStart, RmlXmlChildHandlerSelection>? SelectChildHandler { get; init; }
}

public sealed partial class RmlUi
{
    private readonly Dictionary<nuint, RmlXmlNodeHandler> _xmlNodeHandlers = [];
    private nuint _nextXmlNodeHandler;

    // Managed dependency checks and the native registry must see the same tag.
    internal static string XmlName(string value, [CallerArgumentExpression(nameof(value))] string? param = null) =>
        Utf8Text(Name(value, param), param);

    /// <summary>Registers a managed XML node handler for a custom tag in subsequent native document parses.</summary>
    /// <param name="tag">An available custom tag name, compared without ASCII case distinctions.</param>
    /// <param name="handler">The session-owned callbacks for the tag.</param>
    /// <returns>This session for further configuration.</returns>
    /// <remarks>The custom tag selects its handler wherever the native parser encounters it. Its children use
    /// <see cref="RmlXmlNodeHandler.SelectChildHandler"/>, the configured <see cref="RmlXmlNodeHandler.ChildHandler"/>,
    /// or the native default. Existing native handler names and
    /// reserved markup tags cannot be registered. RmlUi releases the handler on removal or at shutdown.</remarks>
    public RmlUi RegisterXmlNodeHandler(string tag, RmlXmlNodeHandler handler)
    {
        Guard();
        XmlName(tag);
        ArgumentNullException.ThrowIfNull(handler);
        if (handler.ChildHandler is { } childHandler) XmlName(childHandler);
        InstallXmlNodeHandler(tag, handler, expectedToken: 0);
        return this;
    }

    /// <summary>Replaces the callbacks and parser settings of a managed XML node handler for subsequent parses.</summary>
    /// <param name="tag">The registered custom tag name, compared without ASCII case distinctions.</param>
    /// <param name="handler">The replacement callbacks and parser settings for the tag.</param>
    /// <returns>This session for further configuration.</returns>
    /// <remarks>Call on the session thread between parses. The prior registration remains active if the replacement fails.</remarks>
    /// <exception cref="RmlException">The tag has no managed handler or the configured child handler is unavailable.</exception>
    public RmlUi ReplaceXmlNodeHandler(string tag, RmlXmlNodeHandler handler)
    {
        Guard();
        XmlName(tag);
        ArgumentNullException.ThrowIfNull(handler);
        if (handler.ChildHandler is { } childHandler) XmlName(childHandler);
        Check(Native.GetXmlNodeHandler(tag, out nuint token));
        if (token == 0 || !_xmlNodeHandlers.ContainsKey(token))
            throw new RmlException("The tag has no managed XML node handler registration.");

        InstallXmlNodeHandler(tag, handler, token);
        return this;
    }

    private void InstallXmlNodeHandler(string tag, RmlXmlNodeHandler handler, nuint expectedToken)
    {
        nuint token = checked(++_nextXmlNodeHandler);
        _xmlNodeHandlers.Add(token, handler);
        // A successful replacement releases the old token through the native adapter's destructor.
        try { Check(Callbacks.RegisterXmlNodeHandler(tag, token, handler, expectedToken)); }
        catch
        {
            _xmlNodeHandlers.Remove(token);
            throw;
        }
    }

    /// <summary>Removes the managed XML node handler for a tag from subsequent parses.</summary>
    /// <param name="tag">The registered custom tag name, compared without ASCII case distinctions.</param>
    /// <returns>True when a managed registration was removed. False when the tag has no managed registration.</returns>
    /// <remarks>Call on the session thread between parses. Later parses use native fallback handling for the tag.
    /// The tag can be registered again. Handlers selected dynamically must resolve to a registered tag when parsing.</remarks>
    /// <exception cref="RmlException">Another registered managed handler uses this tag as its configured child handler.</exception>
    public bool TryUnregisterXmlNodeHandler(string tag)
    {
        Guard();
        Check(Native.GetXmlNodeHandler(XmlName(tag), out nuint token));
        if (token == 0 || !_xmlNodeHandlers.ContainsKey(token))
            return false;

        foreach (var (registeredToken, handler) in _xmlNodeHandlers)
        {
            if (registeredToken != token && SameXmlChildHandler(handler.ChildHandler, tag))
                throw new RmlException("Another XML node handler uses this tag as its configured child handler.");
        }

        // The native adapter releases its managed token when the registry erases it.
        return Check(Native.UnregisterXmlNodeHandler(tag, token)) != 0;
    }

    private static bool SameXmlChildHandler(string? current, string? replacement)
    {
        if (current == replacement) return true;
        if (current is null || replacement is null || current.Length != replacement.Length) return false;
        for (int i = 0; i < current.Length; i++)
            if (AsciiLower(current[i]) != AsciiLower(replacement[i])) return false;
        return true;

        static char AsciiLower(char c) => char.IsAsciiLetterUpper(c) ? (char)(c + ('a' - 'A')) : c;
    }

    /// <summary>Looks up an explicit tag in the current session's native XML node handler registry.</summary>
    /// <param name="tag">The tag name, compared without ASCII case distinctions.</param>
    /// <param name="managedHandler">The registered managed callbacks, or null for a native handler or a missing tag.</param>
    /// <returns>True if the tag has an explicit handler. False if the parser would use fallback handling.</returns>
    public bool TryGetXmlNodeHandler(string tag, out RmlXmlNodeHandler? managedHandler)
    {
        Guard();
        bool found = Check(Native.GetXmlNodeHandler(XmlName(tag), out nuint token)) != 0;
        managedHandler = token == 0 ? null : _xmlNodeHandlers[token];
        return found;
    }

    internal RmlXmlNodeHandler? GetManagedXmlNodeHandler(nuint token) =>
        _callbackError is null ? _xmlNodeHandlers.GetValueOrDefault(token) : null;

    internal void ReleaseManagedXmlNodeHandler(nuint token) => _xmlNodeHandlers.Remove(token);
}
