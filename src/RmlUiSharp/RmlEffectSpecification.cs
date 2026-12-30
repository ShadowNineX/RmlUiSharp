using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A snapshot of one property in a local RCSS specification.</summary>
/// <param name="Id">Identifier within this specification.</param>
/// <param name="IsInherited">Whether RmlUi marks the property as inherited.</param>
/// <param name="IsLayoutForced">Whether RmlUi marks this property as requiring layout.</param>
/// <param name="RelativeTarget">Reference used for resolving relative units.</param>
/// <param name="DefaultValue">Managed snapshot of the parsed default.</param>
public sealed record RmlEffectPropertyDefinition(byte Id, bool IsInherited, bool IsLayoutForced,
    RmlRelativeTarget RelativeTarget, RmlStyleProperty DefaultValue);

/// <summary>One direct item in a local shorthand. Exactly one local ID is present.</summary>
/// <param name="Property">A longhand property ID, or null for a nested shorthand.</param>
/// <param name="Shorthand">A nested shorthand ID, or null for a longhand property.</param>
/// <param name="IsOptional">Whether this item can be omitted.</param>
/// <param name="Repeats">Whether this item accepts repeated values.</param>
public readonly record struct RmlEffectShorthandItem(byte? Property, byte? Shorthand, bool IsOptional, bool Repeats);

/// <summary>A snapshot of a local shorthand's ordered parsing rules.</summary>
/// <param name="Id">Shorthand identifier within this specification.</param>
/// <param name="Type">How the parser distributes input values.</param>
/// <param name="IsInherited">Whether at least one underlying property is inherited.</param>
/// <param name="Items">Direct longhand or nested shorthand items in declaration order.</param>
public sealed record RmlEffectShorthandDefinition(byte Id, RmlShorthandType Type, bool IsInherited,
    IReadOnlyList<RmlEffectShorthandItem> Items);

/// <summary>A pending shorthand whose value contains an RCSS variable expression.</summary>
/// <param name="Id">The shorthand ID in this specification.</param>
/// <param name="Value">The original variable expression and its property metadata.</param>
public sealed record RmlEffectVariableShorthand(byte Id, RmlStyleProperty Value);

/// <summary>A snapshot of the native dictionary produced by parsing one declaration in a local specification.</summary>
/// <param name="Properties">Local longhands keyed by ID, including pending variable shorthand placeholders.</param>
/// <param name="CustomProperty">A named RCSS custom property, when one was declared.</param>
/// <param name="VariableShorthand">The original shorthand expression, when it requires variable substitution.</param>
public sealed record RmlEffectDeclaration(IReadOnlyDictionary<byte, RmlStyleProperty> Properties,
    RmlStyleProperty? CustomProperty, RmlEffectVariableShorthand? VariableShorthand);

/// <summary>A read-only view of a local property specification for an effect or an independent RCSS parser.</summary>
/// <remarks>The view resolves the specification in its RmlUi session on each operation.
/// Property and shorthand IDs are local to this specification. Their property snapshots have empty names.
/// Custom property snapshots retain their RCSS names.</remarks>
public sealed class RmlEffectSpecification
{
    private readonly RmlUi _ui;
    private readonly int _kind;
    private readonly string _name;

    internal RmlEffectSpecification(RmlUi ui, int kind, string name) => (_ui, _kind, _name) = (ui, kind, name);

    /// <summary>Gets the name of the effect or independent specification.</summary>
    public string Name { get { _ui.Guard(); return _name; } }

    /// <summary>Looks up a local property ID, or returns null when the name is not a longhand property.</summary>
    /// <param name="name">Property name in this specification.</param>
    public byte? GetPropertyId(string name)
    {
        _ui.Guard();
        var id = _ui.Check(Native.EffectPropertyId(_kind, _name, RmlUi.Name(name)));
        return id == 0 ? null : checked((byte)id);
    }

    /// <summary>Gets a snapshot of a property's default value, or null if the property is unknown.</summary>
    /// <param name="name">Property name in this specification.</param>
    public RmlStyleProperty? GetDefaultValue(string name) => GetPropertyDefinition(name)?.DefaultValue;

    /// <summary>Gets a property's default value by local ID, or null for an unknown property.</summary>
    public RmlStyleProperty? GetDefaultValue(byte id) => GetPropertyDefinition(id)?.DefaultValue;

    /// <summary>Looks up a local shorthand ID, or returns null for an unknown shorthand name.</summary>
    public byte? GetShorthandId(string name)
    {
        _ui.Guard();
        var id = _ui.Check(Native.DescribeEffectShorthand(_kind, _name, -1, RmlUi.Name(name), out _, out _));
        return id == 0 ? null : checked((byte)id);
    }

