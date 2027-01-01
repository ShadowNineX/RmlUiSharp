using System.Collections.ObjectModel;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;
using Parameters = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace RmlUiSharp;

/// <summary>The native dispatch phase in which the listener was called.</summary>
public enum RmlEventPhase
{
    /// <summary>Dispatch has not started.</summary>
    None,
    /// <summary>Visiting ancestors on the way to the target.</summary>
    Capture = 1,
    /// <summary>At the event target.</summary>
    Target = 2,
    /// <summary>Visiting ancestors on the way back from the target.</summary>
    Bubble = 4
}

/// <summary>How RmlUi should continue after a synchronous event handler returns.</summary>
public enum RmlEventPropagation
{
    /// <summary>Continue normal delivery.</summary>
    Continue,
    /// <summary>Finish this level, then stop propagation if the event is interruptible.</summary>
    Stop,
    /// <summary>Stop immediately, including remaining listeners at this level, if interruptible.</summary>
    StopImmediate
}

/// <summary>Owned identity and metadata of the source of a native drag event.</summary>
public readonly record struct RmlEventDragSource
{
    private readonly RmlPluginElementIdentity _identity;

    internal RmlEventDragSource(object session, long handle, string elementId, string tagName)
    {
        _identity = new(session, handle);
        ElementId = elementId;
        TagName = tagName;
    }

    /// <summary>Gets the source ID during the callback, or an empty string when unnamed.</summary>
    public string ElementId { get; }
    /// <summary>Gets the native tag of the source.</summary>
    public string TagName { get; }
    /// <summary>Checks an element reference obtained before dispatch, including after the element is destroyed.</summary>
    public bool Matches(RmlElement? element) => _identity.Matches(element);
}

public readonly partial record struct RmlEvent
{
    /// <summary>Gets the numeric identifier assigned by RmlUi.</summary>
    public int Id { get; init; }
    /// <summary>Gets the element ID at which this listener was invoked, or an empty string for an unnamed element.</summary>
    public string CurrentTargetId { get; init; } = "";
    /// <summary>Gets the phase during native delivery.</summary>
    public RmlEventPhase Phase { get; init; }
    /// <summary>Gets whether native listeners can stop this event.</summary>
    public bool IsInterruptible { get; init; }
    /// <summary>Gets whether the event was propagating on arrival at this listener.</summary>
    public bool IsPropagating { get; init; }
    /// <summary>Gets whether this event was still being delivered at the current level.</summary>
    public bool IsImmediatePropagating { get; init; }
    /// <summary>Gets the screen position before projection into the current element's coordinate system.</summary>
    public Vector2 UnprojectedMousePosition { get; init; }
    /// <summary>Gets the source of a native drag event, when it was still attached at this listener.</summary>
    /// <remarks>Available through context and element subscriptions and interception. The owned identity can be retained
    /// after dispatch. A caller-supplied <c>drag_element</c> parameter is independent of this value.</remarks>
    public RmlEventDragSource? DragSource { get; init; }
    /// <summary>Gets a snapshot of named values. Engine-owned handles and unsupported types appear as null.</summary>
    public Parameters Parameters { get; init; } = ReadOnlyDictionary<string, object?>.Empty;

    /// <summary>Reads a Boolean parameter from the owned event snapshot using RmlUi's Boolean conversion rules.</summary>
    /// <param name="key">The case-sensitive parameter name.</param>
    /// <param name="defaultValue">The value returned when the parameter is missing or cannot convert to Boolean.</param>
    /// <remarks>Booleans are copied, 32- and 64-bit integers and floating-point values compare to zero,
    /// and strings accept 0, 1, true and false with ASCII case folding. This lookup is available during callbacks
    /// and after the document closes.</remarks>
    public bool GetParameter(string key, bool defaultValue = false)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (Parameters is null || !Parameters.TryGetValue(key, out var value)) return defaultValue;

        return value switch
        {
            bool flag => flag,
            int number => number != 0,
            uint number => number != 0,
            long number => number != 0,
            ulong number => number != 0,
            float number => number != 0,
            double number => number != 0,
            string text => ReadBooleanParameter(text, defaultValue),
            _ => defaultValue
        };
    }

    private static bool ReadBooleanParameter(string text, bool defaultValue)
    {
        foreach (var character in text)
            if (!char.IsAscii(character)) return defaultValue;

        if (text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
        if (text == "0" || text.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
        return defaultValue;
    }
}

public sealed partial class RmlContext
{
    /// <summary>Listens at the root of this context. Handlers run after dispatch and can edit the DOM.</summary>
    public IDisposable Subscribe(string eventType, Action<RmlEvent> handler, bool capture = false)
    {
        Guard();
        return Ui.Listen(0, Name, eventType, handler, capture);
    }

    /// <summary>Listens at the context root and reports when the native listener detaches.</summary>
    /// <param name="eventType">The event name.</param>
    /// <param name="handler">The event handler to call after native event dispatch.</param>
    /// <param name="capture">Whether to listen during capture.</param>
    /// <param name="onDetach">A synchronous callback invoked once when the subscription is removed or the
    /// context root is destroyed. Do not call RmlUi APIs from this callback.</param>
    /// <returns>A subscription that can be disposed to detach early.</returns>
    public IDisposable Subscribe(string eventType, Action<RmlEvent> handler, bool capture, Action onDetach)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(onDetach);
        return Ui.Listen(0, Name, eventType, handler, capture, onDetach);
    }

    /// <summary>Decides whether to continue an event during native dispatch at the context root.</summary>
    /// <remarks>Use capture to intercept the event before it reaches its target. Do not call RmlUi from the handler.</remarks>
    public IDisposable Intercept(string eventType, Func<RmlEvent, RmlEventPropagation> handler, bool capture = false)
    {
        Guard();
        return Ui.Listen(0, Name, eventType, handler, capture);
    }

    /// <summary>Dispatches a named event with an optional string value at the synthetic context root.</summary>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    /// <remarks>The root is the target, so the event does not traverse its document children.</remarks>
    public bool DispatchEvent(string type, string? value = null) => Ui.DispatchEventTo(RootElement.Id, type, value);

    /// <summary>Dispatches a named event with typed parameters at the synthetic context root.</summary>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    [OverloadResolutionPriority(-1)]
    public bool DispatchEvent(string type, Parameters parameters) => DispatchEventCore(type, parameters, null);

    /// <summary>Dispatches a named event at the synthetic context root with per-call interruptibility.</summary>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    public bool DispatchEvent(string type, Parameters parameters, bool interruptible) =>
        DispatchEventCore(type, parameters, interruptible);

    /// <summary>Dispatches an event by its registered ID at the synthetic context root.</summary>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    /// <exception cref="RmlException">The event ID is invalid or unregistered.</exception>
    [OverloadResolutionPriority(-2)]
    public bool DispatchEvent(int eventId, Parameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Ui.DispatchEventTo(RootElement.Id, eventId, parameters);
    }

    private bool DispatchEventCore(string type, Parameters parameters, bool? interruptible)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Ui.DispatchEventTo(RootElement.Id, type, parameters, interruptible, bubbles: false);
    }
}

