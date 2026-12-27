using System.Collections.ObjectModel;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A read-only view of a registered decorator, filter, or font-effect property specification.</summary>
/// <remarks>The view belongs to its RmlUi session and resolves the registered effect on each operation.
/// Property IDs are local to this specification. Property snapshot names are empty because these IDs are not global RCSS property IDs.</remarks>
public sealed class RmlEffectSpecification
{
    private readonly RmlUi _ui;
    private readonly int _kind;
    private readonly string _name;

    internal RmlEffectSpecification(RmlUi ui, int kind, string name) => (_ui, _kind, _name) = (ui, kind, name);

    /// <summary>Gets the registered effect name.</summary>
    public string Name { get { _ui.Guard(); return _name; } }

    /// <summary>Looks up a local property ID, or returns null when the name is not a longhand property.</summary>
    /// <param name="name">Property name in this effect's specification.</param>
    public byte? GetPropertyId(string name)
    {
        _ui.Guard();
        var id = _ui.Check(Native.EffectPropertyId(_kind, _name, RmlUi.Name(name)));
        return id == 0 ? null : checked((byte)id);
    }

    /// <summary>Gets a snapshot of a property's default value, or null if the property is unknown.</summary>
    /// <param name="name">Property name in this effect's specification.</param>
    public RmlStyleProperty? GetDefaultValue(string name)
    {
        var id = GetPropertyId(name);
        if (id is null) return null;
        return GetDefaultValues().GetValueOrDefault(id.Value);
    }

    /// <summary>Parses an effect property or shorthand into local property IDs and value snapshots.</summary>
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

    /// <summary>Returns a snapshot of the effect's default values keyed by local property ID.</summary>
    public IReadOnlyDictionary<byte, RmlStyleProperty> GetDefaultValues()
    {
        _ui.Guard();
        using var transfer = new StyleTransfer();
        _ui.Check(Native.EffectProperties(_kind, _name, "", "", true, transfer.Destination, out var ids));
        return ReadProperties(transfer, ids);
    }

    internal static IReadOnlyDictionary<byte, RmlStyleProperty> ReadProperties(StyleTransfer transfer, Native.PropertyIds ids)
    {
        if (transfer.Properties.Count > 128) throw new RmlException("Invalid effect property metadata returned by RmlUi.");
        var result = new Dictionary<byte, RmlStyleProperty>(transfer.Properties.Count);
        for (int i = 0; i < transfer.Properties.Count; i++) result.Add((byte)ids[i], transfer.Properties[i]);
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
