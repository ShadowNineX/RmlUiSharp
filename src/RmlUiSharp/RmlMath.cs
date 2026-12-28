using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>RmlUi 6.3 math, color interpolation, and pixel-grid helpers.</summary>
public static partial class RmlMath
{
    /// <summary>The single-precision value of pi used by RmlUi.</summary>
    public const float Pi = 3.141592653f;

    /// <summary>Returns the greater operand, or <paramref name="right"/> if <paramref name="left"/> is not greater.</summary>
    public static T Max<T>(T left, T right) where T : IComparisonOperators<T, T, bool> =>
        left > right ? left : right;

    /// <summary>Returns the lesser operand, or <paramref name="right"/> if <paramref name="left"/> is not less.</summary>
    public static T Min<T>(T left, T right) where T : IComparisonOperators<T, T, bool> =>
        left < right ? left : right;

    /// <summary>Checks the lower bound first and the upper bound second, using RmlUi's ordered comparisons.</summary>
    public static T Clamp<T>(T value, T minimum, T maximum) where T : IComparisonOperators<T, T, bool> =>
        value < minimum ? minimum : value > maximum ? maximum : value;

    /// <summary>Returns the component-wise maximum of two vectors.</summary>
    public static Vector2 Max(Vector2 left, Vector2 right) => new(Max(left.X, right.X), Max(left.Y, right.Y));

    /// <summary>Returns the component-wise minimum of two vectors.</summary>
    public static Vector2 Min(Vector2 left, Vector2 right) => new(Min(left.X, right.X), Min(left.Y, right.Y));

    /// <summary>Clamps each vector component, checking its lower bound first.</summary>
    public static Vector2 Clamp(Vector2 value, Vector2 minimum, Vector2 maximum) =>
        new(Clamp(value.X, minimum.X, maximum.X), Clamp(value.Y, minimum.Y, maximum.Y));

    /// <summary>Returns the component-wise maximum of two integer vectors.</summary>
    public static (int X, int Y) Max((int X, int Y) left, (int X, int Y) right) =>
        (Max(left.X, right.X), Max(left.Y, right.Y));

    /// <summary>Returns the component-wise minimum of two integer vectors.</summary>
    public static (int X, int Y) Min((int X, int Y) left, (int X, int Y) right) =>
        (Min(left.X, right.X), Min(left.Y, right.Y));

    /// <summary>Clamps each integer vector component, checking its lower bound first.</summary>
    public static (int X, int Y) Clamp((int X, int Y) value, (int X, int Y) minimum, (int X, int Y) maximum) =>
        (Clamp(value.X, minimum.X, maximum.X), Clamp(value.Y, minimum.Y, maximum.Y));

    /// <summary>Linearly interpolates using <c>left * (1 - amount) + right * amount</c>.</summary>
    /// <param name="amount">The interpolation weight. Values outside zero through one extrapolate.</param>
    /// <param name="left">The value at zero.</param>
    /// <param name="right">The value at one.</param>
    public static float Lerp(float amount, float left, float right) => left * (1f - amount) + right * amount;

    /// <summary>Linearly interpolates double-precision values with a single-precision weight.</summary>
    public static double Lerp(float amount, double left, double right) => left * (1f - amount) + right * amount;

    /// <summary>Linearly interpolates integers in single precision and truncates the result toward zero.</summary>
    /// <exception cref="OverflowException">The interpolated value is nonfinite or falls outside the range of <see cref="int"/>.</exception>
    public static int Lerp(float amount, int left, int right) => checked((int)Lerp(amount, (float)left, right));

    /// <summary>Linearly interpolates two vectors with a single-precision weight.</summary>
    public static Vector2 Lerp(float amount, Vector2 left, Vector2 right) => left * (1f - amount) + right * amount;

    /// <summary>Linearly interpolates two vectors with a single-precision weight.</summary>
    public static Vector3 Lerp(float amount, Vector3 left, Vector3 right) => left * (1f - amount) + right * amount;

    /// <summary>Linearly interpolates two vectors with a single-precision weight.</summary>
    public static Vector4 Lerp(float amount, Vector4 left, Vector4 right) => left * (1f - amount) + right * amount;

    /// <summary>Linearly interpolates all four floating-point color channels.</summary>
    public static RmlColorF Lerp(float amount, RmlColorF left, RmlColorF right) =>
        new(Lerp(amount, left.Red, right.Red), Lerp(amount, left.Green, right.Green),
            Lerp(amount, left.Blue, right.Blue), Lerp(amount, left.Alpha, right.Alpha));

