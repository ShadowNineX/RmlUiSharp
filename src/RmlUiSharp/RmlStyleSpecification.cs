using System.Diagnostics.CodeAnalysis;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>The reference used to resolve relative property values.</summary>
public enum RmlRelativeTarget
{
    /// <summary>No reference is needed.</summary>
    None,
    /// <summary>The width of the containing block.</summary>
    ContainingBlockWidth,
    /// <summary>The height of the containing block.</summary>
    ContainingBlockHeight,
    /// <summary>The current element's font size.</summary>
    FontSize,
    /// <summary>The parent element's font size.</summary>
    ParentFontSize,
    /// <summary>The current element's line height.</summary>
    LineHeight
}

/// <summary>A snapshot of one property definition in the session's RCSS specification.</summary>
/// <param name="Id">Identifier registered by RmlUi.</param>
/// <param name="Name">Canonical RCSS name.</param>
/// <param name="IsInherited">Whether the property inherits from the parent element.</param>
/// <param name="IsLayoutForced">Whether changing this property requires layout.</param>
/// <param name="RelativeTarget">Reference used when resolving relative units.</param>
/// <param name="DefaultValue">The registered default value.</param>
public sealed record RmlPropertyDefinition(RmlPropertyId Id, string Name, bool IsInherited, bool IsLayoutForced,
    RmlRelativeTarget RelativeTarget, RmlStyleProperty DefaultValue);

/// <summary>A reusable property parsed by the current RmlUi session.</summary>
/// <remarks>Dispose on the UI thread after applying the value. Elements and animations retain their own copies.</remarks>
public sealed class RmlParsedProperty : IDisposable
{
    private readonly RmlUi _owner;
    private readonly RmlStyleProperty _value;
    private long _handle;

    internal RmlParsedProperty(RmlUi owner, long handle, RmlPropertyId id, RmlStyleProperty value) =>
        (_owner, _handle, Id, _value) = (owner, handle, id, value);

    /// <summary>Gets the property identifier accepted by the parser.</summary>
    public RmlPropertyId Id { get; }

    /// <summary>Gets a managed snapshot that can be kept after this handle is disposed.</summary>
    public RmlStyleProperty Value
    {
        get
        {
            GetHandle(_owner);
            return _value;
        }
    }

    /// <summary>Formats this property through its native definition and returns both outputs of GetValue.</summary>
    /// <returns>Owned text and the native conversion flag. RmlUi 6.3 returns false for keywords even
    /// when the text contains a matching keyword name.</returns>
    /// <exception cref="ObjectDisposedException">This property or its session has been disposed.</exception>
    public (string Text, bool Converted) GetDefinitionValue()
    {
        var text = _owner.Read(Native.PropertyDefinitionValue(GetHandle(_owner), out var converted));
        return (text, converted != 0);
    }

    /// <summary>Copies the transform primitives stored by this property in native order.</summary>
    /// <param name="transform">The owned snapshot, or null when the property has no concrete transform.</param>
    /// <returns>Whether the property contains a native transform list.</returns>
    /// <remarks>Operands retain the units stored by RmlUi, including layout-dependent units.
    /// The snapshot remains readable after the property and its session are disposed.</remarks>
    public bool TryGetTransform([NotNullWhen(true)] out IReadOnlyList<RmlComputedTransformPrimitive>? transform) =>
        Callbacks.TrySnapshotParsedTransform(_owner, GetHandle(_owner), out transform);

    /// <summary>Copies the summaries of the font effects already instantiated for this property.</summary>
    /// <param name="effects">The owned summaries, or null when the property has no font effects.</param>
    /// <returns>Whether the property contains an instantiated font effect list.</returns>
    /// <remarks>RmlUi orders back-layer effects first. The snapshot can outlive the property and its session.
    /// Use <see cref="RmlElement.TryGetParsedStyleProperty"/> to copy a resolved element property before inspecting it.</remarks>
    public bool TryGetFontEffects([NotNullWhen(true)] out IReadOnlyList<RmlFontEffect>? effects) =>
        Callbacks.TrySnapshotParsedFontEffects(_owner, GetHandle(_owner), out effects);

    internal long GetHandle(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(_handle == 0 || _owner.IsDisposed, this);
        if (_owner != ui) throw new ArgumentException("The property belongs to another RmlUi session.", nameof(ui));
        _owner.Guard();
        return _handle;
    }

    /// <summary>Releases the native value. Session disposal also releases any remaining values.</summary>
    public void Dispose()
    {
        if (_handle == 0) return;
        if (!_owner.IsDisposed)
        {
            _owner.Guard();
            _owner.Check(Native.ReleaseProperty(_handle));
        }
        _handle = 0;
    }
}

