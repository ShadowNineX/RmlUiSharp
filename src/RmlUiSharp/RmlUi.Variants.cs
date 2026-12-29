using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlUi
{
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