public sealed partial class RmlElement
{
    /// <summary>Decides whether to continue an event while RmlUi is dispatching it.</summary>
    /// <remarks>Do not call RmlUi from this handler. Use <see cref="Subscribe(string, Action{RmlEvent}, bool)"/> for deferred DOM edits.</remarks>
    public IDisposable Intercept(string eventType, Func<RmlEvent, RmlEventPropagation> handler, bool capture = false) =>
        Ui.Listen(Id, "", eventType, handler, capture);

    /// <summary>Dispatches a named event with an optional string value, then drains managed listeners.</summary>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    public bool DispatchEvent(string type, string? value = null) => Ui.DispatchEventTo(Id, type, value);

    /// <summary>Dispatches named variant parameters, including decoration lists, then runs deferred handlers.</summary>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    [OverloadResolutionPriority(-1)]
    public bool DispatchEvent(string type, Parameters parameters) => DispatchEventCore(type, parameters, null, true);

    /// <summary>Dispatches named variant parameters with propagation options for this call.</summary>
    /// <param name="type">The native event type.</param>
    /// <param name="parameters">The named variant parameters to pass with the event.</param>
    /// <param name="interruptible">Whether a listener may stop this dispatch.</param>
    /// <param name="bubbles">Whether to deliver to bubble listeners on ancestor elements.</param>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    /// <remarks>The registered event type supplies the native default-action phases.</remarks>
    public bool DispatchEvent(string type, Parameters parameters, bool interruptible, bool bubbles = true) =>
        DispatchEventCore(type, parameters, interruptible, bubbles);

    /// <summary>Dispatches named variant parameters using an event ID registered in the current session.</summary>
    /// <param name="eventId">An ID from <see cref="RmlEvent.Id"/> or <see cref="RmlUi.RegisterEventType"/>.</param>
    /// <param name="parameters">The named variant parameters to pass with the event.</param>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    /// <exception cref="RmlException">The event ID is invalid or unregistered.</exception>
    [OverloadResolutionPriority(-2)]
    public bool DispatchEvent(int eventId, Parameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Ui.DispatchEventTo(Id, eventId, parameters);
    }

    private bool DispatchEventCore(string type, Parameters parameters, bool? interruptible, bool bubbles)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Ui.DispatchEventTo(Id, type, parameters, interruptible, bubbles);
    }
}

public sealed partial class RmlUi
{
    internal bool DispatchEventTo(long id, string type, string? value)
    {
        var result = Check(Native.DispatchEvent(id, EventTypeName(type), Text(value ?? ""), value is not null));
        DispatchEvents();
        return result != 0;
    }

    internal bool DispatchEventTo(long id, int eventId, Parameters parameters)
    {
        using var source = new GCHandle<Parameters>(parameters);
        var result = Check(Native.DispatchParametersById(id, eventId, (nuint)GCHandle<Parameters>.ToIntPtr(source)));
        DispatchEvents();
        return result != 0;
    }

    internal bool DispatchEventTo(long id, string type, Parameters parameters, bool? interruptible, bool bubbles)
    {
        type = EventTypeName(type);
        using var source = new GCHandle<Parameters>(parameters);
        var handle = (nuint)GCHandle<Parameters>.ToIntPtr(source);
        var result = Check(interruptible is bool canInterrupt
            ? Native.DispatchParametersWithFlags(id, type, handle, canInterrupt, bubbles)
            : Native.DispatchParameters(id, type, handle));
        DispatchEvents();
        return result != 0;
    }
}
