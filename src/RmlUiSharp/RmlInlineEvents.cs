using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Describes a native inline event attribute when RmlUi creates its listener.</summary>
/// <param name="Value">The attribute value, such as a command name.</param>
/// <param name="TagName">The tag of the element declaring the handler.</param>
/// <param name="ElementId">The ID of the element at instancing time, or an empty string.</param>
public readonly record struct RmlInlineEventListenerContext(string Value, string TagName, string ElementId);

/// <summary>Receives synchronous notifications from one native inline event listener.</summary>
/// <remarks>Callbacks run on the session's owning thread. They must not call back into RmlUi.</remarks>
public interface IRmlInlineEventListener
{
    /// <summary>Runs after the native listener is attached to its element.</summary>
    void OnAttach() { }

    /// <summary>Processes the event snapshot during native dispatch.</summary>
    /// <param name="eventData">The event at the current phase of native dispatch.</param>
    /// <returns>Whether native propagation should continue.</returns>
    RmlEventPropagation ProcessEvent(RmlEvent eventData);

    /// <summary>Runs when the listener is detached, including on element destruction.</summary>
    void OnDetach() { }
}

public sealed partial class RmlUi
{
    private readonly Dictionary<ulong, IRmlInlineEventListener> _inlineEventListeners = [];
    private Func<RmlInlineEventListenerContext, IRmlInlineEventListener?>? _inlineEventListenerFactory;

    /// <summary>Registers a factory for native inline event handlers such as <c>onclick</c>.</summary>
    /// <param name="factory">Creates a listener from the attribute and element snapshot, or returns null to ignore it.</param>
    /// <returns>This session.</returns>
    /// <remarks>
    /// Register once before loading documents with inline handlers. The factory also applies to handlers subsequently set
    /// on existing elements. Inline handler values are passed as text. Lua uses the same native registration slot.
    /// The factory and listener callbacks must not call back into RmlUi.
    /// </remarks>
    /// <exception cref="InvalidOperationException">A factory is already registered, or Lua is enabled.</exception>
    public RmlUi RegisterEventListenerInstancer(Func<RmlInlineEventListenerContext, IRmlInlineEventListener?> factory)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(factory);
        if (_plugins.Contains("Lua"))
            throw new InvalidOperationException("Lua already owns the native inline event listener instancer.");
        if (_inlineEventListenerFactory is not null)
            throw new InvalidOperationException("An inline event listener instancer is already registered.");

        Check(Native.RegisterInlineEventInstancer(Callbacks.InlineEventCreateCallback, Callbacks.InlineEventNotifyCallback,
            Callbacks.InlineEventProcessCallback));
        _inlineEventListenerFactory = factory;
        return this;
    }

    /// <summary>Replaces the managed factory used to create native inline event listeners.</summary>
    /// <param name="factory">Creates a listener from the attribute and element snapshot, or returns null to ignore it.</param>
    /// <returns>This session.</returns>
    /// <remarks>The replacement applies to future listener instancing, including inline attributes changed on existing
    /// elements. Previously attached listeners keep receiving events until RmlUi detaches them.</remarks>
    /// <exception cref="InvalidOperationException">No managed inline listener factory is registered.</exception>
    public RmlUi ReplaceEventListenerInstancer(Func<RmlInlineEventListenerContext, IRmlInlineEventListener?> factory)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(factory);
        if (_inlineEventListenerFactory is null)
            throw new InvalidOperationException("No managed inline event listener instancer is registered.");

        _inlineEventListenerFactory = factory;
        return this;
    }

    internal ulong CreateInlineEventListener(RmlInlineEventListenerContext context)
    {
        if (_inlineEventListenerFactory?.Invoke(context) is not { } listener) return 0;
        var token = checked(++_nextToken);
        _inlineEventListeners.Add(token, listener);
        return token;
    }

    internal void AttachInlineEventListener(ulong token) => _inlineEventListeners[token].OnAttach();

    internal void ReleaseInlineEventListener(ulong token, bool attached)
    {
        if (_inlineEventListeners.Remove(token, out var listener) && attached)
            listener.OnDetach();
    }

    internal RmlEventPropagation ProcessInlineEvent(ulong token, RmlEvent eventData)
    {
        var result = _inlineEventListeners[token].ProcessEvent(eventData);
        return Enum.IsDefined(result) ? result : throw new InvalidOperationException("Invalid propagation choice.");
    }
}
