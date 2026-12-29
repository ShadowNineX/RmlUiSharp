using System.Collections.ObjectModel;
using System.Runtime.InteropServices;

namespace RmlUiSharp;

/// <summary>An owned snapshot of one parsed RCSS decorator or mask-image declaration.</summary>
/// <param name="TypeOrName">The decorator type or the name of a referenced <c>@decorator</c> rule.</param>
/// <param name="IsNamedReference">Whether the declaration points to a named rule in the stylesheet.</param>
/// <param name="PaintArea">The explicit paint area, or null when the declaration uses the property default.</param>
/// <param name="Arguments">Parsed arguments keyed by local IDs. A named reference has no inline arguments.</param>
public sealed record RmlDecoratorDeclaration(string TypeOrName, bool IsNamedReference, RmlBoxArea? PaintArea,
    RmlLocalPropertySnapshot Arguments);

/// <summary>An owned snapshot of one parsed RCSS filter declaration.</summary>
/// <param name="Type">The filter type.</param>
/// <param name="Arguments">Parsed arguments keyed by local IDs.</param>
public sealed record RmlFilterDeclaration(string Type, RmlLocalPropertySnapshot Arguments);

/// <summary>One gradient stop in an RmlUi variant with a unit-bearing position.</summary>
/// <param name="Position">The stored position and unit. An unknown unit denotes an unspecified position in RCSS.</param>
/// <param name="PremultipliedColor">The stop color as premultiplied RGBA8.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlStyleColorStop(RmlNumericValue Position, RmlColor PremultipliedColor);

/// <summary>An owned, ordered snapshot of an RmlUi color-stop list that can also be supplied as a variant value.</summary>
public sealed class RmlColorStopList : ReadOnlyCollection<RmlStyleColorStop>
{
    /// <summary>Copies the supplied gradient stops into an immutable list.</summary>
    /// <param name="stops">The stops in native order.</param>
    public RmlColorStopList(IEnumerable<RmlStyleColorStop> stops) : this(Copy(stops)) { }

    // The interop layer passes a freshly copied array.
    internal RmlColorStopList(RmlStyleColorStop[] stops) : base(stops) { }

    internal ReadOnlySpan<RmlStyleColorStop> Span => (RmlStyleColorStop[])Items;

    private static RmlStyleColorStop[] Copy(IEnumerable<RmlStyleColorStop> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        var copy = stops.ToArray();
        foreach (var stop in copy) stop.Position.Validate();
        return copy;
    }
}

/// <summary>One box shadow in an RmlUi variant or an RCSS box-shadow property.</summary>
/// <param name="PremultipliedColor">The color as premultiplied RGBA8.</param>
/// <param name="OffsetX">Horizontal offset with its original unit.</param>
/// <param name="OffsetY">Vertical offset with its original unit.</param>
/// <param name="BlurRadius">Blur radius with its original unit.</param>
/// <param name="SpreadDistance">Spread distance with its original unit.</param>
/// <param name="IsInset">Whether the shadow is inset.</param>
public readonly record struct RmlBoxShadow(RmlColor PremultipliedColor, RmlNumericValue OffsetX, RmlNumericValue OffsetY,
    RmlNumericValue BlurRadius, RmlNumericValue SpreadDistance, bool IsInset = false);

/// <summary>An owned, ordered snapshot of an RmlUi box-shadow list that can also be supplied as a variant value.</summary>
public sealed class RmlBoxShadowList : ReadOnlyCollection<RmlBoxShadow>
{
    /// <summary>Copies the supplied box shadows into an immutable list.</summary>
    /// <param name="shadows">The shadows in native order.</param>
    public RmlBoxShadowList(IEnumerable<RmlBoxShadow> shadows) : this(Copy(shadows)) { }

    // The interop layer passes a freshly copied array.
    internal RmlBoxShadowList(RmlBoxShadow[] shadows) : base(shadows) { }

    private static RmlBoxShadow[] Copy(IEnumerable<RmlBoxShadow> shadows)
    {
        ArgumentNullException.ThrowIfNull(shadows);
        var copy = shadows.ToArray();
        foreach (var shadow in copy)
        {
            shadow.OffsetX.Validate();
            shadow.OffsetY.Validate();
            shadow.BlurRadius.Validate();
            shadow.SpreadDistance.Validate();
        }
        return copy;
    }
}
