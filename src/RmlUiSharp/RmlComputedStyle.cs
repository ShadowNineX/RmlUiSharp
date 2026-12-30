namespace RmlUiSharp;

/// <summary>Unit of a native computed length, before the layout engine resolves percentages.</summary>
public enum RmlComputedLengthUnit
{
    /// <summary>A length specified as auto.</summary>
    Auto,
    /// <summary>Computed pixels.</summary>
    Pixels,
    /// <summary>Percentage of the reference size.</summary>
    Percentage
}

/// <summary>A computed CSS length, in pixels, percentage or auto.</summary>
public readonly record struct RmlComputedLength(RmlComputedLengthUnit Unit, float Value)
{
    /// <summary>Resolves pixels or percentages using a definite nonnegative base size.</summary>
    /// <remarks>Auto and percentages without a definite base return <paramref name="defaultValue"/>, matching native RmlUi.</remarks>
    public float Resolve(float baseValue, float defaultValue = 0) => Unit switch
    {
        RmlComputedLengthUnit.Pixels => Value,
        RmlComputedLengthUnit.Percentage when baseValue >= 0 => Value * 0.01f * baseValue,
        RmlComputedLengthUnit.Percentage or RmlComputedLengthUnit.Auto => defaultValue,
        _ => throw new ArgumentOutOfRangeException(nameof(Unit))
    };
}

/// <summary>Read-only snapshot of resolved values from RmlUi's native ComputedValues object.</summary>
/// <remarks>Update the context before reading. Percentages and auto may remain unresolved until layout.
/// The snapshot owns copies of its values. Ordinary values have no declaration source or cascade specificity. Computed metadata is prefixed with @.</remarks>
public sealed class RmlComputedStyle
{
    internal RmlComputedStyle(IReadOnlyDictionary<string, RmlStyleProperty> properties,
        IReadOnlyList<RmlComputedAnimation> animations, RmlComputedTransitionList transitions,
        IReadOnlyList<RmlComputedTransformPrimitive> transform) =>
        (Properties, Animations, Transitions, Transform) = (properties, animations, transitions, transform);