    /// <summary>Gets a local property definition by name, or null for an unknown property.</summary>
    public RmlEffectPropertyDefinition? GetPropertyDefinition(string name) => ReadPropertyDefinition(-1, name);

    /// <summary>Gets a local property definition by ID, or null for an unknown property.</summary>
    public RmlEffectPropertyDefinition? GetPropertyDefinition(byte id) => ReadPropertyDefinition(id, "");

    private RmlEffectPropertyDefinition? ReadPropertyDefinition(int id, string name)
    {
        _ui.Guard();
        using var transfer = new StyleTransfer();
        var found = _ui.Check(Native.DescribeEffectProperty(_kind, _name, id, id < 0 ? RmlUi.Name(name) : "", transfer.Destination, out var metadata));
        return found == 0 ? null : new(checked((byte)found), metadata.Inherited != 0, metadata.LayoutForced != 0,
            metadata.RelativeTarget, transfer.Properties.Single());
    }

    /// <summary>Gets a local shorthand definition by name, or null for an unknown shorthand.</summary>
    public RmlEffectShorthandDefinition? GetShorthandDefinition(string name) => ReadShorthandDefinition(-1, name);

    /// <summary>Gets a local shorthand definition by ID, or null for an unknown shorthand.</summary>
    public RmlEffectShorthandDefinition? GetShorthandDefinition(byte id) => ReadShorthandDefinition(id, "");

    /// <summary>Gets the distinct local longhand IDs reachable from a named shorthand.</summary>
    /// <param name="name">Name of a shorthand in this specification.</param>
    /// <returns>A snapshot in ascending ID order, or an empty list when the shorthand is unknown.</returns>
    /// <remarks>Includes members of nested shorthands and optional members. Use <see cref="GetShorthandDefinition(string)"/>
    /// to inspect order, repetition and optionality of the direct items.</remarks>
    public IReadOnlyList<byte> GetShorthandUnderlyingProperties(string name) =>
        CollectUnderlyingProperties(GetShorthandDefinition(name));

    /// <summary>Gets the distinct local longhand IDs reachable from a shorthand ID.</summary>
    /// <param name="id">A shorthand ID in this specification.</param>
    /// <returns>A snapshot in ascending ID order, or an empty list when the shorthand is unknown.</returns>
    /// <remarks>Local IDs belong to this specification. They are separate from the global stylesheet ID space.</remarks>
    public IReadOnlyList<byte> GetShorthandUnderlyingProperties(byte id) =>
        CollectUnderlyingProperties(GetShorthandDefinition(id));

    private IReadOnlyList<byte> CollectUnderlyingProperties(RmlEffectShorthandDefinition? shorthand)
    {
        if (shorthand is null) return [];
        var properties = new SortedSet<byte>();
        var visited = new HashSet<byte> { shorthand.Id };
        Visit(shorthand);
        return Array.AsReadOnly(properties.ToArray());

        void Visit(RmlEffectShorthandDefinition definition)
        {
            foreach (var item in definition.Items)
            {
                if (item.Property is { } property)
                {
                    properties.Add(property);
                }
                else if (item.Shorthand is { } nested && visited.Add(nested) && GetShorthandDefinition(nested) is { } child)
                {
                    Visit(child);
                }
            }
        }
    }

    private RmlEffectShorthandDefinition? ReadShorthandDefinition(int id, string name)
    {
        _ui.Guard();
        var found = _ui.Check(Native.DescribeEffectShorthand(_kind, _name, id, id < 0 ? RmlUi.Name(name) : "", out var metadata, out var count));
        if (found == 0) return null;
        var shorthand = checked((byte)found);
        var items = new RmlEffectShorthandItem[count];
        for (int i = 0; i < items.Length; i++)
        {
            _ui.Check(Native.EffectShorthandItem(_kind, _name, shorthand, i, out var entry));
            items[i] = new(entry.Property == RmlPropertyId.Invalid ? null : (byte)entry.Property,
                entry.Shorthand == RmlShorthandId.Invalid ? null : (byte)entry.Shorthand, entry.Optional != 0, entry.Repeats != 0);
        }
        return new(shorthand, metadata.Type, metadata.Inherited != 0, Array.AsReadOnly(items));
    }

    private enum PropertyGroup { All, Inherited, Layout }

    /// <summary>Gets a snapshot of all registered local property IDs.</summary>
    public IReadOnlyList<byte> GetRegisteredProperties() => ReadPropertyIds(PropertyGroup.All);

    /// <summary>Gets a snapshot of registered local property IDs marked as inherited.</summary>
    public IReadOnlyList<byte> GetRegisteredInheritedProperties() => ReadPropertyIds(PropertyGroup.Inherited);

