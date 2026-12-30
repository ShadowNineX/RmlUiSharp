using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Decides how native event dispatch continues using its callback-time endpoints.</summary>
/// <param name="eventData">The owned event snapshot.</param>
/// <param name="endpoints">The target and current element during the callback.</param>
/// <returns>The propagation decision to apply after the callback returns.</returns>
public delegate RmlEventPropagation RmlEventEndpointHandler(RmlEvent eventData, scoped RmlEventEndpoints endpoints);

/// <summary>Read-only identity and metadata of one native event endpoint during a synchronous handler.</summary>
public readonly ref struct RmlEventEndpoint
{
    private readonly RmlContext? _context;
    private readonly Callbacks.EventEndpointView _view;
    private readonly string? _elementId;
    private readonly ulong _scope;

    internal RmlEventEndpoint(RmlContext context, Callbacks.EventEndpointView view, string elementId, ulong scope)
    {
        _context = context;
        _view = view;
        _elementId = view.IsAvailable ? elementId : null;
        _scope = scope;
    }

    /// <summary>Gets whether native dispatch supplied an endpoint.</summary>
    public bool IsAvailable => _view.IsAvailable;

    /// <summary>Gets whether the endpoint is the synthetic context root.</summary>
    public bool IsContextRoot => _view.Handle == RmlContext.ContextRootHandle;

    /// <summary>Gets the endpoint's event-time ID, or an empty string when unnamed or unavailable.</summary>
    public string ElementId => _elementId ?? string.Empty;

    /// <summary>Gets the native tag of the inspected element, or an empty string when unavailable.</summary>
    public string TagName
    {
        get { GuardInspection(); return _view.TagName; }
    }

    /// <summary>Gets whether the element had the focus pseudo-class when the endpoint was obtained. False when unavailable.</summary>
    /// <remarks>This reads the captured <c>:focus</c> state. During focus or blur, the native default
    /// action may still change that state after the listener returns.</remarks>
    public bool HasFocusPseudoClass => _view.HasFocusPseudoClass;

    /// <summary>Reads the element's live native parent during this callback.</summary>
    /// <param name="parent">The parent for read-only inspection within the callback, or an unavailable endpoint.</param>
    /// <returns>Whether an available element has a parent.</returns>
    /// <remarks>The synthetic context root can be the parent of a document root. This follows the current DOM
    /// at the time of the call, which can differ from the route that native dispatch collected earlier.</remarks>
    public bool TryGetParent(out RmlEventEndpoint parent)
    {
        GuardInspection();
        if (_view.TryGetParent(out var view, out var elementId))
        {
            parent = new(_context!, view, elementId, _scope);
            return true;
        }
        parent = default;
        return false;
    }

    /// <summary>Checks whether the endpoint has the given CSS class during this callback.</summary>
    /// <param name="name">The class name without a leading period.</param>
    /// <returns>Whether the class is set. Returns false if the endpoint is unavailable.</returns>
    public bool HasClass(string name)
    {
        GuardInspection();
        return _view.HasClass(name, pseudo: false);
    }

    /// <summary>Checks whether the endpoint has the given pseudo-class during this callback.</summary>
    /// <param name="name">The pseudo-class name without a leading colon.</param>
    /// <returns>Whether the pseudo-class is set. Returns false if the endpoint is unavailable.</returns>
    public bool HasPseudoClass(string name)
    {
        GuardInspection();
        return _view.HasClass(name, pseudo: true);
    }

    /// <summary>Copies an attribute's stored value during this callback.</summary>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The owned value. Empty variants and unsupported native types appear as null.</param>
    /// <returns>Whether the attribute exists. Returns false if the endpoint is unavailable.</returns>
    public bool TryGetAttribute(string name, out object? value)
    {
        GuardInspection();
        return _view.TryGetAttribute(name, out value);
    }

    private void GuardInspection()
    {
        if (IsAvailable) _context!.Ui.GuardEventEndpoint(_scope);
    }

    /// <summary>Checks whether a previously obtained element reference identifies this endpoint.</summary>
    /// <param name="element">The previously obtained document or detached element reference to compare.</param>
    /// <returns>Whether both refer to the same native element in this context.</returns>
    public bool Matches(RmlElement? element) =>
        _view.Handle > 0 && element is not null && element.HasElementIdentity(_context, _view.Handle);

    /// <summary>Compares this element with another element inspected during the callback.</summary>
    /// <param name="other">The other endpoint to compare.</param>
    /// <returns>Whether both identify the same available element or context root.</returns>
    public bool IsSameElement(scoped RmlEventEndpoint other) =>
        _scope == other._scope && ReferenceEquals(_context, other._context) && _view.IsSameElement(other._view);
}

/// <summary>The target and current element at a synchronous listener's dispatch level.</summary>
public readonly ref struct RmlEventEndpoints
{
    internal RmlEventEndpoints(RmlContext context, RmlEvent eventData,
        Callbacks.EventEndpointView target, Callbacks.EventEndpointView current, ulong scope)
    {
        Target = new(context, target, eventData.TargetId, scope);
        CurrentTarget = new(context, current, eventData.CurrentTargetId, scope);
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
    /// <param name="handler">Receives the owned event snapshot and inspects endpoints during native dispatch.</param>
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
    internal bool HasElementIdentity(RmlContext? context, long handle) =>
        _id == handle && ReferenceEquals(_document.Context, context);

    /// <summary>Decides whether to continue an event using callback-time endpoint identity at this element.</summary>
    /// <param name="eventType">Registered native event type.</param>
    /// <param name="handler">Receives the owned event snapshot and inspects endpoints during native dispatch.</param>
    /// <param name="capture">Whether to listen during native capture.</param>
    /// <returns>A subscription that removes the listener when disposed.</returns>
    /// <remarks>Obtain any element references before the callback. Other RmlUi operations remain unavailable inside it.</remarks>
    public IDisposable InterceptWithEndpoints(string eventType, RmlEventEndpointHandler handler, bool capture = false) =>
        Ui.InterceptWithEndpoints(Id, OwnerContext, eventType, handler, capture, _owner);
}
