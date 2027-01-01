namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TreeTests
{
    [Fact]
    public void LivenessFollowsTheNativeElementThroughDetachReleaseAndDocumentClose()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("liveness", 100, 100);
        using var otherContext = ui.CreateContext("liveness-other", 100, 100);
        using var document = context.CreateDocument();
        using var otherDocument = otherContext.CreateDocument();
        var host = document.Root.Append("div");
        var item = host.Append("span").SetElementId("item");
        var alias = document["item"];
        var child = item.Append("span");

        Assert.True(alias.IsAlive);
        Assert.True(child.IsAlive);
        host.RemoveChild(item);
        Assert.True(item.IsAlive);
        Assert.True(alias.IsAlive);
        Assert.True(child.IsAlive);

        item.ReleaseDetached();
        Assert.False(item.IsAlive);
        Assert.False(alias.IsAlive);
        Assert.False(child.IsAlive);

        var oldMarkup = host.Append("span").SetElementId("item");
        Assert.True(oldMarkup.IsAlive);
        host.SetInnerRml("");

        var replacement = host.Append("span").SetElementId("item");
        var replacementAlias = document["item"];
        var sibling = host.Append("span");
        Assert.False(oldMarkup.IsAlive);
        Assert.False(alias.IsAlive);
        Assert.True(replacement.IsAlive);
        Assert.True(replacementAlias.IsAlive);
        Assert.True(sibling.IsAlive);

        var removedChild = sibling.Append("span");
        sibling.SetInnerRml("");
        Assert.False(removedChild.IsAlive);
        Assert.True(sibling.IsAlive);

        document.Close();
        Assert.False(replacement.IsAlive);
        Assert.False(document.Root.IsAlive);
        Assert.True(otherDocument.Root.IsAlive);
        otherContext.Dispose();
        Assert.False(otherDocument.Root.IsAlive);
    }

    [Fact]
    public void LivenessChecksUseTheOwningUiThreadAndRejectNativeCallbackReentry()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("liveness-guards", 100, 100);
        using var document = context.CreateDocument();
        var element = document.Root.Append("button");
        Exception? wrongThread = null;
        var thread = new Thread(() => wrongThread = Record.Exception(() => { _ = element.IsAlive; }));
        thread.Start();
        thread.Join();
        Assert.IsType<InvalidOperationException>(wrongThread);

        int callbacks = 0;
        using var capture = element.Intercept("click", _ =>
        {
            callbacks++;
            Assert.Throws<InvalidOperationException>(() => element.IsAlive);
            return RmlEventPropagation.Continue;
        });
        element.Click();
        Assert.Equal(1, callbacks);
        Assert.True(element.IsAlive);
    }

    [Fact]
    public void ChildSnapshotKeepsDomOrderAndLiveReferencesAfterReordering()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("children", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="host"><span id="first"/>ready<span id="last"/></div></body></rml>
            """);
        var host = document["host"];
        host.AppendChild(document.CreateElement("span").SetElementId("internal"), dom: false);

        var children = host.GetChildren();
        Assert.Equal(4, host.GetChildCount(includeNonDom: true));
        Assert.Collection(children,
            child => Assert.Equal("first", child.ElementId),
            child => Assert.Equal("ready", child.GetTextNodeText()),
            child => Assert.Equal("last", child.ElementId));
        var first = children[0];
        var text = children[1];
        var last = children[2];
        Assert.Null(first.PreviousSibling);
        Assert.Equal("ready", first.NextSibling?.GetTextNodeText());
        Assert.Equal("first", text.PreviousSibling?.ElementId);
        Assert.Null(last.NextSibling);

        host.AppendChild(host.RemoveChild(first));
        Assert.Collection(host.GetChildren(),
            child => Assert.Equal("ready", child.GetTextNodeText()),
            child => Assert.Equal("last", child.ElementId),
            child => Assert.Equal("first", child.ElementId));
        Assert.Equal("first", children[0].ElementId);
        Assert.Equal("last", first.PreviousSibling?.ElementId);
        Assert.Equal("first", last.NextSibling?.ElementId);
        Assert.Null(first.NextSibling);
        Assert.Throws<NotSupportedException>(() => ((IList<RmlElement>)children).RemoveAt(0));

        host.RemoveChild(first).ReleaseDetached();
        Assert.Throws<RmlException>(() => children[0].ElementId);
        Assert.Equal("last", children[2].ElementId);
    }

    [Fact]
    public void ChildSnapshotKeepsLaterSiblingsWhenAChildBelongsToAnotherNativeDocument()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-children", 100, 100);
        using var document = context.CreateDocument();
        var host = document.Root.Append("div");
        host.Append("body");
        host.Append("span").SetElementId("item");

        Assert.Equal(2, host.ChildCount);
        Assert.Null(host.GetChild(0));
        Assert.Equal("item", Assert.Single(host.GetChildren()).ElementId);
    }

    [Fact]
    public void ChildSnapshotSupportsDetachedRootsAndExcludesNonDomOnlyChildren()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("detached-children", 100, 100);
        using var document = context.CreateDocument();
        var parent = document.CreateElement("div");
        parent.AppendChild(document.CreateElement("span"), dom: false);
        Assert.Empty(parent.GetChildren());

        parent.AppendChild(document.CreateElement("p").SetElementId("item"));
        var child = Assert.Single(parent.GetChildren());
        Assert.Equal("item", child.ElementId);
        Assert.True(child.IsDetached);

        document.Close();
        Assert.Throws<ObjectDisposedException>(() => parent.GetChildren());
        Assert.Throws<ObjectDisposedException>(() => child.TagName);
    }

    [Fact]
    public void DetachedSubtreeCanBeBuiltAttachedRemovedAndReleased()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tree", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='host'/></body></rml>");
        var host = document["host"];
        var item = document.CreateElement("span").SetAttribute("id", "item");
        var text = document.CreateTextNode("<ready>");
        Assert.True(item.IsDetached);
        Assert.True(text.IsDetached);
        item.AppendChild(text);
        Assert.True(text.IsDetached);
        Assert.Equal("<ready>", item.TextContent);
        text.SetText("updated & safe");
        Assert.Equal("updated & safe", item.TextContent);
        host.AppendChild(item);
        Assert.False(item.IsDetached);
        Assert.False(text.IsDetached);
        Assert.Equal("updated & safe", document["item"].TextContent);
        var detached = host.RemoveChild(item);
        Assert.True(detached.IsDetached);
        Assert.True(text.IsDetached);
        Assert.Null(document.GetById("item"));
        host.InsertBefore(detached);
        Assert.False(item.IsDetached);
        host.RemoveChild(item).ReleaseDetached();
        Assert.Throws<RmlException>(() => item.TagName);
        Assert.Throws<RmlException>(() => text.TextContent);
    }

    [Fact]
    public void InsertReplaceCloneAndDetachedConvenienceMethodsPreserveOwnership()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tree", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='host'><p id='last'>last</p></div></body></rml>");
        var host = document["host"];
        var first = document.CreateElement("p").SetAttribute("id", "first").SetText("first");
        first.Append("span").SetText(" child");
        var clone = first.Clone();
        Assert.True(clone.IsDetached);
        Assert.Equal("first child", clone.TextContent);
        clone.ReleaseDetached();
        host.InsertBefore(first, document["last"]);
        Assert.Equal("first", host.GetChild(0)!.ElementId);
        var replacement = document.CreateElement("p").SetText("new");
        var removed = host.ReplaceChild(replacement, first);
        Assert.True(removed.IsDetached);
        Assert.Equal("first child", removed.TextContent);
        Assert.Equal("newlast", host.TextContent);
        removed.ReleaseDetached();
    }

    [Fact]
    public void InvalidMovesAndReleasesDoNotConsumeDetachedRoots()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tree", 100, 100);
        using var firstDoc = context.LoadDocumentFromMemory("<rml><body><div id='host'><p id='old'/></div></body></rml>");
        using var otherDoc = context.LoadDocumentFromMemory("<rml><body><div id='other'/></body></rml>");
        var host = firstDoc["host"];
        var root = firstDoc.CreateElement("div");
        var child = root.Append("span");
        var foreign = otherDoc.CreateElement("span");
        Assert.Throws<RmlException>(() => child.AppendChild(root));
        Assert.Throws<RmlException>(() => host.AppendChild(foreign));
        Assert.Throws<RmlException>(() => host.InsertBefore(root, otherDoc["other"]));
        Assert.Throws<RmlException>(() => host.ReplaceChild(root, otherDoc["other"]));
        Assert.Throws<RmlException>(() => host.RemoveChild(child));
        Assert.Throws<RmlException>(child.ReleaseDetached);
        Assert.Throws<RmlException>(host.ReleaseDetached);
        Assert.True(root.IsDetached);
        Assert.True(foreign.IsDetached);
        root.ReleaseDetached();
        foreign.ReleaseDetached();
    }

    [Fact]
    public void ClosingDocumentInvalidatesDetachedReferences()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tree", 100, 100);
        var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var detached = document.CreateElement("div");
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => detached.IsDetached);
    }
}
