namespace RmlUiSharp;

/// <summary>Decides how native event dispatch continues using its callback-time endpoints.</summary>
/// <param name="eventData">The owned event snapshot.</param>
/// <param name="endpoints">The target and current element during the callback.</param>
/// <returns>The propagation decision to apply after the callback returns.</returns>
public delegate RmlEventPropagation RmlEventEndpointHandler(RmlEvent eventData, scoped RmlEventEndpoints endpoints);

/// <summary>Read-only identity and ID of one native event endpoint during a synchronous handler.</summary>
public readonly ref struct RmlEventEndpoint
{
    private readonly RmlContext? _context;
    private readonly long _handle;
    private readonly string? _elementId;

    internal RmlEventEndpoint(RmlContext context, long handle, string elementId)
    {
        _context = context;
        _handle = handle;
        _elementId = handle == 0 ? null : elementId;
    }

    /// <summary>Gets whether native dispatch supplied an endpoint.</summary>
    public bool IsAvailable => _handle != 0;

    /// <summary>Gets whether the endpoint is the synthetic context root.</summary>
    public bool IsContextRoot => _handle == RmlContext.ContextRootHandle;

    /// <summary>Gets the endpoint's event-time ID, or an empty string when unnamed or unavailable.</summary>
    public string ElementId => _elementId ?? string.Empty;

    /// <summary>Checks whether a previously obtained element reference identifies this endpoint.</summary>
    /// <param name="element">The previously obtained document or detached element reference to compare.</param>
    /// <returns>Whether both refer to the same native element in this context.</returns>
    public bool Matches(RmlElement? element) =>
        _handle > 0 && element is not null && element.HasEventEndpointHandle(_context, _handle);

    /// <summary>Compares this endpoint with another endpoint from the callback.</summary>
    /// <param name="other">The other endpoint to compare.</param>
    /// <returns>Whether both identify the same available element or context root.</returns>
    public bool IsSameElement(scoped RmlEventEndpoint other) =>
        _handle != 0 && _handle == other._handle && ReferenceEquals(_context, other._context);
}

/// <summary>The target and current element at a synchronous listener's dispatch level.</summary>
public readonly ref struct RmlEventEndpoints
{
    internal RmlEventEndpoints(RmlContext context, RmlEvent eventData, long target, long current)
    {
        Target = new(context, target, eventData.TargetId);
        CurrentTarget = new(context, current, eventData.CurrentTargetId);
    }

    /// <summary>Gets the element on which dispatch began.</summary>
    public RmlEventEndpoint Target { get; }

    /// <summary>Gets the element whose listeners native dispatch is running.</summary>
    public RmlEventEndpoint CurrentTarget { get; }
}

public sealed partial class RmlContext
{
    /// <summary>Decides whether to continue an event using callback-time endpoint identity at the context root.</summary>
    /// <param name="eventType">Registered native event type.</param>
    /// <param name="handler">Receives the owned event snapshot and compares endpoints during native dispatch.</param>
    /// <param name="capture">Whether to listen during native capture.</param>
    /// <returns>A subscription that removes the listener when disposed.</returns>
    /// <remarks>Obtain any element references before the callback. Other RmlUi operations remain unavailable inside it.</remarks>
    public IDisposable InterceptWithEndpoints(string eventType, RmlEventEndpointHandler handler, bool capture = false)
    {
        Guard();
        return Ui.InterceptWithEndpoints(0, this, eventType, handler, capture);
    }
}

public sealed partial class RmlElement
{
    internal bool HasEventEndpointHandle(RmlContext? context, long handle) =>
        _id == handle && ReferenceEquals(_document.Context, context);

    /// <summary>Decides whether to continue an event using callback-time endpoint identity at this element.</summary>
    /// <param name="eventType">Registered native event type.</param>
    /// <param name="handler">Receives the owned event snapshot and compares endpoints during native dispatch.</param>
    /// <param name="capture">Whether to listen during native capture.</param>
    /// <returns>A subscription that removes the listener when disposed.</returns>
    /// <remarks>Obtain any element references before the callback. Other RmlUi operations remain unavailable inside it.</remarks>
    public IDisposable InterceptWithEndpoints(string eventType, RmlEventEndpointHandler handler, bool capture = false) =>
        Ui.InterceptWithEndpoints(Id, OwnerContext, eventType, handler, capture);
}