    /// <summary>Gets a snapshot of registered local property IDs marked as requiring layout.</summary>
    public IReadOnlyList<byte> GetRegisteredPropertiesForcingLayout() => ReadPropertyIds(PropertyGroup.Layout);

    private IReadOnlyList<byte> ReadPropertyIds(PropertyGroup group)
    {
        _ui.Guard();
        var count = checked((int)_ui.Check(Native.EffectRegisteredProperties(_kind, _name, (int)group, out var ids)));
        var result = new byte[count];
        for (int i = 0; i < result.Length; i++) result[i] = (byte)ids[i];
        return Array.AsReadOnly(result);
    }

    /// <summary>Parses a named property or shorthand into local property IDs and value snapshots.</summary>
    /// <remarks>Use <see cref="TryParseDeclaration(string, string, out RmlEffectDeclaration)"/> to also retrieve custom properties and variable shorthand expressions.</remarks>
    /// <param name="name">Property or shorthand name.</param>
    /// <param name="value">RCSS value to parse.</param>
    /// <param name="properties">Parsed local properties, or an empty dictionary when parsing fails.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParsePropertyDeclaration(string name, string value, out IReadOnlyDictionary<byte, RmlStyleProperty> properties)
    {
        _ui.Guard();
        using var transfer = new StyleTransfer();
        var success = _ui.Check(Native.EffectProperties(_kind, _name, RmlUi.Name(name), RmlUi.Text(value), false,
            transfer.Destination, out var ids)) != 0;
        properties = success ? ReadProperties(transfer, ids) : ReadOnlyDictionary<byte, RmlStyleProperty>.Empty;
        return success;
    }

    /// <summary>Passes a value directly to the parsers of a local longhand definition.</summary>
    /// <param name="id">A longhand property ID from this specification.</param>
    /// <param name="value">Raw input for the property parsers, without RCSS declaration tokenization.</param>
    /// <param name="property">The parsed property snapshot, including the text written by the definition, or null on failure.</param>
    /// <param name="converted">The native definition's conversion result. RmlUi can return false while writing a keyword's text.</param>
    /// <returns>Whether a parser accepted the value.</returns>
    public bool TryParseValue(byte id, string value, [NotNullWhen(true)] out RmlStyleProperty? property, out bool converted)
    {
        _ui.Guard();
        using var transfer = new StyleTransfer();
        var parsed = _ui.Check(Native.ParseEffectPropertyValue(_kind, _name, id, RmlUi.Text(value),
            transfer.Destination, out var nativeConverted)) != 0;
        property = parsed ? transfer.Properties.Single() : null;
        converted = nativeConverted != 0;
        return parsed;
    }

    /// <summary>Parses a longhand by its local property ID into value snapshots.</summary>
    /// <param name="id">A longhand property ID from this specification.</param>
    /// <param name="value">RCSS value to parse.</param>
    /// <param name="properties">Parsed properties, or an empty dictionary when parsing fails.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParsePropertyDeclaration(byte id, string value, out IReadOnlyDictionary<byte, RmlStyleProperty> properties) =>
        TryParseDeclaration(id, value, false, out properties);

    /// <summary>Parses a shorthand by its local ID into value snapshots.</summary>
    /// <remarks>Use <see cref="TryParseShorthand"/> to also retrieve the original variable shorthand expression.</remarks>
    /// <param name="id">A shorthand ID from this specification.</param>
    /// <param name="value">RCSS value to parse.</param>
    /// <param name="properties">Parsed properties, or an empty dictionary when parsing fails.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParseShorthandDeclaration(byte id, string value, out IReadOnlyDictionary<byte, RmlStyleProperty> properties) =>
        TryParseDeclaration(id, value, true, out properties);

    private bool TryParseDeclaration(byte id, string value, bool shorthand, out IReadOnlyDictionary<byte, RmlStyleProperty> properties)
    {
        _ui.Guard();
        using var transfer = new StyleTransfer();
        var success = _ui.Check(Native.ParseEffectDeclaration(_kind, _name, id, shorthand, RmlUi.Text(value),
            transfer.Destination, out var ids)) != 0;
        properties = success ? ReadProperties(transfer, ids) : ReadOnlyDictionary<byte, RmlStyleProperty>.Empty;
        return success;
    }

    /// <summary>Parses a named declaration and snapshots all native dictionary entries it produced.</summary>
    /// <param name="name">A local property, local shorthand, or RCSS custom property name.</param>
    /// <param name="value">RCSS value to parse.</param>
    /// <param name="declaration">The declaration snapshot, or null when parsing fails.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParseDeclaration(string name, string value, [NotNullWhen(true)] out RmlEffectDeclaration? declaration) =>
        TryReadDeclaration(-1, false, name, value, out declaration);

