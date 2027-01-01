using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>One easing and timing definition for an authored transition.</summary>
/// <param name="PropertyId">A registered target property, or Invalid for an all-mode transition.</param>
/// <param name="DurationSeconds">A finite positive duration in seconds.</param>
/// <param name="DelaySeconds">A finite delay in seconds. Negative values start the transition partway through.</param>
/// <param name="Tween">The easing function. Callback tweens are retained by the session.</param>
/// <param name="ReverseAdjustmentFactor">The reversal factor from zero to one.</param>
public readonly record struct RmlTransition(RmlPropertyId PropertyId, float DurationSeconds, float DelaySeconds,
    RmlTween Tween, float ReverseAdjustmentFactor = 0);

public sealed partial class RmlUi
{
    /// <summary>Creates an authored transition property for reuse with <see cref="RmlElement.SetStyle(RmlParsedProperty)"/>.</summary>
    /// <param name="mode">None uses no entries, All uses one entry with an invalid property ID, and ListedProperties uses registered property IDs.</param>
    /// <param name="entries">Transition settings in their desired order. The property owns a copy of the entries.</param>
    /// <returns>A session-owned property to dispose after applying it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mode is not recognized.</exception>
    /// <exception cref="RmlException">The entry count, target, or timing is invalid.</exception>
    public RmlParsedProperty CreateTransitionProperty(RmlComputedTransitionMode mode, ReadOnlySpan<RmlTransition> entries)
    {
        Guard();
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));

        var data = new Native.TransitionAuthoringEntry[entries.Length];
        TweenAuthoring? callbacks = null;
        try
        {
            for (var i = 0; i < data.Length; ++i)
            {
                var entry = entries[i];
                data[i] = new((int)entry.PropertyId, entry.DurationSeconds, entry.DelaySeconds, entry.ReverseAdjustmentFactor,
                    entry.Tween.Incoming, entry.Tween.Outgoing);
                if (entry.Tween.Easing is { } easing)
                    (callbacks ??= new(this, data.Length)).Set(i, easing);
            }

            using var transfer = new StyleTransfer();
            var handle = callbacks is null
                ? Native.CreateTransitionProperty(mode, data, (nuint)data.Length, transfer.Destination)
                : Native.CreateTransitionPropertyWithTweens(mode, data, (nuint)data.Length, callbacks.Addresses,
                    (nuint)callbacks.Addresses.Length, transfer.Destination);
            if (!TryAdoptParsedProperty(RmlPropertyId.Transition, handle, transfer, out var property))
                throw new RmlException("RmlUi did not create the transition property.");
            callbacks?.Commit();
            return property;
        }
        finally { callbacks?.Dispose(); }
    }
}
