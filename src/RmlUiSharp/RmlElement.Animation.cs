using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Built-in RmlUi animation easing curves.</summary>
public enum RmlTweenCurve
{
    /// <summary>Leaves this direction uneased.</summary>
    None,
    /// <summary>Overshoots the endpoint.</summary>
    Back = 1,
    /// <summary>Bounces near the endpoint.</summary>
    Bounce,
    /// <summary>Follows a circular curve.</summary>
    Circular,
    /// <summary>Uses a cubic curve.</summary>
    Cubic,
    /// <summary>Oscillates near the endpoint.</summary>
    Elastic,
    /// <summary>Uses an exponential curve.</summary>
    Exponential,
    /// <summary>Changes at a constant rate.</summary>
    Linear,
    /// <summary>Uses a quadratic curve.</summary>
    Quadratic,
    /// <summary>Uses a fourth-power curve.</summary>
    Quartic,
    /// <summary>Uses a fifth-power curve.</summary>
    Quintic,
    /// <summary>Uses a sinusoidal curve.</summary>
    Sine
}

/// <summary>Direction in which an easing curve is applied.</summary>
public enum RmlTweenDirection
{
    /// <summary>Ease into motion.</summary>
    In = 1,
    /// <summary>Ease out of motion.</summary>
    Out = 2,
    /// <summary>Ease both into and out of motion.</summary>
    InOut = 3
}

public sealed partial class RmlElement
{
    /// <summary>Starts or replaces an animation of a style property.</summary>
    /// <param name="property">The RCSS property name.</param>
    /// <param name="target">The target value in RCSS syntax.</param>
    /// <param name="duration">Positive duration of the first segment.</param>
    /// <param name="curve">Built-in easing curve.</param>
    /// <param name="direction">Easing direction.</param>
    /// <param name="iterations">Positive iteration count, or -1 to repeat indefinitely.</param>
    /// <param name="alternate">Reverse direction on alternating iterations.</param>
    /// <param name="delay">Delay before starting. A negative delay requests a start in the past.</param>
    /// <param name="start">Optional RCSS starting value. Null uses the current property.</param>
    /// <returns>Whether RmlUi accepted the animation.</returns>
    public bool Animate(string property, string target, TimeSpan duration, RmlTweenCurve curve = RmlTweenCurve.Linear,
        RmlTweenDirection direction = RmlTweenDirection.Out, int iterations = 1, bool alternate = true,
        TimeSpan delay = default, string? start = null) =>
        AnimateCore(property, target, duration, new(curve, direction), iterations, alternate, delay, start, false);

    /// <summary>Starts or replaces an animation using a custom or mixed easing function.</summary>
    /// <param name="property">The RCSS property name.</param>
    /// <param name="target">The target value in RCSS syntax.</param>
    /// <param name="duration">Positive duration of the first segment.</param>
    /// <param name="tween">The easing function for the first segment.</param>
    /// <param name="iterations">Positive iteration count, or -1 to repeat indefinitely.</param>
    /// <param name="alternate">Reverse direction on alternating iterations.</param>
    /// <param name="delay">Delay before starting. Negative values start in the past.</param>
    /// <param name="start">Explicit starting value in RCSS syntax, or null for the current property.</param>
    /// <returns>Whether RmlUi accepted the animation.</returns>
    public bool Animate(string property, string target, TimeSpan duration, RmlTween tween,
        int iterations = 1, bool alternate = true, TimeSpan delay = default, string? start = null) =>
        AnimateCore(property, target, duration, tween, iterations, alternate, delay, start, false);

    /// <summary>Adds a segment to an existing animation of the property.</summary>
    /// <param name="property">The RCSS property with a running animation.</param>
    /// <param name="target">The target value in RCSS syntax.</param>
    /// <param name="duration">The positive duration of the new segment.</param>
    /// <param name="curve">Built-in easing curve.</param>
    /// <param name="direction">Easing direction.</param>
    /// <returns>True when RmlUi accepted the key. Returns false if no matching animation exists.</returns>
    public bool AddAnimationKey(string property, string target, TimeSpan duration, RmlTweenCurve curve = RmlTweenCurve.Linear,
        RmlTweenDirection direction = RmlTweenDirection.Out) =>
        AnimateCore(property, target, duration, new(curve, direction), 1, true, default, null, true);

