using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Converts and compares owned RmlUi variant snapshots.</summary>
public static class RmlVariant
{
    /// <summary>Compares owned values using RmlUi's exact variant storage types and equality rules.</summary>
    /// <remarks>
    /// Supports null, Boolean, byte, sbyte, int, uint, long, ulong, float, double, valid UTF-8 strings without NUL,
    /// Vector2, Vector3, Vector4, <see cref="RmlColorF"/>, <see cref="RmlColor"/>, <see cref="RmlColorStopList"/>,
    /// and <see cref="RmlBoxShadowList"/>. Both operands must have the same storage type. Floating-point comparisons
    /// treat signed zeros as equal and NaN as unequal. Decoration lists compare each item in order, including its
    /// stored units and premultiplied color. Can be called without a live RmlUi session.
    /// </remarks>
    /// <exception cref="ArgumentException">A string contains embedded NUL or malformed UTF-16.</exception>
    /// <exception cref="NotSupportedException">
    /// An operand is outside the supported types, including opaque transform, decorator, filter, and font-effect
    /// snapshots, or transition and animation snapshots.
    /// </exception>
    public static bool ContentEquals(object? left, object? right)
    {
        ValidateComparisonValue(left, nameof(left));
        ValidateComparisonValue(right, nameof(right));
        if (left?.GetType() != right?.GetType()) return false;

        return (left, right) switch
        {
            // CLR Equals considers two NaNs equal. Native Variant equality does not.
            (float a, float b) => !float.IsNaN(a) && a.Equals(b),
            (double a, double b) => !double.IsNaN(a) && a.Equals(b),
            (Vector2 a, Vector2 b) => a.X == b.X && a.Y == b.Y,
            (Vector3 a, Vector3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z,
            (Vector4 a, Vector4 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.W == b.W,
            (RmlColorF a, RmlColorF b) => a.Red == b.Red && a.Green == b.Green && a.Blue == b.Blue && a.Alpha == b.Alpha,
            (RmlColorStopList a, RmlColorStopList b) => ColorStopsEqual(a, b),
            (RmlBoxShadowList a, RmlBoxShadowList b) => BoxShadowsEqual(a, b),
            _ => object.Equals(left, right)
        };
    }

    private static void ValidateComparisonValue(object? value, string parameter)
    {
        if (value is string text)
            RmlUi.Utf8Text(text, parameter);
        else if (value is not (null or bool or byte or sbyte or int or uint or long or ulong or float or double
            or Vector2 or Vector3 or Vector4 or RmlColorF or RmlColor or RmlColorStopList or RmlBoxShadowList))
            throw new NotSupportedException($"Unsupported variant comparison operand {value.GetType()}.");
    }

    private static bool ColorStopsEqual(RmlColorStopList left, RmlColorStopList right)
    {
        if (left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++)
        {
            var a = left[i];
            var b = right[i];
            if (a.PremultipliedColor != b.PremultipliedColor || !NumericValuesEqual(a.Position, b.Position))
                return false;
        }
        return true;
    }

    private static bool BoxShadowsEqual(RmlBoxShadowList left, RmlBoxShadowList right)
    {
        if (left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++)
        {
            var a = left[i];
            var b = right[i];
            if (a.PremultipliedColor != b.PremultipliedColor || a.IsInset != b.IsInset ||
                !NumericValuesEqual(a.OffsetX, b.OffsetX) || !NumericValuesEqual(a.OffsetY, b.OffsetY) ||
                !NumericValuesEqual(a.BlurRadius, b.BlurRadius) || !NumericValuesEqual(a.SpreadDistance, b.SpreadDistance))
                return false;
        }
        return true;
    }

    private static bool NumericValuesEqual(RmlNumericValue left, RmlNumericValue right) =>
        left.Number == right.Number && left.Unit == right.Unit;

    /// <summary>Tries to convert an owned variant without a live RmlUi session, including inside synchronous callbacks.</summary>
    /// <typeparam name="T">A Boolean, byte, sbyte, int, uint, long, ulong, float, double, string, Vector2,
    /// Vector3, Vector4, RmlColorF, RmlColor, an enum, RmlColorStopList or RmlBoxShadowList.</typeparam>
    /// <param name="source">The value obtained from a variant snapshot or supplied by the caller.</param>
    /// <param name="value">The converted value on success, otherwise the default value of <typeparamref name="T"/>.</param>
    /// <remarks>
    /// Text-to-number reads follow native prefixes. Integers need a decimal prefix, while floating-point conversions
    /// interpret text without a numeric prefix as zero. Vectors and <see cref="RmlColorF"/> use native comma and quote rules.
    /// Numeric narrowing rejects overflow and unsigned destinations reject negative integer results. Nonfinite components,
    /// malformed Unicode, embedded NUL, and incompatible values fail. Character formatting supports nonzero ASCII.
    /// Enum operands are represented as signed 64-bit integers. Unsigned enum values above <see cref="long.MaxValue"/> fail.
    /// Enum destinations also check their underlying integer range. Values within range are valid even when the enum
    /// defines no member for them. Decoration lists convert to native text or their exact snapshot type.
    /// Use <see cref="RmlUi.TryParseVariant{T}"/> for native RCSS byte-color parsing in a live session.
    /// </remarks>
    /// <exception cref="NotSupportedException">The destination is outside the supported types.</exception>
    public static bool TryConvert<T>(object? source, [MaybeNullWhen(false)] out T value)
    {
        if (typeof(T).IsEnum) return TryConvertEnum(source, out value);
        int kind = TargetKind<T>();
        value = default!;
        if (source is null || !IsFinite(source)) return false;
        if (source is string text)
        {
            try { RmlUi.Utf8Text(text); }
            catch (ArgumentException) { return false; }
        }

        var converted = source switch
        {
            T exact => exact,
            string when kind is not ('h' or 'c' or 'C' or 'S') => Callbacks.ConvertOwnedVariant(source, kind),
            bool or int or uint or long or ulong or float or double => ConvertScalar(source, kind),
            Enum enumeration => ConvertEnum(enumeration, kind),
            byte or Vector2 or Vector3 or Vector4 or RmlColorF or RmlColor or RmlColorStopList or RmlBoxShadowList when kind == 's' =>
                Callbacks.ConvertOwnedVariant(source, kind),
            sbyte character when kind == 's' && character > 0 => Callbacks.ConvertOwnedVariant(source, kind),
            _ => null
        };
        if (converted is not T result) return false;
        value = result;
        return true;
    }

    private static int TargetKind<T>() => typeof(T) == typeof(bool) ? 'B' :
        typeof(T) == typeof(byte) ? 'b' :
        typeof(T) == typeof(sbyte) ? 'c' :
        typeof(T) == typeof(int) ? 'i' :
        typeof(T) == typeof(uint) ? 'u' :
        typeof(T) == typeof(long) ? 'I' :
        typeof(T) == typeof(ulong) ? 'U' :
        typeof(T) == typeof(float) ? 'f' :
        typeof(T) == typeof(double) ? 'd' :
        typeof(T) == typeof(string) ? 's' :
        typeof(T) == typeof(Vector2) ? '2' :
        typeof(T) == typeof(Vector3) ? '3' :
        typeof(T) == typeof(Vector4) ? '4' :
        typeof(T) == typeof(RmlColorF) ? 'g' :
        typeof(T) == typeof(RmlColor) ? 'h' :
        typeof(T) == typeof(RmlColorStopList) ? 'C' :
        typeof(T) == typeof(RmlBoxShadowList) ? 'S' :
        throw new NotSupportedException($"Unsupported variant conversion destination {typeof(T)}.");

    private static bool TryConvertEnum<T>(object? source, [MaybeNullWhen(false)] out T value)
    {
        value = default!;
        // Variant::GetInto uses a signed 64-bit intermediate for all enum destinations.
        if (!TryConvert(source, out long integer)) return false;
        var type = typeof(T);
        object? underlying = Type.GetTypeCode(Enum.GetUnderlyingType(type)) switch
        {
            TypeCode.SByte => ConvertNumber<sbyte>(integer),
            TypeCode.Byte => ConvertNumber<byte>(integer),
            TypeCode.Int16 => ConvertNumber<short>(integer),
            TypeCode.UInt16 => ConvertNumber<ushort>(integer),
            TypeCode.Int32 => ConvertNumber<int>(integer),
            TypeCode.UInt32 => ConvertNumber<uint>(integer),
            TypeCode.Int64 => integer,
            TypeCode.UInt64 => ConvertNumber<ulong>(integer),
            _ => null
        };
        if (underlying is null) return false;
        value = (T)Enum.ToObject(type, underlying);
        return true;
    }

    private static bool IsFinite(object value) => value switch
    {
        float n => float.IsFinite(n),
        double n => double.IsFinite(n),
        Vector2 v => float.IsFinite(v.X) && float.IsFinite(v.Y),
        Vector3 v => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z),
        Vector4 v => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W),
        RmlColorF c => float.IsFinite(c.Red) && float.IsFinite(c.Green) && float.IsFinite(c.Blue) && float.IsFinite(c.Alpha),
        _ => true
    };

