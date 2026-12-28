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

/// <summary>A closing event for the registered opening tag.</summary>
/// <param name="Location">The native parser location when the closing was reported.</param>
/// <param name="OpeningName">The registered opening tag.</param>
/// <param name="ClosingName">The encountered close tag, which may differ in malformed markup.</param>
public sealed record RmlXmlNodeEnd(RmlXmlLocation Location, string OpeningName, string ClosingName);

/// <summary>Data reported inside the registered markup node.</summary>
/// <param name="Location">The native parser location when the data was reported.</param>
/// <param name="OpeningName">The registered opening tag.</param>
/// <param name="Text">The markup data reported by RmlUi.</param>
/// <param name="Kind">How RmlUi classified the data.</param>
public sealed record RmlXmlNodeData(RmlXmlLocation Location, string OpeningName, string Text, RmlXmlDataKind Kind);

/// <summary>Managed callbacks for a native, tag-specific XML node handler.</summary>
/// <param name="OnStart">An optional opening callback. The default creates the element.</param>
/// <param name="OnEnd">An optional closing callback.</param>
/// <param name="OnData">An optional data callback. The default forwards data to the existing native behavior.</param>
/// <remarks>Callbacks are synchronous on the session thread. Snapshots can be retained. Do not re-enter RmlUi from a callback.</remarks>
public sealed record RmlXmlNodeHandler(Func<RmlXmlElementStart, RmlXmlNodeCreation>? OnStart = null,
    Action<RmlXmlNodeEnd>? OnEnd = null, Func<RmlXmlNodeData, RmlXmlNodeDataAction>? OnData = null);

public sealed partial class RmlUi
{
    private readonly Dictionary<nuint, RmlXmlNodeHandler> _xmlNodeHandlers = [];
    private nuint _nextXmlNodeHandler;

    /// <summary>Registers a managed XML node handler for a custom tag in subsequent native document parses.</summary>
    /// <param name="tag">An available custom tag name, compared without ASCII case distinctions.</param>
    /// <param name="handler">The session-owned callbacks for the tag.</param>
    /// <returns>This session for further configuration.</returns>
    /// <remarks>The custom tag selects its handler wherever the native parser encounters it. Its children use the default handler except where a registered native tag selects another handler. Existing native handler names and reserved markup tags cannot be registered. RmlUi releases the handler at shutdown.</remarks>
    public RmlUi RegisterXmlNodeHandler(string tag, RmlXmlNodeHandler handler)
    {
        Guard();
        Name(tag);
        ArgumentNullException.ThrowIfNull(handler);
        nuint token = checked(++_nextXmlNodeHandler);
        _xmlNodeHandlers.Add(token, handler);
        try { Check(Callbacks.RegisterXmlNodeHandler(tag, token)); }
        catch
        {
            _xmlNodeHandlers.Remove(token);
            throw;
        }
        return this;
    }

    internal RmlXmlNodeHandler? GetManagedXmlNodeHandler(nuint token) =>
        _callbackError is null ? _xmlNodeHandlers.GetValueOrDefault(token) : null;

    internal void ReleaseManagedXmlNodeHandler(nuint token) => _xmlNodeHandlers.Remove(token);
}
