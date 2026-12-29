namespace RmlUiSharp;

public readonly partial record struct RmlEvent
{
    /// <summary>Reads a Boolean or numeric variant from the owned event snapshot as a double.</summary>
    /// <param name="key">The case-sensitive parameter name.</param>
    /// <param name="defaultValue">The value returned when the parameter is missing or has an unsupported type.</param>
    /// <remarks>
    /// Booleans map to zero or one. Signed and unsigned 32-bit and 64-bit integers, floats and doubles convert
    /// using the same numeric cases as RmlUi's double converter. Large integers may round.
    /// All other types, including strings and byte variants, use the fallback. This lookup is available during
    /// synchronous callbacks and after the document closes.
    /// </remarks>
    public double GetNumericParameter(string key, double defaultValue = 0d)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (Parameters is null || !Parameters.TryGetValue(key, out var value)) return defaultValue;

        return value switch
        {
            bool flag => flag ? 1d : 0d,
            int number => number,
            uint number => number,
            long number => number,
            ulong number => number,
            float number => number,
            double number => number,
            _ => defaultValue
        };
    }
}
