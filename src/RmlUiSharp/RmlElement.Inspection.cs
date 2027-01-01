using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlElement
{
    /// <summary>Gets the space-separated class names on this element.</summary>
    public string ClassNames => Ui.Read(Native.ClassNames(Id));

    /// <summary>Replaces all class names with a space-separated list.</summary>
    public RmlElement SetClassNames(string names) => Changed(Native.SetClassNames(Id, RmlUi.Utf8Text(names)));

    /// <summary>Sets the element's ID attribute.</summary>
    public RmlElement SetElementId(string value) => Changed(Native.SetElementId(Id, RmlUi.Utf8Text(value)));

    /// <summary>Gets the RmlUi element address, optionally including pseudo-classes and parents.</summary>
    public string GetAddress(bool includePseudoClasses = false, bool includeParents = true) =>
        Ui.Read(Native.ElementAddress(Id, includePseudoClasses, includeParents));

    /// <summary>Checks whether this element contains the specified element.</summary>
    public bool Contains(RmlElement other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Ui.Check(Native.ElementContains(Id, other.Id)) != 0;
    }

    /// <summary>Checks whether this element has the same RmlUi native class as another element.</summary>
    /// <param name="exemplar">A live element whose registered native class supplies the comparison type.</param>
    /// <param name="includeDerived">Whether a subclass of the exemplar's native class also matches.</param>
    /// <remarks>The comparison uses the RmlUi type hierarchy. Tags and CSS class names have no effect.</remarks>
    public bool MatchesNativeClassOf(RmlElement exemplar, bool includeDerived = false)
    {
        ArgumentNullException.ThrowIfNull(exemplar);
        return Ui.Check(Native.ElementMatchesNativeClass(Id, exemplar.Id, includeDerived)) != 0;
    }

    private RmlElement? InspectionRelative(long result)
    {
        var id = Ui.Check(result);
        return id == 0 ? null : new(_document, id);
    }

    /// <summary>Gets the deepest focused descendant, or this element when it has no focused child.</summary>
    public RmlElement? FocusLeaf => InspectionRelative(Native.FocusLeaf(Id));
    /// <summary>Gets the offset parent within the document, if any.</summary>
    /// <exception cref="RmlException">The detached element may have stale layout information.</exception>
    public RmlElement? OffsetParent => InspectionRelative(Native.OffsetParent(Id));
    /// <summary>Gets the closest scrollable container within the document, if any.</summary>
    public RmlElement? ClosestScrollableContainer => InspectionRelative(Native.ClosestScrollableContainer(Id));
    /// <summary>Gets the first DOM child, if any.</summary>
    public RmlElement? FirstChild => InspectionRelative(Native.FirstChild(Id));
    /// <summary>Gets the last DOM child, if any.</summary>
    public RmlElement? LastChild => InspectionRelative(Native.LastChild(Id));
    /// <summary>Gets whether this element has DOM children.</summary>
    public bool HasChildNodes => Ui.Check(Native.HasChildNodes(Id)) != 0;
    /// <summary>Gets the number of attributes.</summary>
    public int AttributeCount => checked((int)Ui.Check(Native.AttributeCount(Id)));
    /// <summary>Gets the number of children, optionally including internal non-DOM children.</summary>
    public int GetChildCount(bool includeNonDom = false) => checked((int)Ui.Check(Native.AllChildCount(Id, includeNonDom)));

    /// <summary>Gets a read-only snapshot of a direct child in native order, or null if out of range.</summary>
    /// <param name="index">Zero-based child index.</param>
    /// <param name="includeNonDom">Include non-DOM children such as native scrollbar widgets after the DOM children.</param>
    public RmlElementChildSnapshot? GetChildSnapshot(int index, bool includeNonDom = false) =>
        Callbacks.ReadChildSnapshot(Ui, Id, index, includeNonDom);

    /// <summary>Gets a live read-only view of a direct child in native order, or null if out of range.</summary>
    /// <param name="index">Zero-based child index.</param>
    /// <param name="includeNonDom">Include internal non-DOM children after the DOM children.</param>
    public RmlElementChildView? GetChildView(int index, bool includeNonDom = false) =>
        Relative(includeNonDom ? 4 : 3, index) is { } child ? new(child) : null;

    /// <summary>Gets whether this is a replaced element.</summary>
    public bool IsReplaced => Ui.Check(Native.IsReplaced(Id)) != 0;

    /// <summary>Checks visibility, optionally considering ancestor visibility.</summary>
    public bool GetVisibility(bool includeAncestors = false) => Ui.Check(Native.ElementVisible(Id, includeAncestors)) != 0;

    /// <summary>Attempts to focus this element, optionally requesting a visible focus indication.</summary>
    public bool TryFocus(bool focusVisible = false) => Ui.Check(Native.FocusVisible(Id, focusVisible)) != 0;

    /// <summary>Checks whether a point on the element's plane lies within its native bounds or custom hit shape.</summary>
    /// <remarks>Project a screen point with <see cref="TryProject"/> to account for the element's transform.</remarks>
    public bool IsPointWithin(float x, float y)
    {
        var id = Id;
        if (!float.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x));
        if (!float.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(y));
        return Ui.Check(Native.PointWithin(id, x, y)) != 0;
    }

    /// <summary>Gets a locally assigned style property, or null if none is assigned.</summary>
    public string? GetLocalStyle(string name)
    {
        var value = Ui.Read(Native.LocalProperty(Id, RmlUi.Name(name)));
        return value.Length == 0 ? null : value;
    }

    /// <summary>Gets the upstream event-dispatcher summary for diagnostics.</summary>
    public string DispatcherSummary => Ui.Read(Native.DispatcherSummary(Id));

    /// <summary>Gets the element's current owner document, or null while detached.</summary>
    public RmlDocument? OwnerDocument => Ui.Check(Native.ElementHasDocument(Id)) != 0 ? _document : null;

    /// <summary>Gets the element's current context, or null while detached.</summary>
    public RmlContext? Context => Ui.Check(Native.ElementHasContext(Id)) != 0 ? _document.Context : null;
}
