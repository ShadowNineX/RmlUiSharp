using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlUi
{
    /// <summary>Gets the native RCSS suffix for one numeric unit.</summary>
    /// <param name="unit">The unit to format.</param>
    /// <param name="fallback">Text returned for an unknown unit, a combined mask or a nonnumeric unit.</param>
    /// <returns>The suffix, an empty string for <see cref="RmlUnit.Number"/>, or the fallback.</returns>
    /// <exception cref="ArgumentNullException">The fallback is null.</exception>
    /// <exception cref="ArgumentException">The fallback contains NUL or malformed UTF-16.</exception>
    public string FormatUnit(RmlUnit unit, string fallback = "")
    {
        Guard();
        return Read(Native.FormatUnit(unit, Utf8Text(fallback)));
    }

    /// <summary>Formats a number as a native RCSS property without a property definition or element.</summary>
    /// <param name="value">A finite number with a single numeric unit or <see cref="RmlUnit.Unknown"/>.</param>
    /// <returns>The native number and suffix. Number and Unknown produce unsuffixed text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The number is nonfinite or the unit is invalid for a numeric value.</exception>
    public string FormatNumericValue(RmlNumericValue value)
    {
        Guard();
        value.Validate();
        return Read(Native.FormatNumericValue(value.Number, value.Unit));
    }
}
