using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementBoxTests
{
    private const string Markup = """
        <rml><head><style>
          body { margin: 0; }
          #parent { display: block; width: 60px; height: 60px; overflow: scroll; }
          #child { display: block; width: 20px; height: 10px; }
        </style></head><body><div id="parent"><div id="child"/></div><div id="other"/></body></rml>
        """;

    [Fact]
    public void BoxesRoundTripAndInvalidIndicesFallBackToMainBox()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("box-roundtrip", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var element = document["child"];
        var main = new RmlBox(new(20, 10), new(1, 2, 3, 4), new(2, 3, 4, 5), new(6, 7, 8, 9));
        var extra = new RmlBox(new(30, 40), Border: new(1, 2, 3, 4), Padding: new(5, 6, 7, 8));
        Assert.Same(element, element.SetBox(main));
        Assert.Equal(1, element.BoxCount);
        Assert.Equal(main, element.GetBox());
        Assert.Same(element, element.AddBox(extra, new(11, 12)));
        Assert.Equal(2, element.BoxCount);
        Assert.Equal(extra, element.GetBox(1, out var offset));
        Assert.Equal(new Vector2(11, 12), offset);
        Assert.Equal(main, element.GetBox(-1, out offset));
        Assert.Equal(Vector2.Zero, offset);
        Assert.Equal(main, element.GetBox(int.MinValue, out offset));
        Assert.Equal(Vector2.Zero, offset);
        Assert.Equal(main, element.GetBox(99, out offset));
        Assert.Equal(Vector2.Zero, offset);
        element.SetBox(main);
        Assert.Equal(1, element.BoxCount);
    }

    [Fact]
    public void RenderBoxesExposeFillAndBorderGeometry()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("render-box", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var element = document["child"];
        element.SetStyle("border-radius", "1px 2px 3px 4px");
        context.Update();
        var corners = element.GetRenderBox().BorderRadius;
        Assert.Equal(1, corners.TopLeft);
        Assert.Equal(2, corners.TopRight);
        Assert.Equal(3, corners.BottomRight);
        Assert.Equal(4, corners.BottomLeft);
        var box = new RmlBox(new(20, 10), Border: new(2, 3, 4, 5), Padding: new(6, 7, 8, 9));
        element.SetBox(box).SetOffset(new(60, 40), offsetParent: null).AddBox(box, new(10.5f, -3.5f));
        var border = element.GetRenderBox(RmlBoxArea.Border, 1);
        Assert.Equal(new RmlBounds(11, -3, 44, 30), border.FillBounds);
        Assert.Equal(default, border.BorderWidths);
        Assert.Equal(corners, border.BorderRadius);
        var padding = element.GetRenderBox(index: 1);
        Assert.Equal(new Vector2(36, 24), padding.FillSize);
        Assert.Equal(new Vector2(11, -3), padding.BorderOffset);
        Assert.Equal(new RmlEdges(2, 3, 4, 5), padding.BorderWidths);
        Assert.Equal(new Vector2(5, 2), padding.FillOffset);
        Assert.Equal(new RmlBounds(16, -1, 36, 24), padding.FillBounds);
        var content = element.GetRenderBox(RmlBoxArea.Content, 1);
        Assert.Equal(new Vector2(20, 10), content.FillSize);
        Assert.Equal(new RmlEdges(8, 10, 12, 14), content.BorderWidths);
        Assert.Equal(new Vector2(14, 8), content.FillOffset);
        Assert.Equal(new RmlBounds(25, 5, 20, 10), content.FillBounds);
        Assert.Equal(new RmlBounds(5, 2, 36, 24), element.GetRenderBox().FillBounds);
        Assert.Equal(element.GetRenderBox(), element.GetRenderBox(index: -1));
        Assert.Equal(element.GetRenderBox(), element.GetRenderBox(index: int.MinValue));
        Assert.Equal(element.GetRenderBox(), element.GetRenderBox(index: 999));
        Assert.ThrowsAny<ArgumentException>(() => element.GetRenderBox(RmlBoxArea.Margin));
        Assert.ThrowsAny<ArgumentException>(() => element.GetRenderBox((RmlBoxArea)99));
    }

    [Fact]
    public void BuildLayoutBoxResolvesContentFromTheSuppliedBorderBoxDimensions()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("box-content", 240, 180);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #probe { display: block; box-sizing: border-box; width: 50%; height: 25%;
                       border-width: 1px 2px 3px 4px; padding: 5px 6px 7px 8px; margin: -2px 3px 4px 5px; }
            </style></head><body><div id="probe"/></body></rml>
            """).Show();
        context.Update();
        var element = document["probe"];
        var original = element.GetBox();

        var first = element.BuildLayoutBox(new(180, 120));
        var second = element.BuildLayoutBox(new(200, 160));
        Assert.Equal(new RmlBox(new(70, 14), new(-2, 3, 4, 5), new(1, 2, 3, 4), new(5, 6, 7, 8)), first);
        Assert.Equal(first with { Content = new(80, 24) }, second);
        Assert.Equal(new Vector2(100, 40), second.GetSize(RmlBoxArea.Border));
        Assert.Equal(original, element.GetBox());
    }

    [Fact]
    public void OffsetsUseBoxAreasAndRequireAnAncestorParent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("box-offset", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var parent = document["parent"];
        var child = document["child"];
        child.SetBox(new RmlBox(new(20, 10), Border: new(2, 3, 4, 5), Padding: new(6, 7, 8, 9)));
        Assert.Same(parent, parent.SetOffset(new(10, 20), null));
        Assert.Same(child, child.SetOffset(new(3, 4), parent));
        Assert.Equal(new Vector2(3, 4), child.GetRelativeOffset(RmlBoxArea.Border));
        Assert.Equal(new Vector2(17, 12), child.GetRelativeOffset());
        Assert.Equal(new Vector2(13, 24), child.GetAbsoluteOffset(RmlBoxArea.Border));
        Assert.Equal(new Vector2(27, 32), child.GetAbsoluteOffset());
        Assert.Throws<ArgumentException>(() => child.SetOffset(Vector2.Zero, document["other"]));
        Assert.Throws<ArgumentException>(() => child.SetOffset(Vector2.Zero, child));
        Assert.Throws<ArgumentException>(() => parent.SetOffset(Vector2.Zero, child));
        using var other = context.LoadDocumentFromMemory(Markup);
        Assert.Throws<ArgumentException>(() => child.SetOffset(Vector2.Zero, other["parent"]));
        Assert.ThrowsAny<ArgumentException>(() => child.SetOffset(new(float.NaN, 0), parent));
        Assert.ThrowsAny<ArgumentException>(() => child.GetAbsoluteOffset((RmlBoxArea)99));
        Assert.ThrowsAny<ArgumentException>(() => child.GetRelativeOffset((RmlBoxArea)(-1)));
    }

    [Fact]
    public void AbsoluteLayoutRejectsAnInvalidatedAncestorUntilRelayout()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("box-move", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var parent = document["parent"];
        var child = document["child"];
        var grandchild = document.CreateElement("div");
        child.AppendChild(grandchild);
        context.Update();
        child.SetOffset(new(2, 3), parent);
        grandchild.SetOffset(new(4, 5), child);
        parent.RemoveChild(child);
        Assert.Throws<RmlException>(() => grandchild.GetAbsoluteOffset());
        Assert.Throws<RmlException>(() => grandchild.GetRenderBox());
        Assert.Throws<RmlException>(() => grandchild.Bounds);
        document["other"].AppendChild(child);
        context.Update();
        Assert.Equal(grandchild.Bounds.X, grandchild.GetAbsoluteOffset(RmlBoxArea.Border).X);
    }

    [Fact]
    public void ClipAreaAndOverflowCanBeSetAndScrollClamped()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("box-overflow", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var element = document["parent"];
        Assert.Same(element, element.SetClipArea(RmlBoxArea.Content));
        Assert.Equal(RmlBoxArea.Content, element.ClipArea);
        Assert.ThrowsAny<ArgumentException>(() => element.SetClipArea((RmlBoxArea)99));
        Assert.Same(element, element.SetScrollableOverflowRectangle(new(200, 200), true));
        element.SetScroll(20, 30);
        Assert.Equal((20f, 30f), element.ScrollOffset);
        var client = element.Layout.Client;
        element.SetScrollableOverflowRectangle(new(client.Width + 9, client.Height + 7), false);
        Assert.Equal((20f, 30f), element.ScrollOffset);
        element.SetScrollableOverflowRectangle(new(client.Width, client.Height), true);
        Assert.Equal((0f, 0f), element.ScrollOffset);
        Assert.ThrowsAny<ArgumentException>(() => element.SetScrollableOverflowRectangle(new(float.PositiveInfinity, 1), true));
        Assert.ThrowsAny<ArgumentException>(() => element.AddBox(new RmlBox(new(float.NaN, 1)), Vector2.Zero));
    }

    [Fact]
    public void FontFaceHandleReflectsResolvedFontAndDisposedElementsAreGuarded()
    {
        using var ui = RmlUi.Create();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "demo");
        using var context = ui.CreateContext("box-font", 200, 200);
        var document = context.LoadDocumentFromMemory("<rml><head><style>body { font-family: demo; font-size: 16px; }</style></head><body><div id='text'>Hello</div></body></rml>").Show();
        context.Update();
        var element = document["text"];
        Assert.NotEqual((nuint)0, element.FontFaceHandle);
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => element.BoxCount);
        Assert.Throws<ObjectDisposedException>(() => element.GetBox());
        Assert.Throws<ObjectDisposedException>(() => element.GetRenderBox());
        Assert.Throws<ObjectDisposedException>(() => element.FontFaceHandle);
    }
}
