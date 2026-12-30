using System.Numerics;
using System.Text;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlElement
{
    /// <summary>Gets the owning context's density-independent pixel ratio, or 1 for an element without a context.</summary>
    public float DensityIndependentPixelRatio
    {
        get
        {
            Ui.Check(Native.ElementScale(Id, out var scale));
            return scale;
        }
    }

    /// <summary>Copies metrics for the font face currently resolved for this element.</summary>
    /// <param name="metrics">The copied metrics, or the default value if no face is resolved.</param>
    /// <returns>Whether the element has a resolved font face.</returns>
    /// <remarks>Update the context after a style change or reattaching an element whose font resources were released. The result can outlive the element and session.</remarks>
    public bool TryGetFontMetrics(out RmlFontMetrics metrics)
    {
        var found = Ui.Check(Native.ElementFontMetrics(Id, out var value)) != 0;
        metrics = value.ToManaged();
        return found;
    }

    /// <summary>Measures text in pixels using this element's current font and shaping settings.</summary>
    /// <param name="text">The text to measure.</param>
    /// <param name="previousCharacter">An optional preceding Unicode character for kerning.</param>
    /// <returns>The font engine's width, or zero when no font face is resolved.</returns>
    public int MeasureText(string text, Rune? previousCharacter = null)
    {
        Ui.Check(Native.ElementMeasureText(Id, RmlUi.Text(text), (uint)(previousCharacter?.Value ?? 0), out var width));
        return width;
    }

    /// <summary>Tries to find the native projected border bounds, including box-shadow ink overflow.</summary>
    /// <param name="bounds">The window-space rectangle in pixels, or zero on failure.</param>
    /// <returns>Whether native RmlUi could project the bounds.</returns>
    /// <remarks>Filter overflow and descendant ink are excluded. Render after an update to prepare changed transforms.</remarks>
    public bool TryGetWindowBounds(out RmlBounds bounds) => ReadWindowBounds(-1, out bounds);

    /// <summary>Tries to find the window-space bounds of a specific layout area after projection.</summary>
    /// <param name="area">The layout area of the main box to project.</param>
    /// <param name="bounds">The window-space rectangle in pixels, or zero on failure.</param>
    /// <returns>Whether native RmlUi could project the bounds.</returns>
    /// <remarks>Render after an update to prepare changed transforms.</remarks>
    public bool TryGetWindowBounds(RmlBoxArea area, out RmlBounds bounds) => ReadWindowBounds((int)CheckedArea(area), out bounds);

    /// <summary>Gets the rectangular region reported by RmlUi's rectangle-only clipping query.</summary>
    /// <param name="forceClipSelf">Include this element's border area even if its content does not normally clip.</param>
    /// <returns>The native rectangle in layout coordinates, or null when no rectangle applies.</returns>
    /// <remarks>Transforms and clip masks are excluded. This query does not change rendering state.</remarks>
    public RmlClip? GetScissorRegion(bool forceClipSelf = false) =>
        Ui.Check(Native.ElementScissorRegion(Id, forceClipSelf, out var region)) != 0 ? region : null;

    /// <summary>Runs native layout for this element and its contents in the supplied containing block.</summary>
    /// <param name="containingBlock">The containing block's nonnegative content dimensions in pixels.</param>
    /// <returns>This element.</returns>
    /// <remarks>Use this when manually laying out a custom element. The context normally lays out document elements during updates.</remarks>
    public RmlElement FormatLayout(Vector2 containingBlock)
    {
        CheckContainingBlock(containingBlock);
        return Changed(Native.FormatElementLayout(Id, containingBlock.X, containingBlock.Y));
    }

    /// <summary>Builds a box from this element's resolved style and intrinsic dimensions.</summary>
    /// <param name="containingBlock">The containing block's nonnegative content dimensions in pixels.</param>
    /// <param name="inline">Use the native inline box rules.</param>
    /// <returns>The calculated box without applying it to the element.</returns>
    /// <remarks>A content dimension of −1 means native layout has yet to resolve that automatic size.</remarks>
    public RmlBox BuildLayoutBox(Vector2 containingBlock, bool inline = false)
    {
        CheckContainingBlock(containingBlock);
        Ui.Check(Native.BuildElementBox(Id, containingBlock.X, containingBlock.Y, inline, out var box));
        return box;
    }

    /// <summary>Sizes this element and positions its margin box in its parent's content area.</summary>
    /// <param name="offset">The distance in pixels from the selected edges of the parent's content area.</param>
    /// <param name="anchor">The parent edges from which to apply the offset. The right and bottom edges take precedence on their axes.</param>
    /// <returns>Whether the element had a parent and was positioned.</returns>
    /// <remarks>A subsequent automatic layout can replace these dimensions and offsets.</remarks>
    public bool TryPositionInParent(Vector2 offset, RmlPositionAnchor anchor = RmlPositionAnchor.TopLeft)
    {
        CheckPoint(offset, nameof(offset));
        if ((anchor & ~(RmlPositionAnchor.TopLeft | RmlPositionAnchor.BottomRight)) != 0)
            throw new ArgumentOutOfRangeException(nameof(anchor));
        return Ui.Check(Native.PositionElementInParent(Id, offset.X, offset.Y, anchor)) != 0;
    }

    private bool ReadWindowBounds(int area, out RmlBounds bounds) => Ui.Check(Native.ElementWindowBounds(Id, area, out bounds)) != 0;

    private static void CheckContainingBlock(Vector2 containingBlock)
    {
        CheckPoint(containingBlock, nameof(containingBlock));
        if (containingBlock.X < 0 || containingBlock.Y < 0)
            throw new ArgumentOutOfRangeException(nameof(containingBlock));
    }
}
