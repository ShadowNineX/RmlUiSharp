using System.Numerics;
using RmlUiSharp.Interop;
using Parameters = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace RmlUiSharp;

/// <summary>Prepares a synthetic native event and returns an owned snapshot of one projection and dispatch phase.</summary>
/// <remarks>Each build uses the session's event instancer and releases the temporary event before returning.
/// It invokes no event listeners or default actions. Use the builder on the target's session thread.
/// Byte and signed byte mouse coordinates are widened to integers for native projection.</remarks>
public sealed class RmlEventProjection
{
    private readonly RmlElement _target;
    private readonly string _type;
    private Dictionary<string, object?> _parameters = new(StringComparer.Ordinal);
    private RmlElement? _current;
    private RmlEventPhase _phase = RmlEventPhase.Target;

    internal RmlEventProjection(RmlElement target, string type) =>
        (_target, _current, _type) = (target, target, type);

    /// <summary>Replaces all parameters with a copy of the supplied values.</summary>
    /// <param name="parameters">Named values supported by the native variant bridge.</param>
    /// <returns>This event projection.</returns>
    public RmlEventProjection WithParameters(Parameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var snapshot = new Dictionary<string, object?>(parameters.Count, StringComparer.Ordinal);
        foreach (var (name, value) in parameters)
            snapshot.Add(RmlUi.Name(name), NormalizeCoordinate(name, value));
        _parameters = snapshot;
        return this;
    }

    /// <summary>Sets or replaces one named native variant parameter.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="value">A supported variant value or null.</param>
    /// <returns>This event projection.</returns>
    public RmlEventProjection WithParameter(string name, object? value)
    {
        _parameters[RmlUi.Name(name)] = NormalizeCoordinate(name, value);
        return this;
    }

    // Pinned Variant lacks byte/char to float conversions. Widen only the two coordinates.
    private static object? NormalizeCoordinate(string name, object? value) =>
        name is "mouse_x" or "mouse_y" ? value switch
        {
            byte number => (int)number,
            sbyte number => (int)number,
            _ => value
        } : value;

    /// <summary>Sets both native mouse parameters to the supplied unprojected screen coordinates.</summary>
    /// <param name="position">The finite position in context pixels before native element projection.</param>
    /// <returns>This event projection.</returns>
    public RmlEventProjection WithMousePosition(Vector2 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
            throw new ArgumentOutOfRangeException(nameof(position));
        _parameters["mouse_x"] = position.X;
        _parameters["mouse_y"] = position.Y;
        return this;
    }

    /// <summary>Selects the current element for mouse projection and the phase recorded in the snapshot.</summary>
    /// <param name="current">An attached element in the target document.</param>
    /// <param name="phase">The capture, target or bubble phase to record.</param>
    /// <returns>This event projection.</returns>
    public RmlEventProjection At(RmlElement current, RmlEventPhase phase = RmlEventPhase.Target)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (phase is not (RmlEventPhase.Capture or RmlEventPhase.Target or RmlEventPhase.Bubble))
            throw new ArgumentOutOfRangeException(nameof(phase));
        (_current, _phase) = (current, phase);
        return this;
    }

    /// <summary>Records the original screen coordinates with no current element and no dispatch phase.</summary>
    /// <returns>This event projection.</returns>
    public RmlEventProjection WithoutCurrentElement()
    {
        (_current, _phase) = (null, RmlEventPhase.None);
        return this;
    }

    /// <summary>Builds an owned event snapshot at the selected element and phase.</summary>
    /// <returns>The snapshot with both the original screen position and the native projected parameters.</returns>
    /// <remarks>Prepare layout and render transforms before building a projection. Mouse coordinates supplied by name
    /// must occur as a finite numeric pair. The default phase and current element describe the target.</remarks>
    public RmlEvent Build() => _target.ProjectEvent(_type, _current, _phase, _parameters);
}

public sealed partial class RmlElement
{
    /// <summary>Starts a synthetic event projection with this element as its target.</summary>
    /// <param name="type">A native event type. Register a custom type with <see cref="RmlUi.RegisterEventType"/> first.</param>
    /// <returns>A builder that can produce an event snapshot without running dispatch.</returns>
    public RmlEventProjection PrepareEvent(string type)
    {
        _document.Guard();
        return new(this, RmlUi.EventTypeName(type));
    }

    internal RmlEvent ProjectEvent(string type, RmlElement? current, RmlEventPhase phase, Parameters parameters)
    {
        var target = Id;
        if (current is not null && (current.Ui != Ui || current._document.Root.Id != _document.Root.Id))
            throw new ArgumentException("The current element must belong to the target document.", nameof(current));
        return Callbacks.ProjectEvent(Ui, target, current?.Id ?? 0, type, phase, parameters);
    }
}
