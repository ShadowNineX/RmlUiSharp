using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A native RmlUi easing function for animation segments or standalone evaluation.</summary>
/// <remarks>The default value is the identity function. A new parameterless instance uses RmlUi's linear-out curve.</remarks>
public readonly record struct RmlTween
{
    private const int Callback = 12;
    internal int Incoming { get; }
    internal int Outgoing { get; }
    internal Func<float, float>? Easing { get; }

    /// <summary>Creates RmlUi's default linear-out tween.</summary>
    public RmlTween() : this(RmlTweenCurve.Linear) { }

    /// <summary>Applies a built-in easing curve in the selected direction.</summary>
    /// <param name="curve">The native easing function.</param>
    /// <param name="direction">Which parts of the segment to ease.</param>
    public RmlTween(RmlTweenCurve curve, RmlTweenDirection direction = RmlTweenDirection.Out)
        : this(Validate(curve, nameof(curve)), direction, null) { }

    /// <summary>Uses different curves to ease into and out of a segment.</summary>
    /// <param name="incoming">Curve applied during the first half.</param>
    /// <param name="outgoing">Curve applied in reverse during the second half.</param>
    public RmlTween(RmlTweenCurve incoming, RmlTweenCurve outgoing)
        : this(Validate(incoming, nameof(incoming)), Validate(outgoing, nameof(outgoing)), null) { }

    /// <summary>Creates a custom tween from a managed easing function.</summary>
    /// <param name="easing">Maps progress from zero to one to a finite value. Overshoot is allowed.</param>
    /// <param name="direction">Direction applied by the native tween.</param>
    /// <remarks>Native animations and transitions retain the delegate until session disposal. Reuse delegates and avoid
    /// re-entering the UI from them.</remarks>
    public RmlTween(Func<float, float> easing, RmlTweenDirection direction = RmlTweenDirection.In)
        : this(Callback, direction, easing ?? throw new ArgumentNullException(nameof(easing))) { }

    private RmlTween(int curve, RmlTweenDirection direction, Func<float, float>? easing)
    {
        if (!Enum.IsDefined(direction)) throw new ArgumentOutOfRangeException(nameof(direction));
        Incoming = direction == RmlTweenDirection.Out ? 0 : curve;
        Outgoing = direction == RmlTweenDirection.In ? 0 : curve;
        Easing = easing;
    }

    private RmlTween(int incoming, int outgoing, Func<float, float>? easing) =>
        (Incoming, Outgoing, Easing) = (incoming, outgoing, easing);

    private static int Validate(RmlTweenCurve curve, string name) =>
        Enum.IsDefined(curve) ? (int)curve : throw new ArgumentOutOfRangeException(name);

    /// <summary>Returns a copy with the incoming and outgoing curves exchanged.</summary>
    public RmlTween Reverse() => new(Outgoing, Incoming, Easing);

    /// <summary>Evaluates this tween using RmlUi. An active UI session is optional.</summary>
    /// <param name="progress">Normalized progress in the closed interval from zero to one.</param>
    /// <returns>The eased value, which may overshoot the interval.</returns>
    public float Evaluate(float progress)
    {
        if (!float.IsFinite(progress) || progress is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(progress));
        var callback = Easing is null ? null : new TweenCallback(Easing, null);
        var status = Native.EvaluateTween(Incoming, Outgoing, callback?.Address ?? 0, progress, out var value);
        GC.KeepAlive(callback);
        callback?.Error?.Throw();
        return status < 0 ? throw new RmlException(Native.ReadOutput()) : value;
    }

    /// <summary>Returns RmlUi's canonical name for the selected easing curves and direction.</summary>
    public override string ToString() => Native.TweenName(Incoming, Outgoing) < 0
        ? throw new RmlException(Native.ReadOutput())
        : Native.ReadOutput();
}

// Rml::Tween stores a bare float (*)(float), with no callback context or destruction hook.
internal sealed class TweenCallback
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate float NativeEasing(float progress);

    private readonly NativeEasing _thunk;
    internal nint Address { get; }
    internal ExceptionDispatchInfo? Error { get; private set; }

    internal TweenCallback(Func<float, float> easing, RmlUi? ui)
    {
        _thunk = Invoke;
        Address = Marshal.GetFunctionPointerForDelegate(_thunk);

        float Invoke(float progress)
        {
            try
            {
                if (ui is null) return Call(progress);
                using var scope = ui.EnterCallback();
                return Call(progress);
            }
            catch (Exception error)
            {
                if (ui is null) Error ??= ExceptionDispatchInfo.Capture(error);
                else ui.Capture(error);
                return progress;
            }
        }

        float Call(float progress)
        {
            var result = easing(progress);
            return float.IsFinite(result) ? result : throw new InvalidOperationException("The tween returned a non-finite value.");
        }
    }
}

public sealed partial class RmlUi
{
    private readonly Dictionary<Func<float, float>, TweenCallback> _tweens = [];

    internal nint RetainTween(Func<float, float>? easing) => easing is null ? 0 : GetOrAddTween(easing).Address;

    private TweenCallback GetOrAddTween(Func<float, float> easing, List<Func<float, float>>? added = null)
    {
        if (!_tweens.TryGetValue(easing, out var callback))
        {
            callback = new(easing, this);
            added?.Add(easing);
            _tweens.Add(easing, callback);
        }
        return callback;
    }

    private sealed class TweenAuthoring(RmlUi ui, int count) : IDisposable
    {
        private readonly List<Func<float, float>> _added = [];

        internal nuint[] Addresses { get; } = new nuint[count];

        internal void Set(int index, Func<float, float> easing) =>
            Addresses[index] = (nuint)ui.GetOrAddTween(easing, _added).Address;

        // A successful property and its native copies can outlive every original property handle.
        internal void Commit() => _added.Clear();

        public void Dispose()
        {
            foreach (var easing in _added)
                ui._tweens.Remove(easing);
        }
    }
}
