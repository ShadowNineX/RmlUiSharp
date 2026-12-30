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
        Assert.Equal("div#parent.third.fourth", parent.GetAddress(includeParents: false));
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
    public void ComparesNativeClassesIndependentlyOfTagsAndCssClasses()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-classes", 160, 80);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="box" class="selected"/><span id="text"/>
              <input id="field" type="text" class="selected"/><input id="toggle" type="checkbox"/>
            </body></rml>
            """);
        using var peerContext = ui.CreateContext("native-classes-peer", 160, 80);
        using var peer = peerContext.LoadDocumentFromMemory("<rml><body/></rml>");
        var div = document["box"];
        var span = document["text"];
        var input = document["field"];
        var toggle = document["toggle"];

        Assert.True(div.MatchesNativeClassOf(span));
        Assert.True(input.MatchesNativeClassOf(toggle));
        Assert.True(input.MatchesNativeClassOf(toggle, includeDerived: true));
        Assert.False(input.MatchesNativeClassOf(div));
        Assert.True(input.MatchesNativeClassOf(div, includeDerived: true));
        Assert.False(div.MatchesNativeClassOf(input, includeDerived: true));

        Assert.True(document.Root.MatchesNativeClassOf(peer.Root));
        Assert.False(document.Root.MatchesNativeClassOf(div));
        Assert.True(document.Root.MatchesNativeClassOf(div, includeDerived: true));
        Assert.False(div.MatchesNativeClassOf(document.Root, includeDerived: true));
        Assert.False(document.Root.MatchesNativeClassOf(input, includeDerived: true));
    }

    [Fact]
    public void NativeClassComparisonGuardsBothElementLifetimes()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-class-lifetime", 160, 80);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>");
        using var peer = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var div = document["box"];
        var detached = document.CreateElement("span");

        Assert.Throws<ArgumentNullException>("exemplar", () => div.MatchesNativeClassOf(null!));
        Assert.True(div.MatchesNativeClassOf(detached));
        detached.ReleaseDetached();
        Assert.Throws<RmlException>(() => div.MatchesNativeClassOf(detached));
        Assert.Throws<RmlException>(() => detached.MatchesNativeClassOf(div));

        var disposed = peer.Root;
        peer.Close();
        Assert.Throws<ObjectDisposedException>(() => div.MatchesNativeClassOf(disposed, includeDerived: true));
        Assert.Throws<ObjectDisposedException>(() => disposed.MatchesNativeClassOf(div));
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
