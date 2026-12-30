using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementScrollStateTests
{
    [Fact]
    public void ClipAreaAndOverflowExtentsRespectNativeInsetsAndClampPolicy()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("element-overflow-rectangle", 240, 180);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; }
              #list { position: absolute; left: 12px; top: 17px; width: 60px; height: 40px;
                      padding: 3px 5px 7px 11px; border-width: 2px 4px 6px 8px; overflow: hidden; }
              #child { display: block; width: 150px; height: 100px; }
            </style></head><body><div id="list"><div id="child"/></div></body></rml>
            """).Show();
        context.Update();
        var list = document["list"];
        var child = document["child"];

        Assert.Equal(RmlBoxArea.Padding, list.ClipArea);
        Assert.Equal(new RmlClip(20, 19, 76, 50), child.GetScissorRegion());
        Assert.Same(list, list.SetClipArea(RmlBoxArea.Content));
        Assert.Equal(RmlBoxArea.Content, list.ClipArea);
        Assert.Equal(new RmlClip(31, 22, 60, 40), child.GetScissorRegion());

        Assert.Same(list, list.SetScrollableOverflowRectangle(new(190, 130), clampScrollOffset: true));
        Assert.Equal(new Vector2(190, 130), list.Layout.ScrollSize);
        Assert.Same(list, list.ScrollTo(new Vector2(70, 54)));
        Assert.Equal((70f, 54f), list.ScrollOffset);

        list.SetScrollableOverflowRectangle(new(84, 53), clampScrollOffset: false);
        Assert.Equal(new Vector2(84, 53), list.Layout.ScrollSize);
        Assert.Equal((70f, 54f), list.ScrollOffset);
        list.SetScrollableOverflowRectangle(new(84, 53), clampScrollOffset: true);
        Assert.Equal((70f, 54f), list.ScrollOffset);

        list.SetScrollableOverflowRectangle(new(87, 57), clampScrollOffset: true);
        Assert.Equal(new Vector2(87, 57), list.Layout.ScrollSize);
        Assert.Equal((11f, 7f), list.ScrollOffset);
        list.ScrollTo(new Vector2(50, -20));
        Assert.Equal((11f, 0f), list.ScrollOffset);

        list.SetScrollableOverflowRectangle(new(10, 20), clampScrollOffset: true);
        Assert.Equal(new Vector2(76, 50), list.Layout.ScrollSize);
        Assert.Equal((0f, 0f), list.ScrollOffset);
        Assert.Equal(RmlBoxArea.Content, list.ClipArea);
    }

    [Fact]
    public void ScrollIntoViewAlignsBothAxesAndRespectsScrollableAncestors()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("element-scroll-ancestors", 260, 210);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; }
              #outer { display: block; width: 110px; height: 100px; overflow: auto; }
              #inner { display: block; position: relative; margin: 90px 0 0 58px;
                       width: 70px; height: 54px; overflow: auto; }
              #space { display: block; width: 220px; height: 170px; }
              #target { position: absolute; left: 123px; top: 111px; width: 16px; height: 14px; }
              #fence { display: block; width: 10px; height: 10px; overscroll-behavior: contain; }
              scrollbarvertical { width: 10px; }
              scrollbarhorizontal { height: 8px; }
            </style></head><body><div id="outer"><div id="inner"><div id="space"/><div id="target"/></div>
            <div id="fence"><span id="fenced"/></div></div></body></rml>
            """).Show();
        context.Update();
        var outer = document["outer"];
        var inner = document["inner"];
        var target = document["target"];
        var fence = document["fence"];

        Assert.Equal("outer", outer.ClosestScrollableContainer?.ElementId);
        Assert.Equal("inner", inner.ClosestScrollableContainer?.ElementId);
        Assert.Equal("inner", target.ClosestScrollableContainer?.ElementId);
        Assert.Equal(fence.Layout.Client.Size, fence.Layout.ScrollSize);
        Assert.Equal("fence", document["fenced"].ClosestScrollableContainer?.ElementId);
        Assert.Null(document.Root.ClosestScrollableContainer);
        Assert.Equal(new Vector2(60, 46), inner.Layout.Client.Size);

        Assert.Same(target, target.ScrollIntoView(RmlScrollAlignment.End, RmlScrollAlignment.Center,
            RmlScrollBehavior.Instant, RmlScrollParentage.Closest));
        Assert.Equal((101f, 79f), inner.ScrollOffset);
        Assert.Equal((0f, 0f), outer.ScrollOffset);

        inner.ScrollTo(Vector2.Zero);
        target.ScrollIntoView(RmlScrollAlignment.End, RmlScrollAlignment.Center, RmlScrollBehavior.Instant, RmlScrollParentage.All);
        Assert.Equal((101f, 79f), inner.ScrollOffset);
        Assert.True(outer.ScrollLeft > 0);
        Assert.True(outer.ScrollTop > 0);

        inner.SetScrollableOverflowRectangle(inner.Layout.Client.Size, clampScrollOffset: true);
        Assert.Equal((0f, 0f), inner.ScrollOffset);
        Assert.Equal("outer", target.ClosestScrollableContainer?.ElementId);
    }
}
