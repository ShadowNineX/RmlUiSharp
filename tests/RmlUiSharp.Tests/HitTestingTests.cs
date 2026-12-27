using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class HitTestingTests
{
    [Fact]
    public void FindsHoveredFocusedAndHitElementsAcrossDocuments()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("hit", 200, 200);
        Assert.Null(context.HoverElement);
        Assert.Null(context.FocusElement);
        Assert.Null(context.GetElementAtPoint(new Vector2(10, 10)));
        using var back = context.LoadDocumentFromMemory("""
            <rml><body id="back" style="margin:0; width:150px; height:150px">
              <div id="back-item" style="position:absolute; left:10px; top:10px; width:60px; height:60px"/>
            </body></rml>
            """).Show();
        using var front = context.LoadDocumentFromMemory("""
            <rml><body id="front" style="margin:0; width:150px; height:150px">
              <input id="input" style="position:absolute; left:10px; top:10px; width:40px; height:40px"/>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("input", context.GetElementAtPoint(new(15, 15))!.ElementId);
        Assert.Equal("back-item", context.GetElementAtPoint(new(15, 15), searchRoot: back.Root)!.ElementId);
        Assert.Equal("back-item", context.GetElementAtPoint(new(15, 15), ignoreElement: front.Root)!.ElementId);
        Assert.Null(context.GetElementAtPoint(new(15, 15), ignoreElement: back.Root, searchRoot: back["back-item"]));
        context.MouseMove(15, 15);
        Assert.Equal("input", context.HoverElement!.ElementId);
        front["input"].Focus();
        Assert.Equal("input", context.FocusElement!.ElementId);
        var retained = context.FocusElement!;
        front.Close();
        Assert.Throws<ObjectDisposedException>(() => retained.ElementId);
        context.Update();
        Assert.NotEqual("input", context.FocusElement?.ElementId);
        Assert.Equal("back-item", context.GetElementAtPoint(new(15, 15))!.ElementId);
    }

    [Fact]
    public void RejectsForeignDetachedStaleAndNonfiniteInputs()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("hit", 100, 100);
        using var other = ui.CreateContext("other", 100, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><body><div id='host'><span id='child'/></div></body></rml>").Show();
        using var foreignDoc = other.LoadDocumentFromMemory("<rml><body><div id='foreign'/></body></rml>").Show();
        context.Update();
        other.Update();
        Assert.Throws<ArgumentOutOfRangeException>(() => context.GetElementAtPoint(new(float.NaN, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.GetElementAtPoint(new(0, float.PositiveInfinity)));
        Assert.Throws<ArgumentException>(() => context.GetElementAtPoint(default, ignoreElement: foreignDoc["foreign"]));
        Assert.Throws<ArgumentException>(() => context.GetElementAtPoint(default, searchRoot: foreignDoc["foreign"]));
        var detached = doc.CreateElement("div");
        Assert.Throws<RmlException>(() => context.GetElementAtPoint(default, searchRoot: detached));
        detached.ReleaseDetached();
        Assert.Throws<RmlException>(() => context.GetElementAtPoint(default, ignoreElement: detached));
        var stale = doc["child"];
        doc["host"].SetInnerRml("");
        Assert.Throws<RmlException>(() => context.GetElementAtPoint(default, searchRoot: stale));
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.HoverElement);
        Assert.Throws<ObjectDisposedException>(() => context.FocusElement);
        Assert.Throws<ObjectDisposedException>(() => context.GetElementAtPoint(default));
    }
}
