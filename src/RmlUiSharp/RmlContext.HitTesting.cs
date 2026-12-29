using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlContext
{
    private RmlElement? ResolveContextElement(long result)
    {
        var id = Ui.Check(result);
        return id == 0 ? null : ResolveAttachedElement(id);
    }

    internal RmlElement ResolveAttachedElement(long id)
    {
        var document = TrackDocument(Ui.Check(Native.ElementDocument(Name, id)));
        return new RmlElement(document, id);
    }

    /// <summary>Gets the hovered document element, or null when none is hovered or the context root is hovered.</summary>
    public RmlElement? HoverElement { get { Guard(); return ResolveContextElement(Native.ContextElement(Name, false)); } }

    /// <summary>Gets the focused document element, or null when none is focused or focus is on the synthetic context root.</summary>
    public RmlElement? FocusElement { get { Guard(); return ResolveContextElement(Native.ContextElement(Name, true)); } }

    /// <summary>Gets the hovered document element or the synthetic context root.</summary>
    /// <remarks>Both properties of the result are null when no element is hovered.</remarks>
    public RmlContextElement HoverTarget => GetContextTarget(focus: false);

    /// <summary>Gets the focused document element or the synthetic context root.</summary>
    /// <remarks>Both properties of the result are null when no element is focused.</remarks>
    public RmlContextElement FocusTarget => GetContextTarget(focus: true);

    private RmlContextElement GetContextTarget(bool focus)
    {
        Guard();
        long handle = 0;
        Ui.Check(Native.ContextTarget(Name, focus, ref handle));
        return ResolveContextElementHandle(handle);
    }

    /// <summary>Finds the deepest visible element at a point in context pixel coordinates.</summary>
    /// <param name="point">Point in context pixel coordinates.</param>
    /// <param name="ignoreElement">An attached element whose subtree is excluded, or null.</param>
    /// <param name="searchRoot">An attached element that limits the search, or null for the full context.</param>
    /// <returns>The matching document element, or null if no document element matches.</returns>
    /// <remarks>Update the context before hit testing after layout changes. The synthetic context root is returned as null.</remarks>
    public RmlElement? GetElementAtPoint(Vector2 point, RmlElement? ignoreElement = null, RmlElement? searchRoot = null)
    {
        var (ignore, root) = ValidateHitTest(point, ignoreElement, searchRoot);
        return ResolveContextElement(Native.ElementAtPoint(Name, point.X, point.Y, ignore, root));
    }

    /// <summary>Finds the deepest visible element or synthetic context root at a point in context pixel coordinates.</summary>
    /// <param name="point">Point in context pixel coordinates.</param>
    /// <param name="ignoreElement">An attached document element whose subtree is excluded, or null.</param>
    /// <param name="searchRoot">An attached document element that limits the search, or null for the full context.</param>
    /// <returns>A result with both properties null when no element matches.</returns>
    /// <remarks>Update the context before hit testing after layout changes.</remarks>
    public RmlContextElement HitTest(Vector2 point, RmlElement? ignoreElement = null, RmlElement? searchRoot = null)
    {
        var (ignore, root) = ValidateHitTest(point, ignoreElement, searchRoot);
        long handle = 0;
        Ui.Check(Native.ContextHitTest(Name, point.X, point.Y, ignore, root, ref handle));
        return ResolveContextElementHandle(handle);
    }

    private (long Ignore, long Root) ValidateHitTest(Vector2 point, RmlElement? ignoreElement, RmlElement? searchRoot)
    {
        Guard();
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y)) throw new ArgumentOutOfRangeException(nameof(point));
        long Validate(RmlElement? element, string parameter)
        {
            if (element is null) return 0;
            var id = element.Id;
            if (element.OwnerContext != this) throw new ArgumentException("The element belongs to another context.", parameter);
            return id;
        }
        return (Validate(ignoreElement, nameof(ignoreElement)), Validate(searchRoot, nameof(searchRoot)));
    }
}

public sealed partial class RmlElement
{
    internal RmlContext OwnerContext => _document.Context;
}
