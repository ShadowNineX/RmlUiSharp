using System.Numerics;
using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

// Callbacks append copies to this list synchronously. No native iterator escapes.
internal readonly ref struct StyleTransfer()
{
    private readonly GCHandle<List<RmlStyleProperty>> _handle = new([]);
    internal nuint Destination => (nuint)GCHandle<List<RmlStyleProperty>>.ToIntPtr(_handle);
    internal List<RmlStyleProperty> Properties => _handle.Target!;
    public void Dispose() => _handle.Dispose();
}

public sealed partial class RmlUi
{
    /// <summary>Parses an RCSS declaration through RmlUi's registered parsers, expanding shorthand properties.</summary>
    /// <param name="name">Name of a property, shorthand or custom property.</param>
    /// <param name="value">Value in RCSS syntax.</param>
    /// <param name="properties">Parsed properties, or an empty list if parsing failed.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParsePropertyDeclaration(string name, string value, out IReadOnlyList<RmlStyleProperty> properties)
    {
        Guard();
        using var transfer = new StyleTransfer();
        var parsed = Check(Native.ParsePropertyDeclaration(Name(name), Text(value), transfer.Destination)) != 0;
        properties = transfer.Properties.AsReadOnly();
        return parsed;
    }

    /// <summary>Parses an RCSS longhand by its registered property ID and snapshots the resulting declaration.</summary>
    /// <param name="id">A built-in or session-registered longhand ID.</param>
    /// <param name="value">Value in RCSS syntax. Variable references remain unresolved.</param>
    /// <param name="properties">Parsed properties, or an empty list if parsing failed.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParsePropertyDeclaration(RmlPropertyId id, string value, out IReadOnlyList<RmlStyleProperty> properties) =>
        TryParseDeclarationById((int)id, false, value, out properties);

    /// <summary>Parses an RCSS shorthand by its registered shorthand ID and snapshots the resulting declarations.</summary>
    /// <param name="id">A built-in or session-registered shorthand ID.</param>
    /// <param name="value">Value in RCSS syntax.</param>
    /// <param name="properties">Parsed longhands or an empty list if parsing failed. Variable shorthands include the original expression and longhand placeholders.</param>
    /// <returns>Whether RmlUi accepted the declaration.</returns>
    public bool TryParseShorthandDeclaration(RmlShorthandId id, string value, out IReadOnlyList<RmlStyleProperty> properties) =>
        TryParseDeclarationById((int)id, true, value, out properties);

    private bool TryParseDeclarationById(int id, bool shorthand, string value, out IReadOnlyList<RmlStyleProperty> properties)
    {
        Guard();
        using var transfer = new StyleTransfer();
        var parsed = Check(Native.ParsePropertyDeclarationId(id, shorthand, Text(value), transfer.Destination)) != 0;
        properties = transfer.Properties.AsReadOnly();
        return parsed;
    }
}

public sealed partial class RmlElement
{
    /// <summary>Sets the inline transform to a single <c>matrix3d</c> primitive and returns this element.</summary>
    /// <param name="matrix">A matrix in the same row-vector layout used by <see cref="RmlMatrix"/> and managed renderers.</param>
    /// <exception cref="ArgumentOutOfRangeException">The matrix contains a nonfinite coefficient.</exception>
    public RmlElement SetTransform(Matrix4x4 matrix)
    {
        using var property = new RmlTransformBuilder().AddMatrix(matrix).Build(Ui);
        return SetStyle(property);
    }

    /// <summary>Gets the computed positioning mode after layout.</summary>
    public RmlPosition Position => (RmlPosition)Ui.Check(Native.ElementPosition(Id));

    /// <summary>Gets the computed display mode after layout.</summary>
    public RmlDisplay Display => (RmlDisplay)Ui.Check(Native.ElementDisplay(Id));

    /// <summary>Gets the computed float mode after layout.</summary>
    public RmlFloat Float => (RmlFloat)Ui.Check(Native.ElementFloat(Id));