public sealed partial class RmlUi
{
    /// <summary>Looks up an RCSS property, returning <see cref="RmlPropertyId.Invalid"/> for an unknown name.</summary>
    public RmlPropertyId GetPropertyId(string name)
    {
        Guard();
        return (RmlPropertyId)Check(Native.PropertyId(Name(name)));
    }

    /// <summary>Looks up an RCSS shorthand, returning <see cref="RmlShorthandId.Invalid"/> for an unknown name.</summary>
    public RmlShorthandId GetShorthandId(string name)
    {
        Guard();
        return (RmlShorthandId)Check(Native.ShorthandId(Name(name)));
    }

    /// <summary>Gets a registered property's canonical name or null for an unregistered identifier.</summary>
    public string? GetPropertyName(RmlPropertyId id)
    {
        Guard();
        return Read(Native.PropertyName((int)id)) is { Length: > 0 } name ? name : null;
    }

    /// <summary>Gets a registered shorthand's canonical name or null for an unregistered identifier.</summary>
    public string? GetShorthandName(RmlShorthandId id)
    {
        Guard();
        return Read(Native.ShorthandName((int)id)) is { Length: > 0 } name ? name : null;
    }

    /// <summary>Returns the registered property definition or null for an unknown name.</summary>
    public RmlPropertyDefinition? GetPropertyDefinition(string name) => GetPropertyDefinition(GetPropertyId(name));

    /// <summary>Returns the registered property definition or null for an unregistered identifier.</summary>
    public RmlPropertyDefinition? GetPropertyDefinition(RmlPropertyId id)
    {
        Guard();
        using var transfer = new StyleTransfer();
        if (Check(Native.DescribeProperty((int)id, transfer.Destination, out var metadata)) == 0) return null;
        var value = transfer.Properties.Single();
        return new(id, value.Name, metadata.Inherited != 0, metadata.LayoutForced != 0, metadata.RelativeTarget, value);
    }

    private enum PropertyGroup { All, Inherited, Layout, Shorthand }

    private IReadOnlyList<RmlPropertyId> ReadPropertyIds(PropertyGroup group, RmlShorthandId shorthand = default)
    {
        Guard();
        var count = checked((int)Check(Native.RegisteredProperties((int)group, (int)shorthand, out var ids)));
        return Array.AsReadOnly(ids[..count].ToArray());
    }

    /// <summary>Gets a snapshot of all registered property identifiers.</summary>
    public IReadOnlyList<RmlPropertyId> GetRegisteredProperties() => ReadPropertyIds(PropertyGroup.All);

    /// <summary>Gets the identifiers of properties that inherit from parent elements.</summary>
    public IReadOnlyList<RmlPropertyId> GetRegisteredInheritedProperties() => ReadPropertyIds(PropertyGroup.Inherited);

    /// <summary>Gets the identifiers of properties that cause layout to be recalculated.</summary>
    public IReadOnlyList<RmlPropertyId> GetRegisteredPropertiesForcingLayout() => ReadPropertyIds(PropertyGroup.Layout);

    /// <summary>Recursively expands a shorthand into distinct property IDs. Unknown shorthands return an empty list.</summary>
    public IReadOnlyList<RmlPropertyId> GetShorthandUnderlyingProperties(RmlShorthandId id) =>
        ReadPropertyIds(PropertyGroup.Shorthand, id);

    /// <summary>Parses one longhand value for reuse across elements and animations in this session.</summary>
    /// <param name="id">A registered property identifier.</param>
    /// <param name="value">RCSS text accepted by the property's registered parsers.</param>
    /// <param name="property">The reusable native value to dispose after use, or null on failure.</param>
    /// <returns>Whether a parser accepted the value.</returns>
    public bool TryParseProperty(RmlPropertyId id, string value, [NotNullWhen(true)] out RmlParsedProperty? property)
    {
        Guard();
        using var transfer = new StyleTransfer();
        var handle = Native.ParseProperty((int)id, Text(value), transfer.Destination);
        return TryAdoptParsedProperty(id, handle, transfer, out property);
    }

    // All parsed-property producers use the same checked ownership transfer, including
    // release of a positive native handle when a managed callback fails.
    internal bool TryAdoptParsedProperty(RmlPropertyId id, long handle, StyleTransfer transfer,
        [NotNullWhen(true)] out RmlParsedProperty? property)
    {
        try
        {
            Check(handle);
            property = handle == 0 ? null : new(this, handle, id, transfer.Properties.Single());
            return property is not null;
        }
        catch
        {
            if (handle > 0) Native.ReleaseProperty(handle);
            throw;
        }
    }
}