    private static object? ConvertEnum(Enum source, int kind)
    {
        // Variant::Set stores enums as Int64. Checked conversion rejects an overflowing ulong-backed enum.
        long integer;
        try { integer = Convert.ToInt64(source); }
        catch (OverflowException) { return null; }
        return ConvertScalar(integer, kind);
    }

    private static object? ConvertScalar(object source, int kind) => kind switch
    {
        'B' => ConvertNumber<double>(source) is double number && number != 0,
        'i' => ConvertNumber<int>(source),
        'u' => ConvertNumber<uint>(source),
        'I' => ConvertNumber<long>(source),
        'U' => ConvertNumber<ulong>(source),
        'f' => ConvertNumber<float>(source),
        'd' => ConvertNumber<double>(source),
        's' => Callbacks.ConvertOwnedVariant(source, kind),
        _ => null
    };

    internal static T? ConvertNumber<T>(object? value) where T : struct, INumber<T>
    {
        // Keep 64-bit integers out of double, which rounds values above 2^53.
        try
        {
            return value switch
            {
                bool flag => flag ? T.One : T.Zero,
                int n => T.CreateChecked(n),
                uint n => T.CreateChecked(n),
                long n => T.CreateChecked(n),
                ulong n => T.CreateChecked(n),
                float n when float.IsFinite(n) => T.CreateChecked(n),
                // CreateChecked can produce infinity when narrowing double to float.
                double n when double.IsFinite(n) && (typeof(T) != typeof(float) || Math.Abs(n) <= float.MaxValue) =>
                    T.CreateChecked(n),
                _ => null
            };
        }
        catch (OverflowException) { return null; }
    }
}