    /// <summary>Gets a property snapshot including inheritance and defaults, or null for an unknown property.</summary>
    /// <remarks>Update the context before reading properties that use cascading variables.</remarks>
    public RmlStyleProperty? GetStyleProperty(string name) => ReadStyleProperty(name, false);

    /// <summary>Reads an inherited, inline, or default property as a supported variant type.</summary>
    /// <typeparam name="T">A supported destination of <see cref="RmlVariant.TryConvert{T}"/>.</typeparam>
    /// <param name="name">The property name.</param>
    /// <param name="defaultValue">The fallback for missing, opaque, incompatible, or out-of-range values.</param>
    /// <returns>The converted value or the supplied fallback.</returns>
    /// <remarks>Update the context before reading properties that use cascading variables. Numeric values
    /// retain their declared magnitude in the property's unit. Use the snapshot overload for formatted RCSS text.</remarks>
    public T GetStyleProperty<T>(string name, T defaultValue) where T : notnull =>
        ConvertStyleProperty(GetStyleProperty(name), defaultValue);

    private static T ConvertStyleProperty<T>(RmlStyleProperty? property, T defaultValue) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(defaultValue);
        return RmlVariant.TryConvert<T>(property?.Value, out var value) ? value : defaultValue;
    }

    /// <summary>Gets an inline or stylesheet property without resolving variables or inheritance, or null if absent.</summary>
    public RmlStyleProperty? GetLocalStyleProperty(string name) => ReadStyleProperty(name, true);

    private RmlStyleProperty? ReadStyleProperty(string name, bool local)
    {
        using var transfer = new StyleTransfer();
        Ui.Check(Native.StyleProperty(Id, RmlUi.Name(name), local, transfer.Destination));
        return transfer.Properties.SingleOrDefault();
    }

    /// <summary>Gets a snapshot of ordinary inline properties, excluding stylesheet rules and custom variables.</summary>
    public IReadOnlyList<RmlStyleProperty> GetLocalStyleProperties()
    {
        using var transfer = new StyleTransfer();
        Ui.Check(Native.LocalStyleProperties(Id, transfer.Destination));
        return transfer.Properties.AsReadOnly();
    }

    /// <summary>Snapshots properties from inline declarations and matching rules in RmlUi's iteration order.</summary>
    /// <param name="filterInheritedBy">Optionally restrict results to properties inherited by this element in the same document.</param>
    public IReadOnlyList<RmlStyleProperty> IterateLocalProperties(RmlElement? filterInheritedBy = null)
    {
        var id = Id;
        if (filterInheritedBy is not null && filterInheritedBy._document != _document)
            throw new ArgumentException("The inheritance filter must belong to the same document.", nameof(filterInheritedBy));
        using var transfer = new StyleTransfer();
        Ui.Check(Native.IterateLocalProperties(id, filterInheritedBy?.Id ?? 0, transfer.Destination));
        return transfer.Properties.AsReadOnly();
    }

    /// <summary>Resolves a length to pixels using this element's font, density and viewport. Other numeric units return zero.</summary>
    public float ResolveLength(RmlNumericValue value) => ResolveStyleValue(value, 0, true);

    /// <summary>Resolves an RCSS number, percentage, length or angle to its native canonical units.</summary>
    /// <param name="value">The value to resolve.</param>
    /// <param name="baseValue">The amount scaled by a unitless number or percentage.</param>
    public float ResolveNumericValue(RmlNumericValue value, float baseValue) => ResolveStyleValue(value, baseValue, false);

    private float ResolveStyleValue(RmlNumericValue value, float baseValue, bool length)
    {
        value.Validate();
        if (!float.IsFinite(baseValue)) throw new ArgumentOutOfRangeException(nameof(baseValue));
        Ui.Check(Native.ResolveStyleValue(Id, value.Number, value.Unit, baseValue, length, out var result));
        return result;
    }
}
