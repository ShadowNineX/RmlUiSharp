namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TreeTests
{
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
