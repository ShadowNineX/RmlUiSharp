using System.Runtime.CompilerServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlUi
{
    /// <summary>Gets the native name of an event ID registered in this session.</summary>
    /// <exception cref="RmlException">The event ID is invalid or unregistered.</exception>
    public string GetRegisteredEventName(int eventId)
    {
        Guard();
        return Read(Native.RegisteredEventName(eventId));
    }
}

public sealed partial class RmlContext
{
    /// <summary>Listens at the context root for a registered event ID and delivers it after native dispatch.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable Subscribe(int eventId, Action<RmlEvent> handler, bool capture = false) =>
        Subscribe(Ui.GetRegisteredEventName(eventId), handler, capture);

    /// <summary>Listens at the context root for a registered event ID and reports native detachment.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable Subscribe(int eventId, Action<RmlEvent> handler, bool capture, Action onDetach) =>
        Subscribe(Ui.GetRegisteredEventName(eventId), handler, capture, onDetach);

    /// <summary>Listens at the context root for a registered event ID with deferred endpoint references.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable SubscribeWithElements(int eventId, Action<RmlEvent, RmlEventElements> handler, bool capture = false) =>
        SubscribeWithElements(Ui.GetRegisteredEventName(eventId), handler, capture);

    /// <summary>Intercepts a registered event ID during native dispatch at the context root.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable Intercept(int eventId, Func<RmlEvent, RmlEventPropagation> handler, bool capture = false) =>
        Intercept(Ui.GetRegisteredEventName(eventId), handler, capture);

    /// <summary>Intercepts a registered event ID at the context root with callback-time endpoint identity.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable InterceptWithEndpoints(int eventId, RmlEventEndpointHandler handler, bool capture = false) =>
        InterceptWithEndpoints(Ui.GetRegisteredEventName(eventId), handler, capture);
}

public sealed partial class RmlElement
{
    /// <summary>Listens for a registered event ID on this element and delivers it after native dispatch.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable Subscribe(int eventId, Action<RmlEvent> handler, bool capture = false) =>
        Subscribe(Ui.GetRegisteredEventName(eventId), handler, capture);

    /// <summary>Listens for a registered event ID on this element and reports native detachment.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable Subscribe(int eventId, Action<RmlEvent> handler, bool capture, Action onDetach) =>
        Subscribe(Ui.GetRegisteredEventName(eventId), handler, capture, onDetach);

    /// <summary>Listens for a registered event ID on this element with deferred endpoint references.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable SubscribeWithElements(int eventId, Action<RmlEvent, RmlEventElements> handler, bool capture = false) =>
        SubscribeWithElements(Ui.GetRegisteredEventName(eventId), handler, capture);

    /// <summary>Intercepts a registered event ID during native dispatch at this element.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable Intercept(int eventId, Func<RmlEvent, RmlEventPropagation> handler, bool capture = false) =>
        Intercept(Ui.GetRegisteredEventName(eventId), handler, capture);

    /// <summary>Intercepts a registered event ID at this element with callback-time endpoint identity.</summary>
    [OverloadResolutionPriority(-1)]
    public IDisposable InterceptWithEndpoints(int eventId, RmlEventEndpointHandler handler, bool capture = false) =>
        InterceptWithEndpoints(Ui.GetRegisteredEventName(eventId), handler, capture);
}
