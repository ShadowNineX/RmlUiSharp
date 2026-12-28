using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Defines one local RCSS property of a custom visual effect.</summary>
/// <param name="Name">Local RCSS property name.</param>
/// <param name="DefaultValue">Value accepted by one of the registered parsers.</param>
/// <param name="Parser">Name of the first registered parser to try.</param>
/// <param name="Parameters">Comma-separated arguments for the first parser.</param>
public sealed record RmlEffectProperty(string Name, string DefaultValue, string Parser, string Parameters = "")
{
    /// <summary>Additional registered parsers, tried in order after the first parser rejects a value.</summary>
    public IReadOnlyList<RmlStyleParserBinding> FallbackParsers { get; init; } = [];
}

public sealed partial class RmlUi
{
    // The pinned descriptor array and UTF-8 allocations live through synchronous native schema registration only.
    private unsafe void RegisterEffectSchema(string kind, IReadOnlyList<RmlEffectProperty> properties, // sonda-ignore: cs/unsafe-code
        RmlShorthandType shorthand, Action<nuint, nuint> register)
    {
        ArgumentNullException.ThrowIfNull(properties);
        if (properties.Count is < 1 or > 127) throw new ArgumentOutOfRangeException(nameof(properties));
        if (shorthand is not (RmlShorthandType.FallThrough or RmlShorthandType.Replicate))
            throw new ArgumentOutOfRangeException(nameof(shorthand));
        var names = new HashSet<string>(StringComparer.Ordinal);
        int parserCount = 0;
        foreach (var property in properties)
        {
            ArgumentNullException.ThrowIfNull(property);
            RequireStyleName(property.Name);
            if (property.Name == kind || !names.Add(property.Name))
                throw new ArgumentException("Duplicate or reserved effect property name.", nameof(properties));
            Text(property.DefaultValue);
            Name(property.Parser);
            Text(property.Parameters);
            ArgumentNullException.ThrowIfNull(property.FallbackParsers);
            parserCount = checked(parserCount + 1 + property.FallbackParsers.Count);
            foreach (var parser in property.FallbackParsers)
            {
                ArgumentNullException.ThrowIfNull(parser);
                Name(parser.Name);
                Text(parser.Parameters);
            }
        }
        var allocations = new List<nint>(checked((properties.Count + parserCount) * 2));
        var schema = new Native.EffectPropertyDescriptor[properties.Count];
        var parsers = new Native.StyleParserDescriptor[parserCount];
        nint Copy(string value)
        {
            var ptr = Marshal.StringToCoTaskMemUTF8(value);
            allocations.Add(ptr);
            return ptr;
        }
        try
        {
            fixed (Native.StyleParserDescriptor* bindings = parsers)
            fixed (Native.EffectPropertyDescriptor* descriptors = schema)
            {
                int next = 0;
                for (var i = 0; i < schema.Length; i++)
                {
                    var p = properties[i];
                    int start = next;
                    parsers[next++] = new(Copy(p.Parser), Copy(p.Parameters));
                    foreach (var parser in p.FallbackParsers)
                        parsers[next++] = new(Copy(parser.Name), Copy(parser.Parameters));
                    schema[i] = new(Copy(p.Name), Copy(p.DefaultValue), (nint)(bindings + start), (nuint)(next - start));
                }
                Guard();
                register((nuint)descriptors, (nuint)schema.Length);
            }
        }
        finally
        {
            foreach (var ptr in allocations) Marshal.FreeCoTaskMem(ptr);
        }
    }
}
