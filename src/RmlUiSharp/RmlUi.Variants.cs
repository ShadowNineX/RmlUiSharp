using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlUi
{
    /// <summary>Parses text with RmlUi's Boolean, numeric and byte-color conversion rules.</summary>
    /// <typeparam name="T">bool, byte, int, uint, long, ulong, float, double, an enum, Vector2, Vector3, Vector4, RmlColorF or RmlColor.</typeparam>
    /// <param name="text">Text to convert on the session thread.</param>
    /// <param name="value">The converted value on success, otherwise the default value of T.</param>
    /// <returns>Whether RmlUi accepted the text and the result fits the requested type.</returns>
    /// <remarks>Integer conversion reads a signed decimal prefix after optional whitespace. Negative nonzero values
    /// fail for unsigned types. Floating-point conversion accepts a numeric prefix and returns zero for nonnumeric text.
    /// Enum conversion reads a signed 64-bit integer and checks the range of the enum's underlying type.
    /// The integer can represent an unnamed enum value.
    /// Vectors and <see cref="RmlColorF"/> consume the required comma-separated fields with checked numeric ranges.
    /// <see cref="RmlColor"/> uses RmlUi's RCSS color syntax and produces straight-alpha RGBA8.</remarks>
    /// <exception cref="ArgumentNullException">Text is null.</exception>
    /// <exception cref="ArgumentException">Text contains NUL or malformed UTF-16.</exception>
    /// <exception cref="NotSupportedException">The destination type is unsupported.</exception>
    public bool TryParseVariant<T>(string text, out T value) where T : struct
    {
        Guard();
        Utf8Text(text);
        bool isEnum = typeof(T).IsEnum;
        int kind = typeof(T) == typeof(bool) ? 'B' :
            typeof(T) == typeof(byte) ? 'b' :
            typeof(T) == typeof(int) ? 'i' :
            typeof(T) == typeof(uint) ? 'u' :
            typeof(T) == typeof(long) || isEnum ? 'I' :
            typeof(T) == typeof(ulong) ? 'U' :
            typeof(T) == typeof(float) ? 'f' :
            typeof(T) == typeof(double) ? 'd' :
            typeof(T) == typeof(Vector2) ? '2' :
            typeof(T) == typeof(Vector3) ? '3' :
            typeof(T) == typeof(Vector4) ? '4' :
            typeof(T) == typeof(RmlColorF) ? 'g' :
            typeof(T) == typeof(RmlColor) ? 'h' :
            throw new NotSupportedException($"Unsupported variant parsing destination {typeof(T)}.");
        var transfer = new AttributeTransfer();
        using var handle = new GCHandle<AttributeTransfer>(transfer);
        bool success = Check(Native.ParseVariant(text, kind, (nuint)GCHandle<AttributeTransfer>.ToIntPtr(handle))) != 0;
        if (success && isEnum) return RmlVariant.TryConvert(transfer.Value, out value);
        value = success ? (T)transfer.Value! : default;
        return success;
    }

    /// <summary>Formats a managed value using RmlUi's native variant converter without creating an element.</summary>
    /// <param name="value">A Boolean, byte, ASCII sbyte (1–127), signed or unsigned 32-bit or 64-bit integer,
    /// float, double, string, Vector2, Vector3, Vector4, RmlColor, RmlColorF, RmlColorStopList or RmlBoxShadowList.</param>
    /// <returns>Native text, with up to three fractional digits for floating-point components.</returns>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A number is nonfinite or a native character is outside 1–127.</exception>
    /// <exception cref="ArgumentException">Text contains NUL or malformed UTF-16.</exception>
    /// <exception cref="NotSupportedException">The value has no supported variant representation.</exception>
    public string FormatVariant(object value)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(value);
        // RmlUi emits CHAR as a single byte with %c. Zero truncates and a high byte is invalid UTF-8.
        if (value is sbyte character && character <= 0)
            throw new ArgumentOutOfRangeException(nameof(value), "A native character must be nonzero ASCII.");
        if (value is string text) Utf8Text(text, nameof(value));
        if (value switch
        {
            float f => !float.IsFinite(f),
            double d => !double.IsFinite(d),
            Vector2 v => !float.IsFinite(v.X) || !float.IsFinite(v.Y),
            Vector3 v => !float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z),
            Vector4 v => !float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z) || !float.IsFinite(v.W),
            RmlColorF c => !float.IsFinite(c.Red) || !float.IsFinite(c.Green) || !float.IsFinite(c.Blue) || !float.IsFinite(c.Alpha),
            _ => false
        })
            throw new ArgumentOutOfRangeException(nameof(value), "Variant components must be finite.");

        using var handle = new GCHandle<AttributeTransfer>(new AttributeTransfer(value));
        return Read(Native.FormatVariant((nuint)GCHandle<AttributeTransfer>.ToIntPtr(handle)));
    }
}
