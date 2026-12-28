using System.Numerics;

namespace RmlUiSharp;

public static partial class RmlMath
{
    /// <summary>Returns the single-precision length of a two-component vector.</summary>
    public static float Magnitude(Vector2 value) => SquareRoot(SquaredMagnitude(value));

    /// <summary>Returns the single-precision length of a three-component vector.</summary>
    public static float Magnitude(Vector3 value) => SquareRoot(SquaredMagnitude(value));

    /// <summary>Returns the single-precision length of a four-component vector.</summary>
    public static float Magnitude(Vector4 value) => SquareRoot(SquaredMagnitude(value));

    /// <summary>Returns the single-precision square root of the integer vector's squared length.</summary>
    /// <exception cref="OverflowException">The squared length exceeds the range of <see cref="int"/>.</exception>
    public static float Magnitude((int X, int Y) value) => SquareRoot(SquaredMagnitude(value));

    /// <inheritdoc cref="Magnitude(ValueTuple{int, int})"/>
    public static float Magnitude((int X, int Y, int Z) value) => SquareRoot(SquaredMagnitude(value));

    /// <inheritdoc cref="Magnitude(ValueTuple{int, int})"/>
    public static float Magnitude((int X, int Y, int Z, int W) value) => SquareRoot(SquaredMagnitude(value));

    /// <summary>Returns the sum of the squared vector components in single precision.</summary>
    public static float SquaredMagnitude(Vector2 value) => DotProduct(value, value);

    /// <inheritdoc cref="SquaredMagnitude(Vector2)"/>
    public static float SquaredMagnitude(Vector3 value) => DotProduct(value, value);

    /// <inheritdoc cref="SquaredMagnitude(Vector2)"/>
    public static float SquaredMagnitude(Vector4 value) => DotProduct(value, value);

    /// <summary>Returns the sum of the squared integer vector components.</summary>
    /// <exception cref="OverflowException">An intermediate product or sum exceeds the range of <see cref="int"/>.</exception>
    public static int SquaredMagnitude((int X, int Y) value) => DotProduct(value, value);

    /// <inheritdoc cref="SquaredMagnitude(ValueTuple{int, int})"/>
    public static int SquaredMagnitude((int X, int Y, int Z) value) => DotProduct(value, value);

    /// <inheritdoc cref="SquaredMagnitude(ValueTuple{int, int})"/>
    public static int SquaredMagnitude((int X, int Y, int Z, int W) value) => DotProduct(value, value);

    /// <summary>Divides the vector by its length. RmlUi preserves the original vector if its length is below 0.0001.</summary>
    public static Vector2 Normalize(Vector2 value)
    {
        float magnitude = Magnitude(value);
        return IsCloseToZero(magnitude) ? value : value / magnitude;
    }

    /// <inheritdoc cref="Normalize(Vector2)"/>
    public static Vector3 Normalize(Vector3 value)
    {
        float magnitude = Magnitude(value);
        return IsCloseToZero(magnitude) ? value : value / magnitude;
    }

    /// <inheritdoc cref="Normalize(Vector2)"/>
    public static Vector4 Normalize(Vector4 value)
    {
        float magnitude = Magnitude(value);
        return IsCloseToZero(magnitude) ? value : value / magnitude;
    }

    /// <summary>Rounds each component to the nearest integer, with ties toward positive infinity.</summary>
    public static Vector2 Round(Vector2 value) => new(Round(value.X), Round(value.Y));

    /// <summary>Returns the given integer components unchanged.</summary>
    public static (int X, int Y) Round((int X, int Y) value) => value;

    /// <summary>Returns the sum of the products of corresponding vector components, in component order.</summary>
    public static float DotProduct(Vector2 left, Vector2 right) => left.X * right.X + left.Y * right.Y;

    /// <inheritdoc cref="DotProduct(Vector2, Vector2)"/>
    public static float DotProduct(Vector3 left, Vector3 right) =>
        left.X * right.X + left.Y * right.Y + left.Z * right.Z;

    /// <inheritdoc cref="DotProduct(Vector2, Vector2)"/>
    public static float DotProduct(Vector4 left, Vector4 right) =>
        left.X * right.X + left.Y * right.Y + left.Z * right.Z + left.W * right.W;

    /// <summary>Returns the sum of the products of corresponding integer components, in component order.</summary>
    /// <exception cref="OverflowException">An intermediate product or sum exceeds the range of <see cref="int"/>.</exception>
    public static int DotProduct((int X, int Y) left, (int X, int Y) right) =>
        checked(left.X * right.X + left.Y * right.Y);

    /// <inheritdoc cref="DotProduct(ValueTuple{int, int}, ValueTuple{int, int})"/>
    public static int DotProduct((int X, int Y, int Z) left, (int X, int Y, int Z) right) =>
        checked(left.X * right.X + left.Y * right.Y + left.Z * right.Z);

    /// <inheritdoc cref="DotProduct(ValueTuple{int, int}, ValueTuple{int, int})"/>
    public static int DotProduct((int X, int Y, int Z, int W) left, (int X, int Y, int Z, int W) right) =>
        checked(left.X * right.X + left.Y * right.Y + left.Z * right.Z + left.W * right.W);

    /// <summary>Rotates the XY components about the origin by the supplied angle in radians.</summary>
    public static Vector2 Rotate(Vector2 value, float radians)
    {
        (float sin, float cos) = MathF.SinCos(radians);
        return new(cos * value.X - sin * value.Y, sin * value.X + cos * value.Y);
    }

    /// <summary>Rotates the integer XY components in single precision and truncates each result toward zero.</summary>
    /// <exception cref="OverflowException">A result is nonfinite or falls outside the range of <see cref="int"/>.</exception>
    public static (int X, int Y) Rotate((int X, int Y) value, float radians)
    {
        Vector2 rotated = Rotate(new Vector2(value.X, value.Y), radians);
        return (checked((int)rotated.X), checked((int)rotated.Y));
    }

    /// <summary>Returns the right-handed cross product of the two vectors in operand order.</summary>
    public static Vector3 CrossProduct(Vector3 left, Vector3 right) => Vector3.Cross(left, right);

    /// <summary>Returns the right-handed cross product of the two integer vectors in operand order.</summary>
    /// <exception cref="OverflowException">An intermediate product or difference exceeds the range of <see cref="int"/>.</exception>
    public static (int X, int Y, int Z) CrossProduct((int X, int Y, int Z) left, (int X, int Y, int Z) right) =>
        checked((left.Y * right.Z - left.Z * right.Y, left.Z * right.X - left.X * right.Z, left.X * right.Y - left.Y * right.X));

    /// <summary>Divides the first three components by W, following IEEE 754 division when W is zero.</summary>
    public static Vector3 PerspectiveDivide(Vector4 value) => new(value.X / value.W, value.Y / value.W, value.Z / value.W);

    /// <summary>Divides the first three integer components by W and truncates each quotient toward zero.</summary>
    /// <exception cref="DivideByZeroException">The W component is zero.</exception>
    /// <exception cref="OverflowException">A quotient exceeds the range of <see cref="int"/>.</exception>
    public static (int X, int Y, int Z) PerspectiveDivide((int X, int Y, int Z, int W) value) =>
        (value.X / value.W, value.Y / value.W, value.Z / value.W);
}