    /// <summary>Appends a segment using a custom or mixed easing function.</summary>
    /// <param name="property">The property with a running animation.</param>
    /// <param name="target">The target value in RCSS syntax.</param>
    /// <param name="duration">The positive duration of the new segment.</param>
    /// <param name="tween">The easing function for this segment.</param>
    /// <returns>Whether RmlUi accepted the key.</returns>
    public bool AddAnimationKey(string property, string target, TimeSpan duration, RmlTween tween) =>
        AnimateCore(property, target, duration, tween, 1, true, default, null, true);

    /// <summary>Animates a property by ID using native values parsed by the current session.</summary>
    /// <param name="target">The target property and value.</param>
    /// <param name="duration">Positive duration of the first segment.</param>
    /// <param name="tween">Easing function, or the identity function by default.</param>
    /// <param name="iterations">Positive iteration count, or -1 to repeat indefinitely.</param>
    /// <param name="alternate">Reverse direction on alternating iterations.</param>
    /// <param name="delay">Delay before starting. Negative values start in the past.</param>
    /// <param name="start">Starting value for the same property, or null for the current value.</param>
    /// <returns>Whether the animation was accepted.</returns>
    public bool Animate(RmlParsedProperty target, TimeSpan duration, RmlTween tween = default, int iterations = 1,
        bool alternate = true, TimeSpan delay = default, RmlParsedProperty? start = null) =>
        AnimateParsed(target, duration, tween, iterations, alternate, delay, start, false);

    /// <summary>Appends an animation segment using a previously parsed property value.</summary>
    /// <param name="target">The target property and value.</param>
    /// <param name="duration">Positive duration of the new segment.</param>
    /// <param name="tween">Easing function, or the identity function by default.</param>
    /// <returns>Whether RmlUi appended this segment to a running animation.</returns>
    public bool AddAnimationKey(RmlParsedProperty target, TimeSpan duration, RmlTween tween = default) =>
        AnimateParsed(target, duration, tween, 1, true, default, null, true);

    private bool AnimateParsed(RmlParsedProperty target, TimeSpan duration, RmlTween tween,
        int iterations, bool alternate, TimeSpan delay, RmlParsedProperty? start, bool key)
    {
        var id = Id;
        ArgumentNullException.ThrowIfNull(target);
        ValidateAnimation(duration, iterations);
        var targetHandle = target.GetHandle(Ui);
        var startHandle = start?.GetHandle(Ui) ?? 0;
        if (start is not null && start.Id != target.Id)
            throw new ArgumentException("The starting and target values must describe the same property.", nameof(start));
        return Ui.Check(Native.AnimateParsedProperty(id, targetHandle, startHandle, (float)duration.TotalSeconds,
            tween.Incoming, tween.Outgoing, Ui.RetainTween(tween.Easing), iterations, alternate, (float)delay.TotalSeconds, key)) != 0;
    }

    private bool AnimateCore(string property, string target, TimeSpan duration, RmlTween tween,
        int iterations, bool alternate, TimeSpan delay, string? start, bool key)
    {
        var id = Id;
        ValidateAnimation(duration, iterations);
        return Ui.Check(Native.AnimateProperty(id, RmlUi.Name(property), RmlUi.Text(target), (float)duration.TotalSeconds,
            tween.Incoming, tween.Outgoing, Ui.RetainTween(tween.Easing), iterations, alternate, (float)delay.TotalSeconds,
            start is null ? "" : RmlUi.Text(start), start is not null, key)) != 0;
    }

    private static void ValidateAnimation(TimeSpan duration, int iterations)
    {
        if (duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(duration));
        if (iterations != -1 && iterations <= 0) throw new ArgumentOutOfRangeException(nameof(iterations));
    }
}
