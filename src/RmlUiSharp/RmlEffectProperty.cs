using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Defines one local RCSS property of a custom visual effect.</summary>
public sealed record RmlEffectProperty(string Name, string DefaultValue, string Parser, string Parameters = "");

public sealed partial class RmlUi
{
    // The pinned descriptor array and UTF-8 allocations live through synchronous native schema registration only.
    private static unsafe void RegisterEffectSchema(string kind, IReadOnlyList<RmlEffectProperty> properties, // sonda-ignore: cs/unsafe-code
        RmlShorthandType shorthand, Action<nuint, nuint> register)
    {
        ArgumentNullException.ThrowIfNull(properties);
        if (properties.Count is < 1 or > 127) throw new ArgumentOutOfRangeException(nameof(properties));
        if (shorthand is not (RmlShorthandType.FallThrough or RmlShorthandType.Replicate))
            throw new ArgumentOutOfRangeException(nameof(shorthand));
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in properties)
        {
            ArgumentNullException.ThrowIfNull(property);
            RequireStyleName(property.Name);
            if (property.Name == kind || !names.Add(property.Name))
                throw new ArgumentException("Duplicate or reserved effect property name.", nameof(properties));
            Text(property.DefaultValue);
            Name(property.Parser);
            Text(property.Parameters);
        }
        var allocations = new List<nint>(properties.Count * 4);
        var schema = new Native.EffectPropertyDescriptor[properties.Count];
        nint Copy(string value)
        {
            var ptr = Marshal.StringToCoTaskMemUTF8(value);
            allocations.Add(ptr);
            return ptr;
        }
        try
        {
            for (var i = 0; i < schema.Length; i++)
            {
                var p = properties[i];
                schema[i] = new(Copy(p.Name), Copy(p.DefaultValue), Copy(p.Parser), Copy(p.Parameters));
            }
            fixed (Native.EffectPropertyDescriptor* ptr = schema)
                register((nuint)ptr, (nuint)schema.Length);
        }
        finally
        {
            foreach (var ptr in allocations) Marshal.FreeCoTaskMem(ptr);
        }
    }
}