public sealed partial class RmlElement
{
    /// <summary>Gets a style property by ID, including inherited and default values. Returns null for an unknown ID.</summary>
    public RmlStyleProperty? GetStyleProperty(RmlPropertyId id) => ReadStyleProperty(id, false);

    /// <summary>Reads an inherited, inline, or default property by ID as a supported variant type.</summary>
    /// <typeparam name="T">A supported destination of <see cref="RmlVariant.TryConvert{T}"/>.</typeparam>
    /// <param name="id">The property identifier.</param>
    /// <param name="defaultValue">The fallback for missing, opaque, incompatible, or out-of-range values.</param>
    /// <returns>The converted value or the supplied fallback.</returns>
    /// <remarks>Update the context before reading properties that use cascading variables. Numeric values
    /// retain their declared magnitude in the property's unit. Use the snapshot overload for formatted RCSS text.</remarks>
    public T GetStyleProperty<T>(RmlPropertyId id, T defaultValue) where T : notnull =>
        ConvertStyleProperty(GetStyleProperty(id), defaultValue);

    /// <summary>Gets a local property by ID without applying inheritance or defaults. Returns null if absent.</summary>
    public RmlStyleProperty? GetLocalStyleProperty(RmlPropertyId id) => ReadStyleProperty(id, true);

    /// <summary>Copies a native style longhand, including an inherited or default value, for reuse within the session.</summary>
    /// <param name="id">A registered property identifier.</param>
    /// <param name="property">The reusable native value to dispose after use, or null if unavailable.</param>
    /// <returns>Whether the element had a concrete value for this property.</returns>
    /// <remarks>The copy retains the native unit and declaration source and can outlive the element and document.</remarks>
    public bool TryGetParsedStyleProperty(RmlPropertyId id, [NotNullWhen(true)] out RmlParsedProperty? property) =>
        TryRetainStyleProperty(id, false, out property);

    /// <summary>Copies a native local style longhand without applying inheritance or defaults.</summary>
    /// <param name="id">A registered property identifier.</param>
    /// <param name="property">The reusable native value to dispose after use, or null if unavailable.</param>
    /// <returns>Whether a local style rule or inline declaration supplied a concrete value.</returns>
    public bool TryGetParsedLocalStyleProperty(RmlPropertyId id, [NotNullWhen(true)] out RmlParsedProperty? property) =>
        TryRetainStyleProperty(id, true, out property);

    private bool TryRetainStyleProperty(RmlPropertyId id, bool local, [NotNullWhen(true)] out RmlParsedProperty? property)
    {
        using var transfer = new StyleTransfer();
        var handle = Native.RetainElementStyleProperty(Id, (int)id, local, transfer.Destination);
        return Ui.TryAdoptParsedProperty(id, handle, transfer, out property);
    }

    private RmlStyleProperty? ReadStyleProperty(RmlPropertyId id, bool local)
    {
        using var transfer = new StyleTransfer();
        Ui.Check(Native.StylePropertyById(Id, (int)id, local, transfer.Destination));
        return transfer.Properties.SingleOrDefault();
    }

    /// <summary>Parses and applies an inline RCSS longhand by its registered session property ID.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The property ID is not registered.</exception>
    public RmlElement SetStyle(RmlPropertyId id, string value) => Changed(Native.SetProperty(Id,
        Ui.GetPropertyName(id) ?? throw new ArgumentOutOfRangeException(nameof(id)), RmlUi.Text(value)));

    /// <summary>Parses and applies an inline RCSS shorthand by its registered session shorthand ID.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The shorthand ID is not registered.</exception>
    public RmlElement SetStyle(RmlShorthandId id, string value) => Changed(Native.SetProperty(Id,
        Ui.GetShorthandName(id) ?? throw new ArgumentOutOfRangeException(nameof(id)), RmlUi.Text(value)));

    /// <summary>Applies an already parsed property as an inline style and returns this element.</summary>
    public RmlElement SetStyle(RmlParsedProperty property)
    {
        ArgumentNullException.ThrowIfNull(property);
        return Changed(Native.SetParsedProperty(Id, property.GetHandle(Ui)));
    }

    /// <summary>Removes the inline property with this ID and returns this element.</summary>
    public RmlElement RemoveStyle(RmlPropertyId id) => Changed(Native.RemovePropertyById(Id, (int)id));
}
