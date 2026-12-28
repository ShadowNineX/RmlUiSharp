using System.Text;

namespace RmlUiSharp;

public readonly partial record struct RmlClip
{
    /// <summary>Creates a zero-area rectangle at the given position.</summary>
    public static RmlClip FromPosition((int X, int Y) position) => new(position.X, position.Y, 0, 0);

    /// <summary>Creates a rectangle from a position and a size.</summary>
    /// <exception cref="OverflowException">A resulting corner falls outside the range of <see cref="int"/>.</exception>
    public static RmlClip FromPositionSize((int X, int Y) position, (int Width, int Height) size) =>
        FromCorners(position, (checked(position.X + size.Width), checked(position.Y + size.Height)));

    /// <summary>Creates a rectangle of the supplied size at the origin.</summary>
    public static RmlClip FromSize((int Width, int Height) size) => new(0, 0, size.Width, size.Height);

    /// <summary>Creates a rectangle from its corners, preserving the supplied corner order.</summary>
    /// <exception cref="OverflowException">A resulting size falls outside the range of <see cref="int"/>.</exception>
    public static RmlClip FromCorners((int X, int Y) topLeft, (int X, int Y) bottomRight) =>
        new(topLeft.X, topLeft.Y, checked(bottomRight.X - topLeft.X), checked(bottomRight.Y - topLeft.Y));

    /// <summary>Creates RmlUi's invalid rectangle sentinel with corners at (0, 0) and (-1, -1).</summary>
    public static RmlClip MakeInvalid() => new(0, 0, -1, -1);

    /// <summary>Gets the top-left position.</summary>
    public (int X, int Y) Position => (X, Y);

    /// <summary>Gets the width and height.</summary>
    public (int Width, int Height) Size => (Width, Height);

    /// <summary>Gets the left edge.</summary>
    public int Left => X;

    /// <summary>Gets the top edge.</summary>
    public int Top => Y;

    /// <summary>Gets the right edge.</summary>
    /// <exception cref="OverflowException">The edge falls outside the range of <see cref="int"/>.</exception>
    public int Right => checked(X + Width);

    /// <summary>Gets the bottom edge.</summary>
    /// <exception cref="OverflowException">The edge falls outside the range of <see cref="int"/>.</exception>
    public int Bottom => checked(Y + Height);

    /// <summary>Gets the top-left corner.</summary>
    public (int X, int Y) TopLeft => Position;

    /// <summary>Gets the top-right corner.</summary>
    public (int X, int Y) TopRight => (Right, Top);

    /// <summary>Gets the bottom-right corner.</summary>
    public (int X, int Y) BottomRight => (Right, Bottom);

    /// <summary>Gets the bottom-left corner.</summary>
    public (int X, int Y) BottomLeft => (Left, Bottom);

    /// <summary>Gets the midpoint using integer division toward zero and widened intermediate sums.</summary>
    public (int X, int Y) Center => ((int)(((long)Left + Right) / 2), (int)(((long)Top + Bottom) / 2));

    /// <summary>Gets whether both corners fit in <see cref="int"/> and are ordered from top left to bottom right.</summary>
    public bool IsValid => Width >= 0 && Height >= 0 &&
        (long)X + Width <= int.MaxValue && (long)Y + Height <= int.MaxValue;

    /// <summary>Extends all four edges by the same amount. Negative values contract the rectangle.</summary>
    public RmlClip Extend(int amount) => Extend((amount, amount));

    /// <summary>Extends opposing edges equally by each component of the supplied amount.</summary>
    public RmlClip Extend((int X, int Y) amount) => Extend(amount, amount);

    /// <summary>Subtracts the first offset from the top-left corner and adds the second to the bottom-right corner.</summary>
    public RmlClip Extend((int X, int Y) topLeft, (int X, int Y) bottomRight) => FromCorners(
        (checked(Left - topLeft.X), checked(Top - topLeft.Y)),
        (checked(Right + bottomRight.X), checked(Bottom + bottomRight.Y)));

    /// <summary>Moves both corners by the supplied offset.</summary>
    public RmlClip Translate((int X, int Y) offset) => FromCorners(
        (checked(Left + offset.X), checked(Top + offset.Y)),
        (checked(Right + offset.X), checked(Bottom + offset.Y)));

    /// <summary>Returns the rectangle whose corners include the given point.</summary>
    public RmlClip Join((int X, int Y) point) =>
        FromCorners(RmlMath.Min(TopLeft, point), RmlMath.Max(BottomRight, point));

    /// <summary>Returns the rectangle formed from the lesser top-left and greater bottom-right corners.</summary>
    public RmlClip Join(RmlClip other) =>
        FromCorners(RmlMath.Min(TopLeft, other.TopLeft), RmlMath.Max(BottomRight, other.BottomRight));

    /// <summary>Intersects valid rectangles, clamping each disjoint axis to zero extent at the greater starting edge.</summary>
    /// <exception cref="InvalidOperationException">The current rectangle is invalid.</exception>
    /// <exception cref="ArgumentException"><paramref name="other"/> is invalid.</exception>
    public RmlClip Intersect(RmlClip other)
    {
        if (!IsValid) throw new InvalidOperationException("The current rectangle is invalid.");
        if (!other.IsValid) throw new ArgumentException("The other rectangle is invalid.", nameof(other));
        var topLeft = RmlMath.Max(TopLeft, other.TopLeft);
        return FromCorners(topLeft, RmlMath.Max(topLeft, RmlMath.Min(BottomRight, other.BottomRight)));
    }

    /// <summary>Intersects valid rectangles or returns the current rectangle if either operand is invalid.</summary>
    public RmlClip IntersectIfValid(RmlClip other) => IsValid && other.IsValid ? Intersect(other) : this;

    /// <summary>Compares opposing edges strictly, excluding rectangles that only touch at their boundaries.</summary>
    public bool Intersects(RmlClip other) =>
        Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

    /// <summary>Tests whether a point lies within or on the edges of this rectangle.</summary>
    public bool Contains((int X, int Y) point) =>
        point.X >= Left && point.X <= Right && point.Y >= Top && point.Y <= Bottom;

    /// <summary>Converts each corner to single precision before constructing floating-point bounds.</summary>
    public static explicit operator RmlBounds(RmlClip rectangle) =>
        RmlBounds.FromCorners(new(rectangle.Left, rectangle.Top), new(rectangle.Right, rectangle.Bottom));

    // Keep record formatting tied to the stored values so it remains safe for diagnostics.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("X = ").Append(X).Append(", Y = ").Append(Y)
            .Append(", Width = ").Append(Width).Append(", Height = ").Append(Height);
        return true;
    }
}
