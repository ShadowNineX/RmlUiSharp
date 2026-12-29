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
    /// <summary>Gets a snapshot of named values. Engine-owned handles and unsupported types appear as null.</summary>
    public Parameters Parameters { get; init; } = ReadOnlyDictionary<string, object?>.Empty;
}

public sealed partial class RmlContext
{
    /// <summary>Listens at the root of this context. Handlers run after dispatch and can edit the DOM.</summary>
    public IDisposable Subscribe(string eventType, Action<RmlEvent> handler, bool capture = false)
    {
        Guard();
        return Ui.Listen(0, Name, eventType, handler, capture);
    }

    /// <summary>Decides whether to continue an event during native dispatch at the context root.</summary>
    /// <remarks>Use capture to intercept the event before it reaches its target. Do not call RmlUi from the handler.</remarks>
    public IDisposable Intercept(string eventType, Func<RmlEvent, RmlEventPropagation> handler, bool capture = false)
    {
        Guard();
        return Ui.Listen(0, Name, eventType, handler, capture);
    }
}

public sealed partial class RmlElement
{
    /// <summary>Decides whether to continue an event while RmlUi is dispatching it.</summary>
    /// <remarks>Do not call RmlUi from this handler. Use <see cref="Subscribe"/> for deferred DOM edits.</remarks>
    public IDisposable Intercept(string eventType, Func<RmlEvent, RmlEventPropagation> handler, bool capture = false) =>
        Ui.Listen(Id, "", eventType, handler, capture);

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

    private bool DispatchEventCore(string type, Parameters parameters, bool? interruptible, bool bubbles)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        using var source = new GCHandle<Parameters>(parameters);
        var id = Id;
        type = RmlUi.Name(type);
        var handle = (nuint)GCHandle<Parameters>.ToIntPtr(source);
        var result = Ui.Check(interruptible is bool canInterrupt
            ? Native.DispatchParametersWithFlags(id, type, handle, canInterrupt, bubbles)
            : Native.DispatchParameters(id, type, handle));
        Ui.DispatchEvents();
        return result != 0;
    }
}
