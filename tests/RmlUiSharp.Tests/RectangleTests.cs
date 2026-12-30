using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RectangleTests
{
    [Fact]
    public void BoundsFactoriesAndAccessorsUseNativeCorners()
    {
        var topLeft = new Vector2(-2, -3);
        var bottomRight = new Vector2(6, 9);
        var value = RmlBounds.FromCorners(topLeft, bottomRight);

        Assert.Equal(RmlBounds.FromPositionSize(topLeft, new(8, 12)), value);
        Assert.Equal(new RmlBounds(-2, -3, 0, 0), RmlBounds.FromPosition(topLeft));
        Assert.Equal(new RmlBounds(0, 0, 8, 12), RmlBounds.FromSize(new(8, 12)));
        Assert.Equal(topLeft, value.Position);
        Assert.Equal(new Vector2(8, 12), value.Size);
        Assert.Equal(topLeft, value.TopLeft);
        Assert.Equal(new Vector2(6, -3), value.TopRight);
        Assert.Equal(bottomRight, value.BottomRight);
        Assert.Equal(new Vector2(-2, 9), value.BottomLeft);
        Assert.Equal(new Vector2(2, 3), value.Center);
        Assert.Equal((-2f, -3f, 6f, 9f), (value.Left, value.Top, value.Right, value.Bottom));
    }

    [Fact]
    public void ClipFactoriesAndAccessorsUseNativeIntegerRounding()
    {
        var value = RmlClip.FromCorners((-5, -4), (0, 3));
        Assert.Equal(RmlClip.FromPositionSize((-5, -4), (5, 7)), value);
        Assert.Equal(new RmlClip(-5, -4, 0, 0), RmlClip.FromPosition((-5, -4)));
        Assert.Equal(new RmlClip(0, 0, 5, 7), RmlClip.FromSize((5, 7)));
        Assert.Equal((-5, -4), value.Position);
        Assert.Equal((5, 7), value.Size);
        Assert.Equal((-5, -4), value.TopLeft);
        Assert.Equal((0, -4), value.TopRight);
        Assert.Equal((0, 3), value.BottomRight);
        Assert.Equal((-5, 3), value.BottomLeft);
        Assert.Equal((-2, 0), value.Center);
        Assert.Equal((-5, -4, 0, 3), (value.Left, value.Top, value.Right, value.Bottom));
    }

    [Fact]
    public void BoundsCanExtendTranslateAndJoin()
    {
        var value = RmlBounds.FromSize(new(8, 6));
        Assert.Equal(new RmlBounds(-2, -2, 12, 10), value.Extend(2));
        Assert.Equal(new RmlBounds(-2, -1, 12, 8), value.Extend(new Vector2(2, 1)));
        Assert.Equal(new RmlBounds(-2, -1, 13, 11), value.Extend(new Vector2(2, 1), new Vector2(3, 4)));
        Assert.Equal(new RmlBounds(-2, 3, 8, 6), value.Translate(new(-2, 3)));
        Assert.Equal(new RmlBounds(-2, 0, 10, 7), value.Join(new Vector2(-2, 7)));
        Assert.Equal(new RmlBounds(-2, 0, 10, 8), value.Join(new RmlBounds(-2, 4, 3, 4)));
    }

    [Fact]
    public void IntegerRectanglesCanExtendTranslateAndJoin()
    {
        var value = RmlClip.FromSize((8, 6));
        Assert.Equal(new RmlClip(-2, -2, 12, 10), value.Extend(2));
        Assert.Equal(new RmlClip(-2, -1, 12, 8), value.Extend((2, 1)));
        Assert.Equal(new RmlClip(-2, -1, 13, 11), value.Extend((2, 1), (3, 4)));
        Assert.Equal(new RmlClip(-2, 3, 8, 6), value.Translate((-2, 3)));
        Assert.Equal(new RmlClip(-2, 0, 10, 7), value.Join((-2, 7)));
        Assert.Equal(new RmlClip(-2, 0, 10, 8), value.Join(new RmlClip(-2, 4, 3, 4)));
    }

    [Theory]
    [InlineData(2, true, 2)]
    [InlineData(4, false, 0)]
    [InlineData(6, false, 0)]
    public void IntersectionClampsDisconnectedAxesAndTouchesDoNotIntersect(int x, bool intersects, int width)
    {
        var bounds = new RmlBounds(0, 0, 4, 4);
        var otherBounds = new RmlBounds(x, 1, 3, 2);
        Assert.Equal(intersects, bounds.Intersects(otherBounds));
        Assert.Equal(new RmlBounds(x, 1, width, 2), bounds.Intersect(otherBounds));
        Assert.Equal(bounds.Intersect(otherBounds), otherBounds.IntersectIfValid(bounds));

        var clip = new RmlClip(0, 0, 4, 4);
        var otherClip = new RmlClip(x, 1, 3, 2);
        Assert.Equal(intersects, clip.Intersects(otherClip));
        Assert.Equal(new RmlClip(x, 1, width, 2), clip.Intersect(otherClip));
        Assert.Equal(clip.Intersect(otherClip), otherClip.IntersectIfValid(clip));
    }

    [Fact]
    public void ContainsIncludesEdgesAndInteriorPointsUseNativeOverlapComparisons()
    {
        var bounds = RmlBounds.FromSize(new(8, 6));
        Assert.True(bounds.Contains(new(8, 6)));
        Assert.False(bounds.Contains(new(8.25f, 6)));
        Assert.True(bounds.Intersects(RmlBounds.FromPosition(new(2, 3))));
        Assert.False(bounds.Intersects(RmlBounds.FromPosition(new(8, 6))));

        var clip = RmlClip.FromSize((8, 6));
        Assert.True(clip.Contains((8, 6)));
        Assert.False(clip.Contains((9, 6)));
        Assert.True(clip.Intersects(RmlClip.FromPosition((2, 3))));
        Assert.False(clip.Intersects(RmlClip.FromPosition((8, 6))));
    }

    [Fact]
    public void InvalidIntersectionFallbackKeepsTheReceiver()
    {
        var bounds = RmlBounds.FromSize(new(3, 3));
        var invalidBounds = RmlBounds.MakeInvalid();
        Assert.Equal(new Vector2(-1, -1), invalidBounds.BottomRight);
        Assert.False(invalidBounds.IsValid);
        Assert.Equal(bounds, bounds.IntersectIfValid(invalidBounds));
        Assert.Equal(invalidBounds, invalidBounds.IntersectIfValid(bounds));
        Assert.Throws<ArgumentException>(() => bounds.Intersect(invalidBounds));
        Assert.Throws<InvalidOperationException>(() => invalidBounds.Intersect(bounds));

        var clip = RmlClip.FromSize((3, 3));
        var invalidClip = RmlClip.MakeInvalid();
        Assert.Equal((-1, -1), invalidClip.BottomRight);
        Assert.False(invalidClip.IsValid);
        Assert.Equal(clip, clip.IntersectIfValid(invalidClip));
        Assert.Equal(invalidClip, invalidClip.IntersectIfValid(clip));
        Assert.Throws<ArgumentException>(() => clip.Intersect(invalidClip));
        Assert.Throws<InvalidOperationException>(() => invalidClip.Intersect(clip));
    }

    [Fact]
    public void OperationsRejectOverflowAndWidenRepresentableCenters()
    {
        var oversized = new RmlClip(int.MaxValue, 0, 1, 1);
        Assert.False(oversized.IsValid);
        Assert.Throws<OverflowException>(() => _ = oversized.Right);
        Assert.Throws<OverflowException>(() => RmlClip.FromCorners((int.MinValue, 0), (0, 0)));
        Assert.Throws<OverflowException>(() => RmlClip.FromPositionSize((int.MaxValue, 0), (1, 0)));
        Assert.Throws<OverflowException>(() => RmlClip.FromPosition((int.MaxValue, 0)).Translate((1, 0)));
        Assert.Equal((int.MaxValue - 1, 0), RmlClip.FromCorners((int.MaxValue - 2, 0), (int.MaxValue, 0)).Center);

        Assert.False(new RmlBounds(float.MaxValue, 0, float.MaxValue, 0).IsValid);
        Assert.Throws<OverflowException>(() => RmlBounds.FromPosition(new(float.NaN, 0)));
        Assert.Throws<OverflowException>(() => RmlBounds.FromCorners(new(-float.MaxValue, 0), new(float.MaxValue, 0)));
        Assert.Throws<OverflowException>(() => RmlBounds.FromCorners(new(-1e20f, 0), new(1, 0)));
        Assert.Equal(new Vector2(float.MaxValue, 0), RmlBounds.FromPosition(new(float.MaxValue, 0)).Center);
    }

    [Fact]
    public void ConversionsOperateOnBothCornersInsteadOfConvertingTheSize()
    {
        var bounds = RmlBounds.FromCorners(new(-1.5f, -0.5f), new(0.5f, 3.5f));
        Assert.Equal(new RmlClip(-1, 0, 1, 3), (RmlClip)bounds);
        Assert.Equal(new RmlBounds(-1, 0, 1, 3), (RmlBounds)(RmlClip)bounds);
        Assert.Throws<OverflowException>(() => _ = (RmlClip)RmlBounds.FromPosition(new(float.MaxValue, 0)));
    }

    [Fact]
    public void FormattingShowsStoredValuesEvenWhenComputedEdgesOverflow()
    {
        Assert.Equal($"RmlClip {{ X = {int.MaxValue}, Y = 0, Width = 1, Height = 1 }}",
            new RmlClip(int.MaxValue, 0, 1, 1).ToString());
        Assert.Equal($"RmlBounds {{ X = {float.MaxValue}, Y = 0, Width = {float.MaxValue}, Height = 1 }}",
            new RmlBounds(float.MaxValue, 0, float.MaxValue, 1).ToString());
    }

    [Fact]
    public void NativeScissorTransfersTheWidthAndHeightOfNestedClips()
    {
        var renderer = new ScissorRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("rectangle-extents", 160, 120);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; }
              #outer { position: absolute; left: 12px; top: 19px; width: 45px; height: 40px; clip: always; }
              #inner { position: absolute; left: 17px; top: 11px; width: 50px; height: 21px; overflow: hidden; }
              #fill { display: block; width: 80px; height: 60px; background-color: white; }
            </style></head><body><div id="outer"><div id="inner"><div id="fill"/></div></div></body></rml>
            """).Show();

        context.Update().Render();

        var clip = Assert.IsType<RmlClip>(Assert.Single(renderer.DrawClips));
        Assert.Equal((29, 30, 28, 21), (clip.X, clip.Y, clip.Width, clip.Height));
        Assert.Equal(clip, document["fill"].GetScissorRegion());
    }

    private sealed class ScissorRenderer : IRmlRenderer
    {
        private RmlClip? _currentClip;
        public List<RmlClip?> DrawClips { get; } = [];

        public void SetScissor(RmlClip? region) => _currentClip = region;

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
            DrawClips.Add(_currentClip);
    }
}
