using System.Numerics;

namespace RmlUiSharp;

public readonly partial record struct RmlEvent
{
    /// <summary>Reads a typed value from the owned event snapshot, including during synchronous delivery and after disposal.</summary>
    /// <typeparam name="T">A Boolean, int, uint, long, ulong, float, double, byte, sbyte, string, Vector2, Vector3,
    /// Vector4, RmlColor, RmlColorF, RmlColorStopList or RmlBoxShadowList.</typeparam>
    /// <param name="key">The case-sensitive parameter name.</param>
    /// <param name="defaultValue">The fallback for missing, null, incompatible or out-of-range values.</param>
    /// <returns>The converted value or the supplied fallback.</returns>
    /// <remarks>
    /// Boolean reads use <see cref="GetParameter(string, bool)"/>. Boolean and 32- or 64-bit numeric sources
    /// convert to numeric destinations, with zero or one for Booleans. Fractional values truncate toward zero
    /// for integer destinations. Integer overflow returns the fallback instead of wrapping. Floating-point
    /// results may round. Bytes, characters, strings, vectors, colors and decoration lists require an exact type
    /// match as destinations. No native parsing or formatting occurs.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The key or fallback is null.</exception>
    /// <exception cref="NotSupportedException">The destination is not a supported concrete snapshot type.</exception>
    public T GetParameter<T>(string key, T defaultValue) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(defaultValue);
        if (defaultValue.GetType() != typeof(T))
            throw new NotSupportedException("Specify the concrete parameter type.");
        if (defaultValue is bool flag) return (T)(object)GetParameter(key, flag);
        if (defaultValue is double number) return (T)(object)GetNumericParameter(key, number);

        object? value = null;
        Parameters?.TryGetValue(key, out value);
        object result = defaultValue switch
        {
            int fallback => ReadNumber(value, fallback),
            uint fallback => ReadNumber(value, fallback),
            long fallback => ReadNumber(value, fallback),
            ulong fallback => ReadNumber(value, fallback),
            float fallback => ReadNumber(value, fallback),
            byte or sbyte or string or Vector2 or Vector3 or Vector4 or RmlColor or RmlColorF
                or RmlColorStopList or RmlBoxShadowList => value is T exact ? exact : defaultValue,
            _ => throw new NotSupportedException($"Unsupported event parameter destination {typeof(T)}.")
        };
        return (T)result;
    }

    private static T ReadNumber<T>(object? value, T fallback) where T : INumber<T>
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
                double n when Math.Abs(n) <= float.MaxValue => T.CreateChecked(n),
                _ => fallback
            };
        }
        catch (OverflowException)
        {
            return fallback;
        }
    }
}
