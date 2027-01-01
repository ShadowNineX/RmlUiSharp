using System.Buffers;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>One keyframe animation and its authored playback settings.</summary>
/// <param name="Name">The case-sensitive keyframe name. RmlUi accepts ASCII letters, digits, hyphens, and underscores.</param>
/// <param name="DurationSeconds">A finite positive duration in seconds.</param>
/// <param name="DelaySeconds">The authored delay in seconds. RmlUi accepts finite negative values and limits how far playback advances per update.</param>
/// <param name="Tween">The easing function. Callback tweens are retained by the session.</param>
/// <param name="Iterations">A positive iteration count, or -1 for infinite repetition.</param>
/// <param name="Alternate">Whether consecutive iterations alternate direction.</param>
/// <param name="Paused">Whether the declaration pauses the animation.</param>
public readonly record struct RmlAnimation(string Name, float DurationSeconds, float DelaySeconds, RmlTween Tween,
    int Iterations = 1, bool Alternate = false, bool Paused = false);

public sealed partial class RmlUi
{
    /// <summary>Creates an authored animation property for reuse with <see cref="RmlElement.SetStyle(RmlParsedProperty)"/>.</summary>
    /// <param name="entries">Animation settings in order. An empty span creates the native empty list for <c>animation: none</c>.</param>
    /// <returns>A session-owned property with its own copy of the entries. Dispose it after applying the property.</returns>
    /// <exception cref="ArgumentException">An entry has an empty name or a character outside the native keyframe identifier alphabet.</exception>
    /// <exception cref="RmlException">An entry has invalid timing or an invalid iteration count.</exception>
    public RmlParsedProperty CreateAnimationProperty(ReadOnlySpan<RmlAnimation> entries)
    {
        Guard();
        var data = new Native.AnimationAuthoringEntry[entries.Length];
        var names = new ArrayBufferWriter<byte>();
        TweenAuthoring? callbacks = null;
        try
        {
            for (var i = 0; i < data.Length; ++i)
            {
                var entry = entries[i];
                var name = entry.Name;
                if (string.IsNullOrEmpty(name))
                    throw new ArgumentException("Animation names must be nonempty @keyframes identifiers.", nameof(entries));

                var offset = names.WrittenCount;
                var bytes = names.GetSpan(name.Length);
                for (var j = 0; j < name.Length; ++j)
                {
                    var value = name[j];
                    if (!char.IsAsciiLetterOrDigit(value) && value != '-' && value != '_')
                        throw new ArgumentException("Animation names may contain only ASCII letters, digits, hyphens, and underscores.", nameof(entries));
                    bytes[j] = (byte)value;
                }
                names.Advance(name.Length);
                data[i] = new(offset, name.Length, entry.DurationSeconds, entry.DelaySeconds, entry.Iterations,
                    entry.Tween.Incoming, entry.Tween.Outgoing, entry.Alternate ? 1 : 0, entry.Paused ? 1 : 0);
                if (entry.Tween.Easing is { } easing)
                    (callbacks ??= new(this, data.Length)).Set(i, easing);
            }

            using var transfer = new StyleTransfer();
            var handle = callbacks is null
                ? Native.CreateAnimationProperty(data, (nuint)data.Length, names.WrittenSpan, (nuint)names.WrittenCount,
                    transfer.Destination)
                : Native.CreateAnimationPropertyWithTweens(data, (nuint)data.Length, names.WrittenSpan, (nuint)names.WrittenCount,
                    callbacks.Addresses, (nuint)callbacks.Addresses.Length, transfer.Destination);
            if (!TryAdoptParsedProperty(RmlPropertyId.Animation, handle, transfer, out var property))
                throw new RmlException("RmlUi did not create the animation property.");
            callbacks?.Commit();
            return property;
        }
        finally { callbacks?.Dispose(); }
    }
}
