using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlElement
{
    /// <summary>Gets the number of layout boxes, including the main box.</summary>
    public int BoxCount => checked((int)Ui.Check(Native.BoxCount(Id)));

    /// <summary>Gets a snapshot of the main layout box.</summary>
    public RmlBox GetBox() => GetBox(0, out _);

    /// <summary>Gets a snapshot of a layout box and its position relative to the main box.</summary>
    /// <param name="index">Zero for the main box. Out-of-range indices also return the main box.</param>
    /// <param name="offset">Offset from the top-left corner of the main border area, in pixels.</param>
    public RmlBox GetBox(int index, out Vector2 offset)
    {
        Ui.Check(Native.ElementBox(Id, index, out var box, out offset));
        return box;
    }

    /// <summary>Gets RmlUi's geometry for rendering a layout box.</summary>
    /// <param name="fillArea">The border, padding or content area.</param>
    /// <param name="index">Zero for the main box. Out-of-range indices also return the main box.</param>
    public RmlRenderBox GetRenderBox(RmlBoxArea fillArea = RmlBoxArea.Padding, int index = 0)
    {
        if (fillArea is < RmlBoxArea.Border or > RmlBoxArea.Content)
            throw new ArgumentOutOfRangeException(nameof(fillArea));
        Ui.Check(Native.ElementRenderBox(Id, fillArea, index, out var result));
        return result;
    }

    /// <summary>Replaces the main layout box and removes all additional boxes.</summary>
    /// <remarks>A subsequent layout pass can replace these dimensions.</remarks>
    public RmlElement SetBox(RmlBox box)
    {
        box.Validate();
        return Changed(Native.SetElementBox(Id, in box, false, 0, 0));
    }

    /// <summary>Adds an auxiliary layout box at a pixel offset from the main border area.</summary>
    public RmlElement AddBox(RmlBox box, Vector2 offset)
    {
        box.Validate();
        CheckPoint(offset, nameof(offset));
        return Changed(Native.SetElementBox(Id, in box, true, offset.X, offset.Y));
    }

    /// <summary>Gets the area used for clipping this element's content.</summary>
    public RmlBoxArea ClipArea => (RmlBoxArea)Ui.Check(Native.ClipArea(Id));

    /// <summary>Sets the area used for clipping this element's content.</summary>
    public RmlElement SetClipArea(RmlBoxArea area) => Changed(Native.SetClipArea(Id, CheckedArea(area)));

    /// <summary>Sets the dimensions of the scrollable overflow rectangle in pixels.</summary>
    /// <param name="size">Dimensions covering the children and the element's padding area.</param>
    /// <param name="clampScrollOffset">Clamp the scroll offset when the dimensions change.</param>
    public RmlElement SetScrollableOverflowRectangle(Vector2 size, bool clampScrollOffset)
    {
        CheckPoint(size, nameof(size));
        return Changed(Native.SetOverflowRectangle(Id, size.X, size.Y, clampScrollOffset));
    }

    /// <summary>Positions the main border area relative to an ancestor or the root coordinate system.</summary>
    /// <param name="offset">Position in pixels relative to the offset parent's border corner.</param>
    /// <param name="offsetParent">An ancestor in the same document, or null for no offset parent.</param>
    /// <param name="fixedPosition">Keep the offset fixed when the parent scrolls.</param>
    public RmlElement SetOffset(Vector2 offset, RmlElement? offsetParent, bool fixedPosition = false)
    {
        var id = Id;
        CheckPoint(offset, nameof(offset));
        if (offsetParent is not null && (offsetParent._document != _document || offsetParent.Id == id || !offsetParent.Contains(this)))
            throw new ArgumentException("The offset parent must be an ancestor in the same document.", nameof(offsetParent));
        return Changed(Native.SetElementOffset(id, offset.X, offset.Y, offsetParent?.Id ?? 0, fixedPosition));
    }

    /// <summary>Gets an area's top-left position in pixels relative to the offset parent's border area.</summary>
    public Vector2 GetRelativeOffset(RmlBoxArea area = RmlBoxArea.Content) => ReadOffset(area, false);

    /// <summary>Gets an area's top-left position in pixels relative to the root element.</summary>
    public Vector2 GetAbsoluteOffset(RmlBoxArea area = RmlBoxArea.Content) => ReadOffset(area, true);

    /// <summary>Gets the current font engine's borrowed face handle, or zero when no face is resolved.</summary>
    /// <remarks>Only the current font engine can interpret this value. Never free it or retain it across font invalidation.</remarks>
    public nuint FontFaceHandle
    {
        get { Ui.Check(Native.FontFaceHandle(Id, out var handle)); return handle; }
    }

    private Vector2 ReadOffset(RmlBoxArea area, bool absolute)
    {
        Ui.Check(Native.ElementOffset(Id, CheckedArea(area), absolute, out var offset));
        return offset;
    }

    private static RmlBoxArea CheckedArea(RmlBoxArea area) => area is >= RmlBoxArea.Margin and <= RmlBoxArea.Content
        ? area : throw new ArgumentOutOfRangeException(nameof(area));

    private static void CheckPoint(Vector2 value, string name)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y)) throw new ArgumentOutOfRangeException(name);
    }
}
