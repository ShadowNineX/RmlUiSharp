using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Describes a context before RmlUi assigns its initial dimensions.</summary>
/// <param name="Name">The requested native context name.</param>
/// <param name="HasTextInputHandler">Whether the native factory received a text-input handler.</param>
public readonly record struct RmlContextInstanceInfo(string Name, bool HasTextInputHandler);

/// <summary>Describes an event before native dispatch begins.</summary>
/// <param name="Type">The native event type name.</param>
/// <param name="Id">The native event identifier.</param>
/// <param name="TargetId">The target's document ID, or an empty string.</param>
/// <param name="TargetTag">The target's tag name.</param>
/// <param name="IsInterruptible">Whether listeners can stop propagation of the event.</param>
/// <param name="IsCustom">Whether the event uses a custom native identifier.</param>
/// <param name="Parameters">A snapshot of the event's supported typed parameters.</param>
public readonly record struct RmlEventInstanceInfo(string Type, int Id, string TargetId, string TargetTag, bool IsInterruptible,
    bool IsCustom, IReadOnlyDictionary<string, object?> Parameters);

/// <summary>Optional typed parameter changes and release behavior for one native event.</summary>
/// <param name="ParameterOverrides">Additions or replacements for a custom event. Mouse coordinates are reserved.</param>
/// <param name="Release">Releases resources after native destruction or if instancing fails after accepting this plan.</param>
public sealed record RmlEventInstancePlan(IReadOnlyDictionary<string, object?>? ParameterOverrides = null, Action? Release = null);

public sealed partial class RmlUi
{
    private Func<RmlContextInstanceInfo, Action?>? _contextInstanceFactory;
    private Func<RmlEventInstanceInfo, RmlEventInstancePlan?>? _eventInstanceFactory;
    private readonly Dictionary<ulong, Action> _nativeInstanceReleases = [];

    /// <summary>Registers a factory to observe native context construction and release.</summary>
    /// <param name="factory">Returns an optional release action for each context. Returning null creates the ordinary context.</param>
    /// <returns>This session.</returns>
    /// <remarks>Callbacks may also run for contexts created internally by RmlUi. They must not call back into RmlUi.
    /// A factory exception prevents native context creation. Release actions run after destruction, or after a native construction failure.</remarks>
    /// <exception cref="InvalidOperationException">A context instancer is already registered.</exception>
    public RmlUi RegisterContextInstancer(Func<RmlContextInstanceInfo, Action?> factory)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(factory);
        if (_contextInstanceFactory is not null) throw new InvalidOperationException("A context instancer is already registered.");
        Check(Native.RegisterContextInstancer(Callbacks.ContextInstanceCreateCallback, Callbacks.ContextInstanceReleaseCallback));
        _contextInstanceFactory = factory;
        return this;
    }

    /// <summary>Changes the managed factory used for future native context construction.</summary>
    /// <param name="factory">Returns an optional release action for each context.</param>
    /// <returns>This session.</returns>
    /// <remarks>Existing contexts retain the release action provided at their creation.</remarks>
    /// <exception cref="InvalidOperationException">No managed context instancer is registered.</exception>
    public RmlUi ReplaceContextInstancer(Func<RmlContextInstanceInfo, Action?> factory)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(factory);
        if (_contextInstanceFactory is null) throw new InvalidOperationException("No managed context instancer is registered.");
        _contextInstanceFactory = factory;
        return this;
    }

    /// <summary>Registers a factory to observe native event construction and customize parameters of custom events.</summary>
    /// <param name="factory">Describes the event's customization, or returns null for default native construction.</param>
    /// <returns>This session.</returns>
    /// <remarks>The callback runs before listeners receive the event. Factory and release callbacks must not call back into RmlUi.
    /// On a factory or parameter conversion error, native dispatch continues with the original event, then the managed operation reports the error.
    /// Deferred subscriptions queued by that native call are discarded, including when a release callback fails.</remarks>
    /// <exception cref="InvalidOperationException">An event instancer is already registered.</exception>
    public RmlUi RegisterEventInstancer(Func<RmlEventInstanceInfo, RmlEventInstancePlan?> factory)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(factory);
        if (_eventInstanceFactory is not null) throw new InvalidOperationException("An event instancer is already registered.");
        Check(Native.RegisterEventInstancer(Callbacks.EventInstanceCreateCallback, Callbacks.EventInstanceReleaseCallback));
        _eventInstanceFactory = factory;
        return this;
    }

    /// <summary>Changes the managed factory used for future native event construction.</summary>
    /// <param name="factory">Describes the event's customization, or returns null for default native construction.</param>
    /// <returns>This session.</returns>
    /// <remarks>Each event keeps the parameters and release action assigned at construction.</remarks>
    /// <exception cref="InvalidOperationException">No managed event instancer is registered.</exception>
    public RmlUi ReplaceEventInstancer(Func<RmlEventInstanceInfo, RmlEventInstancePlan?> factory)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(factory);
        if (_eventInstanceFactory is null) throw new InvalidOperationException("No managed event instancer is registered.");
        _eventInstanceFactory = factory;
        return this;
    }

    internal Action? InstanceContext(RmlContextInstanceInfo info) => _contextInstanceFactory?.Invoke(info);
    internal RmlEventInstancePlan? InstanceEvent(RmlEventInstanceInfo info) => _eventInstanceFactory?.Invoke(info);

    internal ulong TrackNativeInstanceRelease(Action? release)
    {
        if (release is null) return 0;
        var token = checked(++_nextToken);
        _nativeInstanceReleases.Add(token, release);
        return token;
    }

    internal void ReleaseNativeInstance(ulong token)
    {
        if (_nativeInstanceReleases.Remove(token, out var release)) release();
    }
}
