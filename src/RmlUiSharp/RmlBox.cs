using System.Numerics;
using System.Runtime.InteropServices;

namespace RmlUiSharp;

/// <summary>One of the four concentric areas of a CSS box, ordered from outside to inside.</summary>
public enum RmlBoxArea
{
    /// <summary>The outer margin area.</summary>
    Margin,
    /// <summary>The border area.</summary>
    Border,
    /// <summary>The padding area.</summary>
    Padding,
    /// <summary>The content area.</summary>
    Content
}

/// <summary>An edge of a CSS box.</summary>
public enum RmlBoxEdge
{
    /// <summary>The top edge.</summary>
    Top,
    /// <summary>The right edge.</summary>
    Right,
    /// <summary>The bottom edge.</summary>
    Bottom,
    /// <summary>The left edge.</summary>
    Left
}

/// <summary>A direction across a box.</summary>
public enum RmlBoxDirection
{
    /// <summary>Measure from top to bottom.</summary>
    Vertical,
    /// <summary>Measure from left to right.</summary>
    Horizontal
}

/// <summary>Edge sizes ordered clockwise from the top.</summary>
/// <param name="Top">Top edge.</param><param name="Right">Right edge.</param>
/// <param name="Bottom">Bottom edge.</param><param name="Left">Left edge.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlEdges(float Top, float Right, float Bottom, float Left);

/// <summary>Corner sizes ordered clockwise from the top left.</summary>
/// <param name="TopLeft">Top-left corner.</param><param name="TopRight">Top-right corner.</param>
/// <param name="BottomRight">Bottom-right corner.</param><param name="BottomLeft">Bottom-left corner.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlCorners(float TopLeft, float TopRight, float BottomRight, float BottomLeft);

