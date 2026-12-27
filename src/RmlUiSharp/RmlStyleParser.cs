using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A managed property parser called synchronously by the native RCSS specification.</summary>
/// <param name="value">The property value supplied by RmlUi.</param>
/// <param name="parameters">A snapshot of the parser's registered string-to-integer parameters.</param>
/// <returns>A supported parsed value, or null to reject the input.</returns>
public delegate RmlParserValue? RmlStyleParser(string value, IReadOnlyDictionary<string, int> parameters);

/// <summary>A value accepted from a managed RCSS parser.</summary>
public readonly record struct RmlParserValue
{
    internal RmlUnit Unit { get; private init; }
    internal float Number { get; private init; }
    internal int Keyword { get; private init; }
    internal uint Rgba { get; private init; }
    internal string? Text { get; private init; }

    /// <summary>Creates a finite numeric value in a single native unit.</summary>
    public static RmlParserValue FromNumber(float number, RmlUnit unit = RmlUnit.Number)
    {
        new RmlNumericValue(number, unit).Validate();
        if (unit == RmlUnit.Unknown) throw new ArgumentOutOfRangeException(nameof(unit));
        return new() { Unit = unit, Number = number };
    }

    /// <summary>Creates a string value. Embedded NUL characters are not supported.</summary>
    public static RmlParserValue FromString(string value) => new() { Unit = RmlUnit.String, Text = RmlUi.Text(value) };

    /// <summary>Creates an integer keyword. Parameter values can be used to select the keyword.</summary>
    public static RmlParserValue FromKeyword(int value) => new() { Unit = RmlUnit.Keyword, Keyword = value };

    /// <summary>Creates a native RGBA8 color value.</summary>
    public static RmlParserValue FromColor(RmlColor color) => new()
    {
        Unit = RmlUnit.Color, Rgba = color.Red | ((uint)color.Green << 8) | ((uint)color.Blue << 16) | ((uint)color.Alpha << 24)
    };
}

public sealed partial class RmlUi
{
    private readonly Dictionary<long, RmlStyleParser> _styleParsers = [];
    private long _nextStyleParser;

    internal RmlStyleParser StyleParser(long token) => _styleParsers[token];

    /// <summary>Registers a managed property parser for use in <see cref="RegisterStyleProperty"/>.</summary>
    /// <remarks>The session retains the parser until shutdown. Callbacks run on the UI thread and
    /// must not re-enter RmlUi. Return null for rejected values; exceptions are reported to the calling
    /// managed operation. The parser should be deterministic and free of side effects.</remarks>
    public RmlUi RegisterStyleParser(string name, RmlStyleParser parser)
    {
        Guard();
        RequireStyleName(name);
        ArgumentNullException.ThrowIfNull(parser);
        var token = checked(++_nextStyleParser);
        _styleParsers.Add(token, parser);
        try { Check(Native.RegisterStyleParser(name, token, Callbacks.StyleParserCallback)); }
        catch
        {
            _styleParsers.Remove(token);
            throw;
        }
        return this;
    }
}
