using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Specifies how RmlUi distributes an RCSS shorthand's input among its items.</summary>
public enum RmlShorthandType
{
    /// <summary>Tries each value against successive items, leaving unspecified items unset.</summary>
    FallThrough,
    /// <summary>Rejects invalid values and repeats the last value for unspecified items.</summary>
    Replicate,
    /// <summary>Expands one to four values using CSS box ordering.</summary>
    Box,
    /// <summary>Passes the full value to each nested property or shorthand.</summary>
    RecursiveRepeat,
    /// <summary>Passes one comma-separated value to each nested item.</summary>
    RecursiveCommaSeparated,
    /// <summary>Applies the special parsing rules for the flex shorthand.</summary>
    Flex
}

/// <summary>One direct item in a shorthand definition. Exactly one ID is present.</summary>
/// <param name="Property">A longhand property ID, or null for a nested shorthand.</param>
/// <param name="Shorthand">A nested shorthand ID, or null for a longhand property.</param>
/// <param name="IsOptional">Whether the item may be omitted.</param>
/// <param name="Repeats">Whether the item accepts repeated values.</param>
public readonly record struct RmlShorthandItem(RmlPropertyId? Property, RmlShorthandId? Shorthand, bool IsOptional, bool Repeats);

/// <summary>A snapshot of the native shorthand parser's ordered rules.</summary>
/// <param name="Id">Identifier registered by RmlUi.</param>
/// <param name="Name">Canonical RCSS name.</param>
/// <param name="Type">How the parser distributes input values.</param>
/// <param name="IsInherited">Whether at least one underlying property inherits from the parent.</param>
/// <param name="Items">Direct longhand properties or nested shorthands in declaration order.</param>
public sealed record RmlShorthandDefinition(RmlShorthandId Id, string Name, RmlShorthandType Type, bool IsInherited,
    IReadOnlyList<RmlShorthandItem> Items);

public sealed partial class RmlUi
{
    /// <summary>Finds a registered shorthand by its RCSS name, or returns null for an unknown name.</summary>
    public RmlShorthandDefinition? GetShorthandDefinition(string name) => GetShorthandDefinition(GetShorthandId(name));

    /// <summary>Gets the ordered shorthand definition, or null for an unregistered identifier.</summary>
    /// <remarks>Use <see cref="GetShorthandUnderlyingProperties"/> for the set of recursively expanded property IDs.</remarks>
    public RmlShorthandDefinition? GetShorthandDefinition(RmlShorthandId id)
    {
        Guard();
        int count = checked((int)Check(Native.DescribeShorthand((int)id, out var metadata)));
        if (count == 0) return null;
        var items = new RmlShorthandItem[count];
        for (int i = 0; i < items.Length; i++)
        {
            Check(Native.ShorthandItem((int)id, i, out var entry));
            items[i] = new(entry.Property == RmlPropertyId.Invalid ? null : entry.Property,
                entry.Shorthand == RmlShorthandId.Invalid ? null : entry.Shorthand, entry.Optional != 0, entry.Repeats != 0);
        }
        return new(id, GetShorthandName(id)!, metadata.Type, metadata.Inherited != 0, Array.AsReadOnly(items));
    }
}
