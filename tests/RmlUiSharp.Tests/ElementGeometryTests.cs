using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementGeometryTests
{
    [Fact]
    public void ReplacingMainBoxClearsIndexedFragmentsAndKeepsEarlierSnapshots()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("indexed-box-geometry", 240, 180);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='probe'/></body></rml>").Show();
        var element = document["probe"];
        context.Update();

        var main = new RmlBox(new(80, 40));
        var first = new RmlBox(new(16, 11), Border: new(1, 2, 3, 4), Padding: new(5, 6, 7, 8));
        var second = new RmlBox(new(21, 13), new(-3, 4, 0, 2), new(2, 4, 5, 7), new(1, 3, 6, 9));
        element.SetBox(main).AddBox(first, new(3.25f, 8.5f)).AddBox(second, new(11.5f, -6.5f));

        Assert.Equal(3, element.BoxCount);
        Assert.Equal(main, element.GetBox(0, out var mainOffset));
        Assert.Equal(Vector2.Zero, mainOffset);
        Assert.Equal(first, element.GetBox(1, out var firstOffset));
        Assert.Equal(new Vector2(3.25f, 8.5f), firstOffset);
        var savedBox = element.GetBox(2, out var secondOffset);
        Assert.Equal(second, savedBox);
        Assert.Equal(new Vector2(11.5f, -6.5f), secondOffset);
        var savedRenderBox = element.GetRenderBox(RmlBoxArea.Content, 2);
        Assert.Equal(new Vector2(12, -6), savedRenderBox.BorderOffset);
        Assert.Equal(new Vector2(21, 13), savedRenderBox.FillSize);
        Assert.Equal(new RmlEdges(3, 7, 11, 16), savedRenderBox.BorderWidths);

        var replacement = new RmlBox(new(23, 31), Border: new(3, 5, 7, 9), Padding: new(2, 4, 6, 8));
        element.SetBox(replacement);
        Assert.Equal(1, element.BoxCount);
        Assert.Equal(replacement, element.GetBox(2, out var fallbackOffset));
        Assert.Equal(Vector2.Zero, fallbackOffset);
        var fallbackRenderBox = element.GetRenderBox(RmlBoxArea.Padding, 2);
        Assert.Equal(Vector2.Zero, fallbackRenderBox.BorderOffset);
        Assert.Equal(new Vector2(35, 39), fallbackRenderBox.FillSize);
        Assert.Equal(replacement.Border, fallbackRenderBox.BorderWidths);
        Assert.Equal(second, savedBox);
        Assert.Equal(new Vector2(21, 13), savedRenderBox.FillSize);
    }

    [Fact]
    public void ClientAndOffsetGeometryDistinguishesTheContainingBlockFromTheRoot()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("element-box-geometry", 320, 240);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; }
              #parent { display: block; position: relative; width: 160px; height: 100px;
                        padding: 4px 7px 9px 13px; border-width: 2px 3px 5px 8px; }
              #flow { display: block; position: relative; width: 40px; height: 25px; }
              #absolute { display: block; position: absolute; left: 20.25px; top: 15.75px; width: 54px; height: 28px;
                          margin: 3px 4px 5px 6px; padding: 3px 5px 7px 11px; border-width: 2px 4px 6px 9px; }
            </style></head><body><div id="parent"><div id="flow"/><div id="absolute"/></div></body></rml>
            """).Show();
        var parent = document["parent"];
        var absolute = document["absolute"];
        context.Update();
        parent.SetOffset(new(29.5f, 19.5f), offsetParent: null);
        absolute.SetOffset(Vector2.Zero, parent);

        var layout = absolute.Layout;
        Assert.Equal(new RmlBounds(9, 2, 70, 38), layout.Client);
        Assert.Equal(new RmlBounds(34.25f, 20.75f, 83, 46), layout.Offset);
        Assert.Equal("parent", absolute.OffsetParent?.ElementId);
        Assert.Equal(new Vector2(180, 113), layout.ContainingBlock);
        Assert.Equal(new Vector2(160, 100), document["flow"].Layout.ContainingBlock);
        Assert.Equal(new Vector2(320, 240), parent.Layout.ContainingBlock);
        Assert.Equal(new Vector2(28.25f, 17.75f), absolute.GetRelativeOffset(RmlBoxArea.Margin));
        Assert.Equal(new Vector2(54.25f, 25.75f), absolute.GetRelativeOffset());
        Assert.Equal(new Vector2(63.75f, 40.25f), absolute.GetAbsoluteOffset(RmlBoxArea.Border));
        Assert.Equal(new Vector2(72.75f, 42.25f), absolute.GetAbsoluteOffset(RmlBoxArea.Padding));
        Assert.Equal(new Vector2(83.75f, 45.25f), absolute.GetAbsoluteOffset());

        parent.SetOffset(new(61.5f, 29.5f), offsetParent: null);
        Assert.Equal(new Vector2(115.75f, 55.25f), absolute.GetAbsoluteOffset());
        Assert.Equal(new Vector2(54.25f, 25.75f), absolute.GetRelativeOffset());
        Assert.Equal(layout, absolute.Layout);
    }
}
