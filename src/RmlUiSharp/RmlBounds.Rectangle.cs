using System.Numerics;
using System.Text;

namespace RmlUiSharp;

public readonly partial record struct RmlBounds
{
    /// <summary>Creates zero-area bounds at the given position.</summary>
    public static RmlBounds FromPosition(Vector2 position) => FromCorners(position, position);

    /// <summary>Creates bounds from a position and a size using RmlUi's single-precision edge arithmetic.</summary>
    public static RmlBounds FromPositionSize(Vector2 position, Vector2 size) => FromCorners(position, position + size);

    /// <summary>Creates bounds of the supplied size at the origin.</summary>
    public static RmlBounds FromSize(Vector2 size) => FromCorners(Vector2.Zero, size);

    /// <summary>Creates bounds from their corners, preserving the supplied corner order.</summary>
    /// <exception cref="OverflowException">A corner is nonfinite, or the float size cannot preserve the supplied corners.</exception>
    public static RmlBounds FromCorners(Vector2 topLeft, Vector2 bottomRight) =>
        new(topLeft.X, topLeft.Y, GetExtent(topLeft.X, bottomRight.X), GetExtent(topLeft.Y, bottomRight.Y));

    /// <summary>Creates RmlUi's invalid rectangle sentinel with corners at (0, 0) and (-1, -1).</summary>
    public static RmlBounds MakeInvalid() => new(0, 0, -1, -1);

    /// <summary>Gets the top-left position.</summary>
    public Vector2 Position => new(X, Y);

    /// <summary>Gets the stored width and height.</summary>
    public Vector2 Size => new(Width, Height);

    /// <summary>Gets the left edge.</summary>
    public float Left => X;

    /// <summary>Gets the top edge.</summary>
    public float Top => Y;

    /// <summary>Gets the right edge.</summary>
    /// <exception cref="OverflowException">The edge is nonfinite.</exception>
    public float Right => Finite(X + Width);

    /// <summary>Gets the bottom edge.</summary>
    /// <exception cref="OverflowException">The edge is nonfinite.</exception>
    public float Bottom => Finite(Y + Height);

    /// <summary>Gets the top-left corner.</summary>
    public Vector2 TopLeft => Position;

    /// <summary>Gets the top-right corner.</summary>
    public Vector2 TopRight => new(Right, Top);

    /// <summary>Gets the bottom-right corner.</summary>
    public Vector2 BottomRight => new(Right, Bottom);

    /// <summary>Gets the bottom-left corner.</summary>
    public Vector2 BottomLeft => new(Left, Bottom);

    /// <summary>Gets the midpoint between the two corners.</summary>
    /// <remarks>The sum is widened if single-precision addition would overflow.</remarks>
    public Vector2 Center => new(Average(Finite(Left), Right), Average(Finite(Top), Bottom));

    /// <summary>Gets whether both corners are finite and ordered from top left to bottom right.</summary>
    public bool IsValid
    {
        get
        {
            var right = X + Width;
            var bottom = Y + Height;
            return float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(right) && float.IsFinite(bottom) &&
                X <= right && Y <= bottom;
        }
    }

    /// <summary>Extends all four edges by the same amount. Negative values contract the bounds.</summary>
    public RmlBounds Extend(float amount) => Extend(new Vector2(amount));

    /// <summary>Extends opposing edges equally by each component of the supplied amount.</summary>
    public RmlBounds Extend(Vector2 amount) => Extend(amount, amount);

    /// <summary>Subtracts the first offset from the top-left corner and adds the second to the bottom-right corner.</summary>
    public RmlBounds Extend(Vector2 topLeft, Vector2 bottomRight) =>
        FromCorners(TopLeft - topLeft, BottomRight + bottomRight);

    /// <summary>Moves both corners by the supplied offset.</summary>
    public RmlBounds Translate(Vector2 offset) => FromCorners(TopLeft + offset, BottomRight + offset);

    /// <summary>Returns the bounds whose corners include the given point.</summary>
    public RmlBounds Join(Vector2 point) => FromCorners(
        RmlMath.Min(new Vector2(Finite(Left), Finite(Top)), new Vector2(Finite(point.X), Finite(point.Y))),
        RmlMath.Max(BottomRight, point));

    /// <summary>Returns the bounds formed from the lesser top-left and greater bottom-right corners.</summary>
    public RmlBounds Join(RmlBounds other) => FromCorners(
        RmlMath.Min(new Vector2(Finite(Left), Finite(Top)), new Vector2(Finite(other.Left), Finite(other.Top))),
        RmlMath.Max(BottomRight, other.BottomRight));

    /// <summary>Intersects two valid bounds, clamping each disjoint axis to zero extent at the greater starting edge.</summary>
    /// <exception cref="InvalidOperationException">The current bounds are invalid.</exception>
    /// <exception cref="ArgumentException"><paramref name="other"/> is invalid.</exception>
    public RmlBounds Intersect(RmlBounds other)
    {
        if (!IsValid) throw new InvalidOperationException("The current bounds are invalid.");
        if (!other.IsValid) throw new ArgumentException("The other bounds are invalid.", nameof(other));
        var topLeft = RmlMath.Max(TopLeft, other.TopLeft);
        return FromCorners(topLeft, RmlMath.Max(topLeft, RmlMath.Min(BottomRight, other.BottomRight)));
    }

    /// <summary>Intersects valid bounds or returns the current bounds if either operand is invalid.</summary>
    public RmlBounds IntersectIfValid(RmlBounds other) => IsValid && other.IsValid ? Intersect(other) : this;

    /// <summary>Compares opposing edges strictly, excluding rectangles that only touch at their boundaries.</summary>
    public bool Intersects(RmlBounds other) =>
        Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

    /// <summary>Tests whether a point lies within or on the edges of these bounds.</summary>
    public bool Contains(Vector2 point) =>
        point.X >= Left && point.X <= Right && point.Y >= Top && point.Y <= Bottom;

    /// <summary>Truncates each corner toward zero and creates an integer rectangle from those corners.</summary>
    /// <exception cref="OverflowException">A resulting integer corner or size falls outside the range of <see cref="int"/>.</exception>
    public static explicit operator RmlClip(RmlBounds bounds) => RmlClip.FromCorners(
        (checked((int)bounds.Left), checked((int)bounds.Top)), (checked((int)bounds.Right), checked((int)bounds.Bottom)));

    // Keep record formatting tied to the stored values so it remains safe for diagnostics.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("X = ").Append(X).Append(", Y = ").Append(Y)
            .Append(", Width = ").Append(Width).Append(", Height = ").Append(Height);
        return true;
    }

    private static float GetExtent(float start, float end)
    {
        var extent = Finite(end - start);
        // Even a one-ULP shift can change inclusive edge containment. Require an exact round trip.
        if (!(start + extent).Equals(end))
            throw new OverflowException("The rectangle size cannot preserve its corners in single precision.");
        return extent;
    }

    private static float Finite(float value) =>
        float.IsFinite(value) ? value : throw new OverflowException("The rectangle coordinate or size is nonfinite.");

    private static float Average(float first, float second)
    {
        var sum = first + second;
        return float.IsFinite(sum) ? sum * 0.5f : (float)(((double)first + second) * 0.5);
    }
}
