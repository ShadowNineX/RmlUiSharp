using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Provides live inspection of an element's native style declarations.</summary>
/// <remarks>Each operation uses the element on its session thread. Returned property snapshots
/// and copied declarations are independent of later edits to the element.</remarks>
public sealed class RmlElementStyle
{
    private readonly RmlElement _element;
    private readonly RmlUi _ui;
    private enum Lookup { SpecifiedProperty, ResolvedLocalProperty, SpecifiedCustomProperty, SpecifiedShorthand }

    internal RmlElementStyle(RmlElement element, RmlUi ui) => (_element, _ui) = (element, ui);

    /// <summary>Gets whether properties or custom variables have changed and need style recomputation.</summary>
    public bool HasDirtyProperties => _ui.Check(Native.ElementStyleIsDirty(_element.Id)) != 0;

    /// <summary>Gets an ordinary cascaded declaration before substituting variables.</summary>
    /// <param name="id">A registered longhand ID.</param>
    /// <returns>The specified declaration, including inherited declarations or defaults, or null for an unknown ID.</returns>
    public RmlStyleProperty? GetSpecifiedProperty(RmlPropertyId id) =>
        Read(Lookup.SpecifiedProperty, (int)id, "");

    /// <summary>Gets a local longhand after substituting variables.</summary>
    /// <param name="id">A registered longhand ID.</param>
    /// <returns>The resolved inline or matching rule value, or null if absent or unresolved.</returns>
    /// <remarks>Update the context before reading cascaded declarations or shorthand expansions.</remarks>
    public RmlStyleProperty? GetResolvedLocalProperty(RmlPropertyId id) =>
        Read(Lookup.ResolvedLocalProperty, (int)id, "");

    /// <summary>Gets a custom property before substituting variables, including inherited declarations.</summary>
    /// <param name="name">The custom property name, including its leading two hyphens.</param>
    /// <returns>The original declaration or null if absent.</returns>
    public RmlStyleProperty? GetSpecifiedCustomProperty(string name)
    {
        RmlUi.Name(name);
        if (name.Length <= 2 || !name.StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException("Expected a custom property name beginning with two hyphens.", nameof(name));
        return Read(Lookup.SpecifiedCustomProperty, 0, name);
    }

    /// <summary>Gets a pending variable shorthand expression according to the native cascade.</summary>
    /// <param name="id">A registered shorthand ID.</param>
    /// <returns>The original shorthand expression or null if absent. Expanded shorthands have no expression entry.</returns>
    public RmlStyleProperty? GetSpecifiedShorthand(RmlShorthandId id) =>
        Read(Lookup.SpecifiedShorthand, (int)id, "");

    /// <summary>Resolves a keyframe declaration against this element using the same variable rules as RCSS animation.</summary>
    /// <param name="name">Name of a keyframes rule in the element's current stylesheet.</param>
    /// <param name="blockIndex">Zero-based index in the rule's ordered blocks, as returned by <see cref="RmlStyleSheet.GetKeyframes"/>.</param>
    /// <param name="id">A registered longhand ID.</param>
    /// <returns>A property snapshot, or null if the sheet, rule, block or property is absent or the value cannot resolve.</returns>
    /// <remarks>Update the context before reading cascaded declarations. This query does not start an animation or apply the value.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="blockIndex"/> is negative.</exception>
    public RmlStyleProperty? GetResolvedKeyframeProperty(string name, int blockIndex, RmlPropertyId id)
    {
        var element = _element.Id;
        ArgumentOutOfRangeException.ThrowIfNegative(blockIndex);
        using var transfer = new StyleTransfer();
        _ui.Check(Native.InspectResolvedKeyframeProperty(element, RmlUi.Name(name), blockIndex, (int)id, transfer.Destination));
        return transfer.Properties.SingleOrDefault();
    }

    /// <summary>Copies the inline style dictionary, including custom properties and pending variable shorthands.</summary>
    /// <returns>A mutable, independently owned native dictionary to dispose when finished.</returns>
    public RmlPropertyDictionary CopyInlineDeclarations()
    {
        var id = _element.Id;
        var ui = _ui;
        var copy = ui.CreatePropertyDictionary();
        try
        {
            ui.Check(Native.CopyElementInlineStyles(id, copy.GetHandle(ui)));
            return copy;
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    /// <summary>Resolves an RCSS length against this element's current layout or typography.</summary>
    /// <param name="value">Length, number or percentage to resolve.</param>
    /// <param name="target">The reference used by relative numbers and percentages.</param>
    /// <returns>The native resolved length in pixels.</returns>
    /// <exception cref="RmlException">The numeric unit cannot be resolved as a length.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The reference target is invalid.</exception>
    /// <remarks>Update the context before reading layout-dependent lengths. Parent font size also changes how em units are resolved.</remarks>
    public float ResolveRelativeLength(RmlNumericValue value, RmlRelativeTarget target)
    {
        value.Validate();
        if (!Enum.IsDefined(target)) throw new ArgumentOutOfRangeException(nameof(target));
        _ui.Check(Native.ResolveElementRelativeLength(_element.Id, value.Number, value.Unit, target, out var result));
        return result;
    }

    /// <summary>Resolves a length, number or percentage using a registered longhand's native relative target.</summary>
    /// <param name="id">A built-in or session-registered longhand ID.</param>
    /// <param name="value">The value to resolve against the element's layout or typography.</param>
    /// <returns>The native resolved length in pixels.</returns>
    /// <remarks>Update the context before resolving layout-dependent values. The supplied value is evaluated independently of this element's declarations.</remarks>
    /// <exception cref="RmlException">The property ID is unknown or the numeric unit cannot represent a length.</exception>
    public float ResolvePropertyRelativeLength(RmlPropertyId id, RmlNumericValue value)
    {
        value.Validate();
        _ui.Check(Native.ResolvePropertyRelativeLength(_element.Id, (int)id, value.Number, value.Unit, out var result));
        return result;
    }

    private RmlStyleProperty? Read(Lookup kind, int key, string name)
    {
        using var transfer = new StyleTransfer();
        _ui.Check(Native.InspectElementStyle(_element.Id, (int)kind, key, name, transfer.Destination));
        return transfer.Properties.SingleOrDefault();
    }
}

public sealed partial class RmlElement
{
    /// <summary>Gets a live view of this element's native style declarations.</summary>
    /// <returns>A view bound to the element's lifetime.</returns>
    public RmlElementStyle GetStyle()
    {
        _ = Id;
        return new(this, Ui);
    }
}
