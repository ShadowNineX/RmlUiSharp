using System.Numerics;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Tests;

public sealed class BoxTests
{
    private static readonly RmlBox Box = new(new(100, 50), new(1, 2, 3, 4), new(5, 6, 7, 8), new(9, 10, 11, 12));

    [Fact]
    public void SizesAndPositionsMatchRmlUiBoxAreas()
    {
        Assert.Equal(new Vector2(100, 50), Box.GetSize());
        Assert.Equal(new Vector2(100, 50), Box.GetSize(RmlBoxArea.Content));
        Assert.Equal(new Vector2(122, 70), Box.GetSize(RmlBoxArea.Padding));
        Assert.Equal(new Vector2(136, 82), Box.GetSize(RmlBoxArea.Border));
        Assert.Equal(new Vector2(142, 86), Box.GetSize(RmlBoxArea.Margin));
        Assert.Equal(new Vector2(-4, -1), Box.GetPosition(RmlBoxArea.Margin));
        Assert.Equal(Vector2.Zero, Box.GetPosition(RmlBoxArea.Border));
        Assert.Equal(new Vector2(8, 5), Box.GetPosition(RmlBoxArea.Padding));
        Assert.Equal(new Vector2(20, 14), Box.GetPosition());
        Assert.Equal(new Vector2(6, 4), Box.GetFrameSize(RmlBoxArea.Margin));
        Assert.Equal(new Vector2(14, 12), Box.GetFrameSize(RmlBoxArea.Border));
        Assert.Equal(new Vector2(22, 20), Box.GetFrameSize(RmlBoxArea.Padding));
        Assert.Equal(Box.Content, Box.GetFrameSize(RmlBoxArea.Content));
    }

    [Fact]
    public void EdgeAndAcrossOperationsAreImmutableAndAllowNegativeValues()
    {
        Assert.Equal(10, Box.GetEdge(RmlBoxArea.Padding, RmlBoxEdge.Right));
        Assert.Equal(18, Box.GetCumulativeEdge(RmlBoxArea.Content, RmlBoxEdge.Right));
        Assert.Equal(6, Box.GetCumulativeEdge(RmlBoxArea.Border, RmlBoxEdge.Top));
        Assert.Equal(36, Box.GetSizeAcross(RmlBoxDirection.Horizontal, RmlBoxArea.Border, RmlBoxArea.Padding));
        Assert.Equal(32, Box.GetSizeAcross(RmlBoxDirection.Vertical, RmlBoxArea.Border, RmlBoxArea.Padding));
        Assert.Equal(142, Box.GetSizeAcross(RmlBoxDirection.Horizontal, RmlBoxArea.Margin));
        Assert.Equal(50, Box.GetSizeAcross(RmlBoxDirection.Vertical, RmlBoxArea.Content));
        var changed = Box.WithEdge(RmlBoxArea.Margin, RmlBoxEdge.Left, -3);
        Assert.Equal(-3, changed.GetEdge(RmlBoxArea.Margin, RmlBoxEdge.Left));
        Assert.Equal(4, Box.Margin.Left);
        Assert.Equal(new Vector2(3, -1), changed.GetPosition(RmlBoxArea.Margin));
        Assert.Equal(Box with { Margin = Box.Margin with { Left = -3 } }, changed);
    }

    [Fact]
    public void RenderBoxAndSequentialLayoutsMatchNativeData()
    {
        var renderBox = new RmlRenderBox(new(100, 50), new(4, 5), new(1, 2, 3, 4), new(5, 6, 7, 8));
        Assert.Equal(new Vector2(4, 1), renderBox.FillOffset);
        Assert.Equal(16, Marshal.SizeOf<RmlEdges>());
        Assert.Equal(16, Marshal.SizeOf<RmlCorners>());
        Assert.Equal(56, Marshal.SizeOf<RmlBox>());
        Assert.Equal(48, Marshal.SizeOf<RmlRenderBox>());
    }

    [Fact]
    public void InvalidAreasEdgesDirectionsAndSizesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.GetSize((RmlBoxArea)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.GetPosition((RmlBoxArea)(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.GetEdge(RmlBoxArea.Content, RmlBoxEdge.Top));
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.GetEdge(RmlBoxArea.Border, (RmlBoxEdge)4));
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.WithEdge(RmlBoxArea.Content, RmlBoxEdge.Top, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.WithEdge(RmlBoxArea.Border, RmlBoxEdge.Top, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.GetCumulativeEdge(RmlBoxArea.Content, (RmlBoxEdge)(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.GetSizeAcross((RmlBoxDirection)2, RmlBoxArea.Margin));
        Assert.Throws<ArgumentException>(() => Box.GetSizeAcross(RmlBoxDirection.Horizontal, RmlBoxArea.Padding, RmlBoxArea.Border));
        Assert.Throws<ArgumentOutOfRangeException>(() => Box.GetFrameSize((RmlBoxArea)4));
    }
}