    /// <summary>Linearly interpolates premultiplied byte colors and rounds each channel to the nearest byte.</summary>
    /// <param name="amount">A finite interpolation weight from zero through one.</param>
    /// <param name="left">The premultiplied color at zero.</param>
    /// <param name="right">The premultiplied color at one.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is outside zero through one or is NaN.</exception>
    public static RmlColor RoundedLerp(float amount, RmlColor left, RmlColor right)
    {
        if (!(amount >= 0f && amount <= 1f))
            throw new ArgumentOutOfRangeException(nameof(amount));
        return new(InterpolateChannel(amount, left.Red, right.Red), InterpolateChannel(amount, left.Green, right.Green),
            InterpolateChannel(amount, left.Blue, right.Blue), InterpolateChannel(amount, left.Alpha, right.Alpha));
    }

    private static byte InterpolateChannel(float amount, float left, float right) =>
        (byte)RoundToInteger(Lerp(amount, left, right));

    /// <summary>Checks whether the absolute value is strictly less than 0.0001.</summary>
    public static bool IsCloseToZero(float value) => Absolute(value) < 0.0001f;

    /// <summary>Returns the absolute value of a single-precision value.</summary>
    public static float Absolute(float value) => MathF.Abs(value);

    /// <summary>Returns the absolute value of an integer.</summary>
    /// <exception cref="OverflowException"><paramref name="value"/> is <see cref="int.MinValue"/>.</exception>
    public static int Absolute(int value) => Math.Abs(value);

    /// <summary>Returns the absolute value of each vector component.</summary>
    public static Vector2 Absolute(Vector2 value) => new(Absolute(value.X), Absolute(value.Y));

    /// <summary>Returns the cosine of an angle in radians.</summary>
    public static float Cos(float angle) => MathF.Cos(angle);

    /// <summary>Returns the inverse cosine in radians.</summary>
    public static float ACos(float value) => MathF.Acos(value);

    /// <summary>Returns the sine of an angle in radians.</summary>
    public static float Sin(float angle) => MathF.Sin(angle);

    /// <summary>Returns the inverse sine in radians.</summary>
    public static float ASin(float value) => MathF.Asin(value);

    /// <summary>Returns the tangent of an angle in radians.</summary>
    public static float Tan(float angle) => MathF.Tan(angle);

    /// <summary>Returns the angle of the vector (<c>x</c>, <c>y</c>) in radians.</summary>
    public static float ATan2(float y, float x) => MathF.Atan2(y, x);

    /// <summary>Raises the base of the natural logarithm to the supplied power.</summary>
    public static float Exp(float value) => MathF.Exp(value);

    /// <summary>Returns the integer base-two logarithm with zero for inputs less than two.</summary>
    public static int Log2(int value) => value > 1 ? BitOperations.Log2((uint)value) : 0;

    /// <summary>Converts radians to degrees.</summary>
    public static float RadiansToDegrees(float angle) => angle * (180f / Pi);

    /// <summary>Converts degrees to radians.</summary>
    public static float DegreesToRadians(float angle) => angle * (Pi / 180f);

    /// <summary>Reduces an angle modulo two pi and adds two pi to negative remainders.</summary>
    public static float NormaliseAngle(float angle)
    {
        var remainder = angle % (2f * Pi);
        return remainder < 0f ? remainder + 2f * Pi : remainder;
    }

    /// <summary>Returns the square root of the supplied value.</summary>
    public static float SquareRoot(float value) => MathF.Sqrt(value);

    /// <summary>Rounds a single-precision value using RmlUi's floor of the value plus one half.</summary>
    public static float Round(float value) => MathF.Floor(value + 0.5f);

    /// <summary>Rounds a double-precision value using RmlUi's floor of the value plus one half.</summary>
    public static double Round(double value) => Math.Floor(value + 0.5);

    /// <summary>Rounds toward positive infinity.</summary>
    public static float RoundUp(float value) => MathF.Ceiling(value);

    /// <summary>Rounds toward negative infinity.</summary>
    public static float RoundDown(float value) => MathF.Floor(value);

    /// <summary>Rounds to an integer, resolving midpoint ties away from zero.</summary>
    /// <exception cref="OverflowException">The rounded value is nonfinite or outside the range of <see cref="int"/>.</exception>
    public static int RoundToInteger(float value) => checked((int)(value > 0f ? value + 0.5f : value - 0.5f));

    /// <summary>Rounds toward positive infinity and converts the result to an integer.</summary>
    /// <exception cref="OverflowException">The rounded value is nonfinite or outside the range of <see cref="int"/>.</exception>
    public static int RoundUpToInteger(float value) => checked((int)RoundUp(value));

