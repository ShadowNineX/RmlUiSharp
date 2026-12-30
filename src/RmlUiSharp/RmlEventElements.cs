using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>An element in a document or the synthetic root of a context.</summary>
/// <remarks>Both properties are null when an element is unavailable.</remarks>
public readonly record struct RmlContextElement
{
    /// <summary>Gets the element in a document, when available.</summary>
    public RmlElement? Element { get; }

    /// <summary>Gets the synthetic context root, when available.</summary>
    public RmlContextRootElement? ContextRoot { get; }

    internal RmlContextElement(RmlElement? element, RmlContextRootElement? contextRoot) =>
        (Element, ContextRoot) = (element, contextRoot);
}

/// <summary>The native target and current element resolved at the start of a deferred handler.</summary>
/// <remarks>Attached elements resolve through their current document. A context-root endpoint identifies the dispatch-time root.</remarks>
/// <param name="Target">The element on which dispatch began.</param>
/// <param name="CurrentTarget">The element at the listener's dispatch level.</param>
public readonly record struct RmlEventElements(RmlContextElement Target, RmlContextElement CurrentTarget);

public sealed partial class RmlContext
{
    internal const long ContextRootHandle = -1;

    /// <summary>Listens at the context root with live references to the event's target and current element.</summary>
    /// <remarks>The callback runs after native dispatch. Removed or unloaded endpoints may be unavailable.</remarks>
    /// <param name="eventType">Registered native event type.</param>
    /// <param name="handler">Receives the copied event data and live endpoints.</param>
    /// <param name="capture">Whether to listen during native capture.</param>
    /// <returns>A subscription that removes the listener when disposed.</returns>
    public IDisposable SubscribeWithElements(string eventType, Action<RmlEvent, RmlEventElements> handler, bool capture = false)
    {
        Guard();
        return Ui.ListenWithElements(0, this, eventType, handler, capture);
    }

    private RmlContextElement ResolveContextElementHandle(long handle)
    {
        if (handle == ContextRootHandle) return new(null, RootElement);
        if (handle == 0) return default;
        var document = Ui.Check(Native.EventElementDocument(Name, handle));
        return document == 0 ? default : new(new RmlElement(TrackDocument(document), handle), null);
    }

    internal RmlElement ResolveEventElement(long document, long handle) => new(TrackDocument(document), handle);
}

public sealed partial class RmlUi
{
    private RmlEventElements ResolveEventElements(long target, long current, RmlContext? rootContext)
    {
        var resolvedTarget = ResolveEventEndpoint(target, rootContext);
        return new(resolvedTarget, target == current ? resolvedTarget : ResolveEventEndpoint(current, rootContext));
    }

    private RmlContextElement ResolveEventEndpoint(long handle, RmlContext? rootContext)
    {
        if (handle == RmlContext.ContextRootHandle)
            return rootContext is { IsDisposed: false } ? new(null, rootContext.RootElement) : default;
        if (handle == 0) return default;
        var document = Check(Native.EventElementAttachment(handle));
        if (document == 0) return default;
        var context = TrackNativeContext(Native.ReadOutput());
        return new(context.ResolveEventElement(document, handle), null);
    }
}

public sealed partial class RmlElement
{
    /// <summary>Listens with live references to the event's target and current element.</summary>
    /// <remarks>The callback runs after native dispatch. Removed or unloaded endpoints may be unavailable.</remarks>
    /// <param name="eventType">Registered native event type.</param>
    /// <param name="handler">Receives the copied event data and live endpoints.</param>
    /// <param name="capture">Whether to listen during native capture.</param>
    /// <returns>A subscription that removes the listener when disposed.</returns>
    public IDisposable SubscribeWithElements(string eventType, Action<RmlEvent, RmlEventElements> handler, bool capture = false) =>
        Ui.ListenWithElements(Id, OwnerContext, eventType, handler, capture, _owner);
}