    /// <summary>Named values and computed metadata. The snapshot does not change as styles are updated.</summary>
    public IReadOnlyDictionary<string, RmlStyleProperty> Properties { get; }
    /// <summary>Keyframe animation declarations in their native order. An empty list means no animations are declared.</summary>
    public IReadOnlyList<RmlComputedAnimation> Animations { get; }
    /// <summary>Computed transition mode and parameters, including expanded shorthand properties.</summary>
    public RmlComputedTransitionList Transitions { get; }
    /// <summary>Primitives of the element's computed local transform in native order. Layout-dependent operands retain their units.</summary>
    public IReadOnlyList<RmlComputedTransformPrimitive> Transform { get; }
    /// <summary>Gets one computed value by its RCSS property name or computed metadata name.</summary>
    public RmlStyleProperty this[string name] => Properties[name];
    /// <summary>Looks up a computed length, including unresolved percentages and auto.</summary>
    public RmlComputedLength GetLength(string name)
    {
        var property = this[name];
        return property.Unit switch
        {
            RmlUnit.Px => new(RmlComputedLengthUnit.Pixels, property.NumericValue.Number),
            RmlUnit.Percent => new(RmlComputedLengthUnit.Percentage, property.NumericValue.Number),
            RmlUnit.Keyword when property.Value is string text && text == "auto" => new(RmlComputedLengthUnit.Auto, 0),
            _ => throw new InvalidOperationException($"'{name}' is not a computed length.")
        };
    }
    /// <summary>Gets a computed scalar number or pixel length.</summary>
    public float GetNumber(string name)
    {
        var property = this[name];
        return property.Unit is RmlUnit.Number or RmlUnit.Px ? property.NumericValue.Number
            : throw new InvalidOperationException($"'{name}' is not a computed number or pixel length.");
    }
    /// <summary>Gets a computed color, with straight alpha.</summary>
    public RmlColor GetColor(string name) => this[name].Value is RmlColor color ? color
        : throw new InvalidOperationException($"'{name}' is not a computed color.");
    /// <summary>Gets a native keyword as its corresponding managed style enum.</summary>
    /// <remarks>Use the enum corresponding to the requested RCSS property.</remarks>
    public T GetKeyword<T>(string name) where T : struct, Enum => this[name].Value is int value
        ? (T)Enum.ToObject(typeof(T), value) : throw new InvalidOperationException($"'{name}' is not a computed keyword.");
    /// <summary>Returns a computed string, such as font-family, cursor or language.</summary>
    public string GetString(string name) => this[name].Value is string value ? value
        : throw new InvalidOperationException($"'{name}' is not a computed string.");
    /// <summary>Computed width, before layout resolves auto or percentages.</summary>
    public RmlComputedLength Width => GetLength("width");
    /// <summary>Computed height, before layout resolves auto or percentages.</summary>
    public RmlComputedLength Height => GetLength("height");
    /// <summary>Computed z-index, or null when the native value is auto.</summary>
    public float? ZIndex
    {
        get
        {
            var property = this["z-index"];
            return property.Unit == RmlUnit.Keyword ? null : property.NumericValue.Number;
        }
    }
    /// <summary>Inherited and resolved font size in pixels.</summary>
    public float FontSize => GetNumber("font-size");
    /// <summary>Computed line height in pixels.</summary>
    public float LineHeight => GetNumber("line-height");
    /// <summary>Line height passed to inheriting elements as a unitless font-size multiplier or resolved pixels.</summary>
    public RmlNumericValue LineHeightInheritance => this["@line-height-inheritance"].NumericValue;
    /// <summary>Computed effective opacity.</summary>
    public float Opacity => GetNumber("opacity");
    /// <summary>Computed foreground color.</summary>
    public RmlColor Color => GetColor("color");
    /// <summary>Computed background color.</summary>
    public RmlColor BackgroundColor => GetColor("background-color");
    /// <summary>Computed positioning mode.</summary>
    public RmlPosition Position => GetKeyword<RmlPosition>("position");
    /// <summary>Computed display mode.</summary>
    public RmlDisplay Display => GetKeyword<RmlDisplay>("display");
    /// <summary>Whether the element has a computed decorator.</summary>
    public bool HasDecorator => Flag("@has-decorator");
    /// <summary>Whether the element has a computed filter.</summary>
    public bool HasFilter => Flag("@has-filter");
    /// <summary>Whether the element has a computed backdrop filter.</summary>
    public bool HasBackdropFilter => Flag("@has-backdrop-filter");
    /// <summary>Whether the element has a computed font effect.</summary>
    public bool HasFontEffect => Flag("@has-font-effect");
    /// <summary>Whether the element has a local transform.</summary>
    public bool HasLocalTransform => Flag("@has-local-transform");
    /// <summary>Whether the element has a local perspective.</summary>
    public bool HasLocalPerspective => Flag("@has-local-perspective");
    /// <summary>Whether the element has a mask image.</summary>
    public bool HasMaskImage => Flag("@has-mask-image");
    /// <summary>Whether the element has a box shadow.</summary>
    public bool HasBoxShadow => Flag("@has-box-shadow");
    private bool Flag(string name) => this[name].Value is true;
}

public sealed partial class RmlElement
{
    /// <summary>Captures the native computed style values for this element after the context has been updated.</summary>
    public RmlComputedStyle GetComputedStyle()
    {
        var id = Id;
        using var transfer = new StyleTransfer();
        Ui.Check(Interop.Native.ComputedStyleProperties(id, transfer.Destination));
        var motion = Interop.Callbacks.SnapshotComputedMotion(Ui, id);
        return new(transfer.Properties.ToDictionary(property => property.Name, StringComparer.Ordinal).AsReadOnly(),
            motion.Animations, motion.Transitions, motion.Transform);
    }
}
