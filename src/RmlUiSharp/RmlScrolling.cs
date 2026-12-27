using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Controls whether scrolling uses the context default, animates, or occurs immediately.</summary>
public enum RmlScrollBehavior
{
    /// <summary>Use the context's default scroll behavior.</summary>
    Auto,
    /// <summary>Animate the scroll.</summary>
    Smooth,
    /// <summary>Change the offset immediately.</summary>
    Instant
}

/// <summary>Alignment of an element within a scroll container.</summary>
public enum RmlScrollAlignment
{
    /// <summary>Align the top or left edges.</summary>
    Start,
    /// <summary>Align the centers.</summary>
    Center,
    /// <summary>Align the bottom or right edges.</summary>
    End,
    /// <summary>Move the smallest distance needed.</summary>
    Nearest,
    /// <summary>Keep an already visible element in place; otherwise center it.</summary>
    Adaptive
}

/// <summary>Which scrollable ancestors to adjust.</summary>
public enum RmlScrollParentage
{
    /// <summary>Adjust all scrollable ancestors as needed.</summary>
    All,
    /// <summary>Adjust only the closest scrollable ancestor.</summary>
    Closest
}

public sealed partial class RmlContext
{
    /// <summary>Sets the default behavior and speed for context-driven scrolling.</summary>
    /// <param name="behavior">Default scroll behavior.</param>
    /// <param name="speedFactor">Finite, strictly positive smooth-scrolling speed factor.</param>
    /// <returns>This context.</returns>
    public RmlContext SetDefaultScrollBehavior(RmlScrollBehavior behavior, float speedFactor = 1)
    {
        Guard();
        if (!Enum.IsDefined(behavior)) throw new ArgumentOutOfRangeException(nameof(behavior));
        if (!float.IsFinite(speedFactor) || speedFactor <= 0) throw new ArgumentOutOfRangeException(nameof(speedFactor));
        Ui.Check(Native.DefaultScroll(Name, (int)behavior, speedFactor));
        return this;
    }

    /// <summary>Removes a document from focus history and restores focus to the previous document.</summary>
    /// <param name="document">A document belonging to this context.</param>
    /// <returns>This context.</returns>
    public RmlContext UnfocusDocument(RmlDocument document)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(document);
        if (document.Context != this) throw new ArgumentException("The document belongs to another context.", nameof(document));
        Ui.Check(Native.UnfocusDocument(Name, document.Root.Id));
        return this;
    }
}

public sealed partial class RmlDocument
{
    /// <summary>Removes this document from focus history and restores focus to the previous document.</summary>
    /// <returns>This document.</returns>
    public RmlDocument Unfocus()
    {
        Context.UnfocusDocument(this);
        return this;
    }
}

public sealed partial class RmlElement
{
    /// <summary>Scrolls ancestors to make this element visible.</summary>
    /// <param name="vertical">Vertical alignment; defaults to start.</param>
    /// <param name="horizontal">Horizontal alignment; defaults to nearest.</param>
    /// <param name="behavior">Scroll behavior; defaults to instant.</param>
    /// <param name="parentage">Which scrollable ancestors to adjust.</param>
    /// <returns>This element.</returns>
    public RmlElement ScrollIntoView(RmlScrollAlignment vertical = RmlScrollAlignment.Start,
        RmlScrollAlignment horizontal = RmlScrollAlignment.Nearest,
        RmlScrollBehavior behavior = RmlScrollBehavior.Instant,
        RmlScrollParentage parentage = RmlScrollParentage.All)
    {
        if (!Enum.IsDefined(vertical)) throw new ArgumentOutOfRangeException(nameof(vertical));
        if (!Enum.IsDefined(horizontal)) throw new ArgumentOutOfRangeException(nameof(horizontal));
        if (!Enum.IsDefined(behavior)) throw new ArgumentOutOfRangeException(nameof(behavior));
        if (!Enum.IsDefined(parentage)) throw new ArgumentOutOfRangeException(nameof(parentage));
        return Changed(Native.ScrollIntoView(Id, (int)vertical, (int)horizontal, (int)behavior, (int)parentage));
    }

    /// <summary>Scrolls ancestors to align this element with the top or bottom edge.</summary>
    /// <param name="alignWithTop">Use the top edge when true and the bottom edge when false.</param>
    /// <returns>This element.</returns>
    public RmlElement ScrollIntoView(bool alignWithTop) =>
        ScrollIntoView(alignWithTop ? RmlScrollAlignment.Start : RmlScrollAlignment.End);

    /// <summary>Scrolls this element to the requested offset.</summary>
    /// <param name="x">Horizontal offset in pixels.</param>
    /// <param name="y">Vertical offset in pixels.</param>
    /// <param name="behavior">Scroll behavior; defaults to instant.</param>
    /// <returns>This element.</returns>
    public RmlElement ScrollTo(float x, float y, RmlScrollBehavior behavior = RmlScrollBehavior.Instant)
    {
        if (!float.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(x));
        if (!float.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(y));
        if (!Enum.IsDefined(behavior)) throw new ArgumentOutOfRangeException(nameof(behavior));
        return Changed(Native.ScrollTo(Id, x, y, (int)behavior));
    }

    /// <summary>Scrolls this element to the requested offset.</summary>
    /// <param name="offset">Horizontal and vertical offsets in pixels.</param>
    /// <param name="behavior">Scroll behavior; defaults to instant.</param>
    /// <returns>This element.</returns>
    public RmlElement ScrollTo(Vector2 offset, RmlScrollBehavior behavior = RmlScrollBehavior.Instant) =>
        ScrollTo(offset.X, offset.Y, behavior);
}