    /// <summary>Rounds toward negative infinity and converts the result to an integer.</summary>
    /// <exception cref="OverflowException">The rounded value is nonfinite or outside the range of <see cref="int"/>.</exception>
    public static int RoundDownToInteger(float value) => checked((int)RoundDown(value));

    /// <summary>Splits a number into fractional and integral parts, preserving the input sign on each part.</summary>
    /// <param name="value">The value to split.</param>
    /// <returns>The fractional part and the integral part truncated toward zero.</returns>
    public static (float Fraction, float Integral) DecomposeFractionalIntegral(float value)
    {
        var integral = MathF.Truncate(value);
        var fraction = float.IsInfinity(value) ? 0f : value - integral;
        return (MathF.CopySign(fraction, value), integral);
    }

    /// <summary>Snaps the two edges of a line segment to whole pixels.</summary>
    /// <returns>The rounded position and the width between the two rounded edges.</returns>
    public static (float Position, float Width) SnapToPixelGrid(float position, float width)
    {
        var snapped = Round(position);
        return (snapped, Round(position + width) - snapped);
    }

    /// <summary>Snaps the four edges of a rectangle to whole pixels.</summary>
    /// <returns>The rounded position and the size between rounded edges.</returns>
    public static (Vector2 Position, Vector2 Size) SnapToPixelGrid(Vector2 position, Vector2 size)
    {
        var (x, width) = SnapToPixelGrid(position.X, size.X);
        var (y, height) = SnapToPixelGrid(position.Y, size.Y);
        return (new(x, y), new(width, height));
    }

    /// <summary>Snaps the four edges of a rectangle to whole pixels.</summary>
    public static RmlBounds SnapToPixelGrid(RmlBounds bounds)
    {
        var (x, width) = SnapToPixelGrid(bounds.X, bounds.Width);
        var (y, height) = SnapToPixelGrid(bounds.Y, bounds.Height);
        return new(x, y, width, height);
    }

    /// <summary>Rounds the top-left corner down and bottom-right corner up to cover the original rectangle.</summary>
    /// <returns>The expanded position and size.</returns>
    public static (Vector2 Position, Vector2 Size) ExpandToPixelGrid(Vector2 position, Vector2 size)
    {
        var origin = new Vector2(RoundDown(position.X), RoundDown(position.Y));
        var edge = position + size;
        return (origin, new Vector2(RoundUp(edge.X), RoundUp(edge.Y)) - origin);
    }

    /// <summary>Rounds the top-left corner down and bottom-right corner up to cover the original rectangle.</summary>
    public static RmlBounds ExpandToPixelGrid(RmlBounds bounds)
    {
        var (position, size) = ExpandToPixelGrid(new(bounds.X, bounds.Y), new(bounds.Width, bounds.Height));
        return new(position.X, position.Y, size.X, size.Y);
    }

    /// <summary>Returns the smallest power of two greater than or equal to a positive integer, or zero for zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The input is negative or the result would exceed <see cref="int.MaxValue"/>.</exception>
    public static int ToPowerOfTwo(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1 << 30);
        return (int)BitOperations.RoundUpToPowerOf2((uint)value);
    }

    /// <summary>Returns the value of an ASCII hexadecimal digit or minus one for other characters.</summary>
    public static int HexToDecimal(char digit) => digit switch
    {
        >= '0' and <= '9' => digit - '0',
        >= 'A' and <= 'F' => digit - 'A' + 10,
        >= 'a' and <= 'f' => digit - 'a' + 10,
        _ => -1,
    };

    /// <summary>Uses the native C runtime's random sequence to generate a value from zero through <paramref name="maximum"/>.</summary>
    /// <param name="maximum">A finite nonnegative upper bound, which the native implementation can return.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is negative or nonfinite.</exception>
    public static float RandomReal(float maximum)
    {
        if (!float.IsFinite(maximum) || maximum < 0f)
            throw new ArgumentOutOfRangeException(nameof(maximum));
        return Native.MathRandomReal(maximum);
    }

    /// <summary>Uses the native C runtime's random sequence to generate an integer below <paramref name="maximum"/>.</summary>
    /// <param name="maximum">An exclusive positive upper bound.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is zero or negative.</exception>
    public static int RandomInteger(int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        return Native.MathRandomInteger(maximum);
    }

    /// <summary>Uses the native C runtime's random sequence to generate a Boolean.</summary>
    public static bool RandomBool() => Native.MathRandomBool() != 0;
}
