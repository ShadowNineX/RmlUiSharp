namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementInspectionTests
{
    [Fact]
    public void InspectsAndChangesRealElementTree()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("inspection", 320, 240);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="width:320px;height:240px"><div id="parent" class="first second" style="display:block;width:100px;height:80px"><span id="one"/><input id="two" type="text"/></div></body></rml>
            """).Show();
        context.Update();
        var parent = document["parent"];
        var one = document["one"];
        var two = document["two"];
        Assert.Same(context, document.Context);
        Assert.Same(document, parent.OwnerDocument);
        Assert.Same(context, parent.Context);
        Assert.Contains("first", parent.ClassNames);
        Assert.Contains("second", parent.ClassNames);
        Assert.Same(parent, parent.SetClassNames("third fourth"));
        Assert.True(parent.HasClass("third"));
        Assert.False(parent.HasClass("first"));
        Assert.Same(one, one.SetElementId("renamed"));
        Assert.NotNull(document.GetById("renamed"));
        Assert.Contains("renamed", one.GetAddress(includeParents: false));
        Assert.Contains("parent", one.GetAddress(includeParents: true));
        Assert.True(parent.Contains(one));
        Assert.False(one.Contains(parent));
        Assert.Throws<ArgumentNullException>(() => parent.Contains(null!));
        Assert.True(parent.HasChildNodes);
        Assert.Equal(parent.ChildCount, parent.GetChildCount());
        Assert.True(parent.GetChildCount(true) >= parent.ChildCount);
        Assert.Equal("renamed", parent.FirstChild!.ElementId);
        Assert.Equal("two", parent.LastChild!.ElementId);
        Assert.True(parent.AttributeCount >= 2);
        Assert.NotNull(parent.GetLocalStyle("width"));
        Assert.Null(parent.GetLocalStyle("opacity"));
        Assert.NotNull(parent.DispatcherSummary);
        Assert.False(parent.IsReplaced);
        Assert.True(parent.GetVisibility(true));
        context.Update();
        var bounds = parent.Bounds;
        Assert.True(parent.IsPointWithin(bounds.X + 1, bounds.Y + 1), $"Bounds: {bounds}");
        Assert.False(parent.IsPointWithin(-100, -100));
        Assert.Throws<ArgumentOutOfRangeException>(() => parent.IsPointWithin(float.NaN, 0));
        Assert.True(two.TryFocus());
        Assert.Equal("two", parent.FocusLeaf!.ElementId);
        _ = two.OffsetParent;
        _ = two.ClosestScrollableContainer;
    }

    [Fact]
    public void DetachedAndDisposedElementsReportTheirOwnership()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("inspection-detached", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='holder'/></body></rml>").Show();
        var holder = document["holder"];
        var child = document.CreateElement("span");
        Assert.Null(child.OwnerDocument);
        Assert.Null(child.Context);
        Assert.False(child.HasChildNodes);
        Assert.Null(child.FirstChild);
        Assert.Null(child.LastChild);
        holder.AppendChild(child);
        Assert.Same(document, child.OwnerDocument);
        Assert.Same(context, child.Context);
        var detached = holder.RemoveChild(child);
        Assert.Null(detached.OwnerDocument);
        Assert.Null(detached.Context);
        detached.ReleaseDetached();
        Assert.Throws<RmlException>(() => detached.GetChildCount());
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => holder.GetAddress());
        Assert.Throws<ObjectDisposedException>(() => holder.OwnerDocument);
    }

    [Fact]
    public void FocusMethodsBothDeferFocusHandlersUntilDispatch()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("inspection-focus", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><input id='first' type='text'/><input id='second' type='text'/></body></rml>").Show();
        context.Update();
        var first = document["first"];
        var second = document["second"];
        var focusEvents = 0;
        using var firstSubscription = first.Subscribe("focus", _ => focusEvents++);
        using var secondSubscription = second.Subscribe("focus", _ => focusEvents++);
        Assert.True(first.TryFocus(true));
        Assert.Equal(0, focusEvents);
        context.Update();
        Assert.Equal(1, focusEvents);
        second.Focus();
        Assert.Equal(1, focusEvents);
        context.Update();
        Assert.Equal(2, focusEvents);
    }
}