    /// <summary>Parses and snapshots a longhand declaration by its local property ID.</summary>
    /// <param name="id">A longhand property ID from this specification.</param>
    /// <param name="value">RCSS value to parse.</param>
    /// <param name="declaration">The declaration snapshot, or null when parsing fails.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParseDeclaration(byte id, string value, [NotNullWhen(true)] out RmlEffectDeclaration? declaration) =>
        TryReadDeclaration(id, false, "", value, out declaration);

    /// <summary>Parses and snapshots a shorthand by its local ID, including any pending variable expression.</summary>
    /// <param name="id">A shorthand ID from this specification.</param>
    /// <param name="value">RCSS value to parse.</param>
    /// <param name="declaration">The declaration snapshot, or null when parsing fails.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParseShorthand(byte id, string value, [NotNullWhen(true)] out RmlEffectDeclaration? declaration) =>
        TryReadDeclaration(id, true, "", value, out declaration);

    private bool TryReadDeclaration(int id, bool shorthand, string name, string value, out RmlEffectDeclaration? declaration)
    {
        _ui.Guard();
        using var transfer = new StyleTransfer();
        if (_ui.Check(Native.EffectDeclarationSnapshot(_kind, _name, id, shorthand, id < 0 ? RmlUi.Name(name) : "",
                RmlUi.Text(value), transfer.Destination, out var ids, out var propertyCount, out var shorthandId)) == 0)
        {
            declaration = null;
            return false;
        }

        var properties = ReadProperties(transfer, ids, propertyCount);
        var remaining = transfer.Properties.Count - propertyCount;
        if (remaining > 1 || (remaining == 0 && shorthandId != 0))
            throw new RmlException("Invalid effect declaration metadata returned by RmlUi.");
        var extra = remaining == 1 ? transfer.Properties[propertyCount] : null;
        declaration = shorthandId == 0 ? new(properties, extra, null) : new(properties, null, new(checked((byte)shorthandId), extra!));
        return true;
    }

    /// <summary>Creates an empty native dictionary whose declarations use this specification.</summary>
    /// <remarks>The returned dictionary belongs to the current session. Dispose it when finished.</remarks>
    public RmlLocalPropertyDictionary CreatePropertyDictionary()
    {
        _ui.Guard();
        var handle = _ui.Check(Native.LocalPropertyDictionaryCreate(_kind, _name));
        try { return new(_ui, handle); }
        catch { _ui.DiscardPropertyDictionary(handle); throw; }
    }

    /// <summary>Returns a snapshot of the specification's default values keyed by local property ID.</summary>
    public IReadOnlyDictionary<byte, RmlStyleProperty> GetDefaultValues()
    {
        _ui.Guard();
        using var transfer = new StyleTransfer();
        _ui.Check(Native.EffectProperties(_kind, _name, "", "", true, transfer.Destination, out var ids));
        return ReadProperties(transfer, ids);
    }

    internal static IReadOnlyDictionary<byte, RmlStyleProperty> ReadProperties(StyleTransfer transfer, Native.PropertyIds ids) =>
        ReadProperties(transfer, ids, transfer.Properties.Count);

    private static IReadOnlyDictionary<byte, RmlStyleProperty> ReadProperties(StyleTransfer transfer, Native.PropertyIds ids, int count)
    {
        if ((uint)count > 128 || count > transfer.Properties.Count) throw new RmlException("Invalid effect property metadata returned by RmlUi.");
        var result = new Dictionary<byte, RmlStyleProperty>(count);
        for (int i = 0; i < count; i++) result.Add((byte)ids[i], transfer.Properties[i]);
        return new ReadOnlyDictionary<byte, RmlStyleProperty>(result);
    }
}

public sealed partial class RmlUi
{
    /// <summary>Finds a registered decorator's local property specification, or null if absent.</summary>
    /// <param name="name">Registered decorator name.</param>
    public RmlEffectSpecification? GetDecoratorSpecification(string name) => GetEffectSpecification(0, name);

    /// <summary>Finds a registered filter's local property specification, or null if absent.</summary>
    /// <param name="name">Registered filter name.</param>
    public RmlEffectSpecification? GetFilterSpecification(string name) => GetEffectSpecification(1, name);

    /// <summary>Finds a registered font effect's local property specification, or null if absent.</summary>
    /// <param name="name">Registered font-effect name.</param>
    public RmlEffectSpecification? GetFontEffectSpecification(string name) => GetEffectSpecification(2, name);

    private RmlEffectSpecification? GetEffectSpecification(int kind, string name)
    {
        Guard();
        name = Name(name);
        return Check(Native.HasEffectSpecification(kind, name)) == 0 ? null : new(this, kind, name);
    }
}