/// <summary>Content dimensions and the surrounding margin, border, and padding edge sizes.</summary>
/// <param name="Content">Content dimensions.</param><param name="Margin">Margin edge sizes.</param>
/// <param name="Border">Border edge sizes.</param><param name="Padding">Padding edge sizes.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlBox(Vector2 Content, RmlEdges Margin = default, RmlEdges Border = default, RmlEdges Padding = default)
{
    /// <summary>Gets the content size.</summary>
    public Vector2 GetSize() => Content;

    /// <summary>Gets the size of an area including all inner areas.</summary>
    public Vector2 GetSize(RmlBoxArea area)
    {
        CheckArea(area);
        var result = Content;
        for (var i = (int)area; i <= (int)RmlBoxArea.Padding; i++) result += GetFrameSize((RmlBoxArea)i);
        return result;
    }

    /// <summary>Gets the area's top-left position relative to the border area's top-left corner.</summary>
    public Vector2 GetPosition(RmlBoxArea area = RmlBoxArea.Content)
    {
        CheckArea(area);
        var result = new Vector2(-Margin.Left, -Margin.Top);
        for (var i = 0; i < (int)area; i++)
        {
            var edges = Edges((RmlBoxArea)i);
            result += new Vector2(edges.Left, edges.Top);
        }
        return result;
    }

    /// <summary>Gets the size of an edge of the margin, border, or padding.</summary>
    public float GetEdge(RmlBoxArea area, RmlBoxEdge edge)
    {
        var edges = Edges(area);
        return edge switch
        {
            RmlBoxEdge.Top => edges.Top, RmlBoxEdge.Right => edges.Right,
            RmlBoxEdge.Bottom => edges.Bottom, RmlBoxEdge.Left => edges.Left,
            _ => throw new ArgumentOutOfRangeException(nameof(edge))
        };
    }

    /// <summary>Returns a copy with the specified margin, border, or padding edge changed.</summary>
    public RmlBox WithEdge(RmlBoxArea area, RmlBoxEdge edge, float size)
    {
        var edges = Edges(area);
        if (!float.IsFinite(size)) throw new ArgumentOutOfRangeException(nameof(size));
        edges = edge switch
        {
            RmlBoxEdge.Top => edges with { Top = size }, RmlBoxEdge.Right => edges with { Right = size },
            RmlBoxEdge.Bottom => edges with { Bottom = size }, RmlBoxEdge.Left => edges with { Left = size },
            _ => throw new ArgumentOutOfRangeException(nameof(edge))
        };
        return area switch
        {
            RmlBoxArea.Margin => this with { Margin = edges }, RmlBoxArea.Border => this with { Border = edges },
            RmlBoxArea.Padding => this with { Padding = edges }, _ => throw new ArgumentOutOfRangeException(nameof(area))
        };
    }

    /// <summary>Gets the sum of an edge from the margin through the requested area.</summary>
    public float GetCumulativeEdge(RmlBoxArea area, RmlBoxEdge edge)
    {
        CheckArea(area);
        if ((uint)edge > (uint)RmlBoxEdge.Left) throw new ArgumentOutOfRangeException(nameof(edge));
        float result = 0;
        for (var i = 0; i <= Math.Min((int)area, (int)RmlBoxArea.Padding); i++) result += GetEdge((RmlBoxArea)i, edge);
        return result;
    }

    /// <summary>Measures the included areas along a direction, from an outer area through an inner area.</summary>
    public float GetSizeAcross(RmlBoxDirection direction, RmlBoxArea area, RmlBoxArea areaEnd = RmlBoxArea.Content)
    {
        if ((uint)direction > (uint)RmlBoxDirection.Horizontal) throw new ArgumentOutOfRangeException(nameof(direction));
        CheckArea(area);
        CheckArea(areaEnd);
        if (area > areaEnd) throw new ArgumentException("The outer area must not be inside the end area.", nameof(areaEnd));
        var result = areaEnd == RmlBoxArea.Content ? (direction == RmlBoxDirection.Horizontal ? Content.X : Content.Y) : 0;
        for (var i = (int)area; i <= (int)areaEnd && i < (int)RmlBoxArea.Content; i++)
        {
            var frame = GetFrameSize((RmlBoxArea)i);
            result += direction == RmlBoxDirection.Horizontal ? frame.X : frame.Y;
        }
        return result;
    }

    /// <summary>Gets the size contributed by an individual area, excluding its inner areas.</summary>
    public Vector2 GetFrameSize(RmlBoxArea area)
    {
        CheckArea(area);
        if (area == RmlBoxArea.Content) return Content;
        var edges = Edges(area);
        return new(edges.Left + edges.Right, edges.Top + edges.Bottom);
    }

    private RmlEdges Edges(RmlBoxArea area) => area switch
    {
        RmlBoxArea.Margin => Margin, RmlBoxArea.Border => Border, RmlBoxArea.Padding => Padding,
        _ => throw new ArgumentOutOfRangeException(nameof(area))
    };

    private static void CheckArea(RmlBoxArea area)
    {
        if ((uint)area > (uint)RmlBoxArea.Content) throw new ArgumentOutOfRangeException(nameof(area));
    }

    internal void Validate()
    {
        static bool Finite(RmlEdges e) => float.IsFinite(e.Top) && float.IsFinite(e.Right) && float.IsFinite(e.Bottom) && float.IsFinite(e.Left);
        if (!float.IsFinite(Content.X) || !float.IsFinite(Content.Y) || !Finite(Margin) || !Finite(Border) || !Finite(Padding))
            throw new ArgumentOutOfRangeException(nameof(RmlBox), "Box components must be finite.");
    }
}

/// <summary>Dimensions and border data used to render a box.</summary>
/// <param name="FillSize">Fill dimensions.</param><param name="BorderOffset">Border position relative to the main box's border corner.</param>
/// <param name="BorderWidths">Border widths.</param><param name="BorderRadius">Corner radii.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct RmlRenderBox(Vector2 FillSize, Vector2 BorderOffset, RmlEdges BorderWidths, RmlCorners BorderRadius)
{
    /// <summary>Gets the fill's offset from the border area's top-left corner.</summary>
    public Vector2 FillOffset => new(BorderWidths.Left, BorderWidths.Top);

    /// <summary>Gets the fill bounds relative to the main box's border corner.</summary>
    public RmlBounds FillBounds
    {
        get
        {
            var position = BorderOffset + FillOffset;
            return new(position.X, position.Y, FillSize.X, FillSize.Y);
        }
    }
}
