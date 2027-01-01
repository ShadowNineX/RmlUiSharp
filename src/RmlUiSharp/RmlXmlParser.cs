using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Source location reported by RmlUi during a standalone markup parse.</summary>
/// <param name="SourceUrl">The source label supplied to the parser.</param>
/// <param name="LineNumber">The current one-based native parser line.</param>
/// <param name="OpenTagLineNumber">The last opening tag's one-based line, or zero when no tag has opened.</param>
public readonly record struct RmlXmlLocation(string SourceUrl, int LineNumber, int OpenTagLineNumber);

/// <summary>An owned markup event emitted by RmlUi's base XML parser.</summary>
/// <param name="Location">The native parser location when the event occurred.</param>
public abstract record RmlXmlEvent(RmlXmlLocation Location);

/// <summary>An element opening, including self-closing tags.</summary>
/// <param name="Location">The native parser location when the opening was reported.</param>
/// <param name="Name">The tag spelling supplied by the parser.</param>
/// <param name="Attributes">An owned, read-only snapshot of RmlUi-decoded attribute names and values.</param>
public sealed record RmlXmlElementStart(RmlXmlLocation Location, string Name,
    IReadOnlyDictionary<string, string> Attributes) : RmlXmlEvent(Location)
{
    /// <summary>Gets the parent parse frame and header when requested by a registered node handler. Standalone parses leave this null.</summary>
    public RmlXmlNodeContext? ParserContext { get; init; }
}

/// <summary>An element closing, including the closing event of a self-closing tag.</summary>
/// <param name="Location">The native parser location when the closing was reported.</param>
/// <param name="Name">The tag spelling supplied by the parser.</param>
public sealed record RmlXmlElementEnd(RmlXmlLocation Location, string Name) : RmlXmlEvent(Location);

/// <summary>The native kind of markup data reported by the base parser.</summary>
public enum RmlXmlDataKind
{
    /// <summary>Ordinary native parser text, which can include data from an explicit CDATA section.</summary>
    Text,
    /// <summary>Character data from a tag registered with <see cref="RmlXmlParser.RegisterCDataTag"/>.</summary>
    CData,
    /// <summary>Raw inner markup captured under an attribute registered with <see cref="RmlXmlParser.RegisterInnerXmlAttribute"/>.</summary>
    InnerXml
}

/// <summary>An owned data event reported by the native parser.</summary>
/// <param name="Location">The native parser location when the data was reported.</param>
/// <param name="Text">The content passed by RmlUi.</param>
/// <param name="Kind">How RmlUi classified the data.</param>
public sealed record RmlXmlData(RmlXmlLocation Location, string Text, RmlXmlDataKind Kind) : RmlXmlEvent(Location);

/// <summary>A structural problem observed in the native parser's event sequence.</summary>
/// <param name="Location">The native location where the problem was discovered.</param>
/// <param name="Message">A description of the observed problem.</param>
public sealed record RmlXmlDiagnostic(RmlXmlLocation Location, string Message);

/// <summary>The end location and any structural diagnostic from a standalone markup parse.</summary>
/// <param name="EndLocation">The native location when parsing ended.</param>
/// <param name="Diagnostic">The first observed structural problem, or null when the emitted elements balanced.</param>
public sealed record RmlXmlParseResult(RmlXmlLocation EndLocation, RmlXmlDiagnostic? Diagnostic)
{
    /// <summary>Whether the native parser emitted at least one element and all observed tags balanced.</summary>
    /// <remarks>The native parser can stop after the first closed root and follows RmlUi's permissive markup rules.</remarks>
    public bool IsComplete => Diagnostic is null;
}

/// <summary>Configures standalone parsing with RmlUi's base XML parser on the creating session thread.</summary>
/// <remarks>Each parse creates an independent native parser. It emits snapshots without creating DOM elements or loading assets.</remarks>
public sealed class RmlXmlParser
{
    private readonly RmlUi _ui;
    private readonly HashSet<string> _cdataTags = new(StringComparer.Ordinal);
    private readonly HashSet<string> _innerXmlAttributes = new(StringComparer.Ordinal);

