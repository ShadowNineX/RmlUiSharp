using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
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

    /// <summary>Invokes a registered RCSS parser and snapshots its value without registering a property.</summary>
    /// <param name="parser">Exact name of a built-in or session-registered parser.</param>
    /// <param name="value">Raw RCSS value text passed directly to the parser.</param>
    /// <param name="property">An independent result, or null if the parser was unknown or rejected the value.</param>
    /// <param name="parameters">Parser-specific string keys and signed integer values, or null for an empty map.</param>
    /// <returns>Whether the parser accepted the value.</returns>
    /// <remarks>The result has no definition or source. Its name is empty and its parser index is -1.
    /// Use a declaration parser to expand shorthands or retain variables for later resolution.</remarks>
    public unsafe bool TryParseStyleValue(string parser, string value, [NotNullWhen(true)] out RmlStyleProperty? property, // sonda-ignore: cs/unsafe-code
        IReadOnlyDictionary<string, int>? parameters = null)
    {
        Guard();
        Utf8Text(Name(parser));
        Utf8Text(value);
        var entries = parameters?.ToArray() ?? [];
        Guard();

        var arguments = new Native.StyleParserParameter[entries.Length];
        try
        {
            for (int i = 0; i < entries.Length; i++)
            {
                var (key, argument) = entries[i];
                var name = Utf8Text(Name(key, nameof(parameters)), nameof(parameters));
                arguments[i] = new(Marshal.StringToCoTaskMemUTF8(name), argument);
            }

            using var transfer = new StyleTransfer();
            fixed (Native.StyleParserParameter* pointer = arguments)
            {
                bool success = Check(Native.ParseStyleValue(parser, value, (nuint)pointer, (nuint)arguments.Length,
                    transfer.Destination)) != 0;
                property = success ? transfer.Properties.Single() : null;
                return success;
            }
        }
        finally
        {
            foreach (var argument in arguments)
                Marshal.FreeCoTaskMem(argument.Name);
        }
    }

    /// <summary>Registers a managed parser for custom style properties and effect properties.</summary>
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