    internal RmlXmlParser(RmlUi ui) => _ui = ui;

    /// <summary>Treats the given tag's contents as character data for this parser.</summary>
    /// <param name="tag">The tag name, compared without ASCII case distinctions.</param>
    /// <returns>This parser for further configuration.</returns>
    public RmlXmlParser RegisterCDataTag(string tag)
    {
        _ui.Guard();
        _cdataTags.Add(FoldAscii(ValidateName(tag, nameof(tag))));
        return this;
    }

    /// <summary>Checks whether the given tag was registered as character data for this parser.</summary>
    public bool IsCDataTag(string tag)
    {
        _ui.Guard();
        ArgumentNullException.ThrowIfNull(tag);
        return _cdataTags.Contains(FoldAscii(tag));
    }

    /// <summary>Emits one raw inner-markup data event for elements with the given attribute.</summary>
    /// <param name="attributeName">The case-sensitive attribute name.</param>
    /// <returns>This parser for further configuration.</returns>
    public RmlXmlParser RegisterInnerXmlAttribute(string attributeName)
    {
        _ui.Guard();
        _innerXmlAttributes.Add(ValidateName(attributeName, nameof(attributeName)));
        return this;
    }

    /// <summary>Reads RML from the current stream position and synchronously emits owned XML events.</summary>
    /// <param name="stream">The caller-owned, readable UTF-8 stream.</param>
    /// <param name="visit">The handler for opening tags, closing tags and data. Its events can be retained.</param>
    /// <param name="sourceUrl">A source label for locations and native diagnostics. Overrides the source of an <see cref="RmlMemoryStream"/> or <see cref="FileStream"/> when supplied.</param>
    /// <returns>The end location and any observed structural diagnostic.</returns>
    /// <remarks>RmlUi buffers the input before parsing. The stream stays open. Handler exceptions are propagated and handlers cannot re-enter RmlUi.</remarks>
    public RmlXmlParseResult Parse(Stream stream, Action<RmlXmlEvent> visit, string? sourceUrl = null)
    {
        _ui.Guard();
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(visit);
        var cdataTags = string.Join('\n', _cdataTags);
        var innerAttributes = string.Join('\n', _innerXmlAttributes);
        string source;
        nuint handle;
        using (_ui.EnterCallback())
        {
            source = RmlContext.StreamSourceUrl(stream, sourceUrl, "[RML XML from stream]");
            handle = _ui.Streams.Open(stream, owned: false);
        }
        try { return Callbacks.VisitRmlXml(_ui, handle, source, cdataTags, innerAttributes, visit); }
        finally { _ui.Streams.Close(handle); }
    }

    private static string ValidateName(string name, string parameter)
    {
        RmlUi.XmlName(name, parameter);
        if (name.Contains('\n')) throw new ArgumentException("A markup name cannot contain a newline.", parameter);
        return name;
    }

    internal static string FoldAscii(string name) => string.Create(name.Length, name, static (target, source) =>
    {
        for (int i = 0; i < source.Length; i++)
            target[i] = char.IsAsciiLetterUpper(source[i]) ? (char)(source[i] + 'a' - 'A') : source[i];
    });
}

public sealed partial class RmlUi
{
    /// <summary>Creates a configurable standalone RmlUi XML parser for this session.</summary>
    public RmlXmlParser CreateXmlParser()
    {
        Guard();
        return new(this);
    }

    /// <summary>Registers a tag whose contents are character data for subsequent native document parses in this session.</summary>
    /// <param name="tag">The tag name, compared without ASCII case distinctions.</param>
    /// <returns>This session for further configuration.</returns>
    /// <remarks>RmlUi clears the registration at shutdown. Parsers created with <see cref="CreateXmlParser"/> use their own <see cref="RmlXmlParser.RegisterCDataTag"/> rules.</remarks>
    public RmlUi RegisterPersistentXmlCDataTag(string tag)
    {
        Guard();
        Check(Native.RegisterXmlCDataTag(XmlName(tag)));
        return this;
    }
}
