namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ContextRootElementTests
{
    [Fact]
    public void ReadsNativeRootIdentityAndLiveViewportBounds()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("world", 180, 90);
        var root = context.RootElement;

        Assert.Same(root, context.RootElement);
        Assert.Equal("#root", root.TagName);
        Assert.Equal("world", root.ElementId);
        Assert.Equal(new RmlBounds(0, 0, 180, 90), root.Bounds);
        Assert.Equal(0, root.ChildCount);
        Assert.Null(root.GetChild(-1));
        Assert.Null(root.GetChild(0));
        Assert.Null(root.Query("body"));
        Assert.Null(context.FocusElement);
        Assert.Null(context.GetElementAtPoint(new(5, 5)));

        context.Resize(220, 110).Update();
        Assert.Equal(new RmlBounds(0, 0, 220, 110), root.Bounds);
        context.Dispose();
        using var replacement = ui.CreateContext("world", 320, 240);
        Assert.NotSame(root, replacement.RootElement);
        Assert.Equal(new RmlBounds(0, 0, 320, 240), replacement.RootElement.Bounds);
        Assert.Throws<ObjectDisposedException>(() => root.ElementId);
        Assert.Throws<ObjectDisposedException>(() => root.GetChild(0));
        Assert.Throws<ObjectDisposedException>(() => context.RootElement);
    }

    [Fact]
    public void TraversesDocumentsInNativeOrderAndTracksTheirLifetimes()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("world", 180, 90);
        var root = context.RootElement;
        using var first = context.LoadDocumentFromMemory(
            "<rml><body id='first'><div class='item' id='a'/></body></rml>").Show();
        using var second = context.LoadDocumentFromMemory(
            "<rml><body id='second'><div class='item' id='b'/></body></rml>");

        Assert.Equal(2, root.ChildCount);
        Assert.Same(first.Root, root.GetChild(0));
        Assert.Same(second.Root, root.GetChild(1));
        Assert.Null(root.GetChild(2));
        Assert.Null(first.Root.Parent);
        Assert.Null(first.Root.GetById("#parent"));
        Assert.Equal("first", first["a"].GetById("#parent")?.ElementId);
        Assert.Equal("a", root.Query("#world > body > .item")?.ElementId);
        var matches = root.QueryAll(".item");
        Assert.Equal(new[] { "a", "b" }, matches.Select(element => element.ElementId).ToArray());

        first.PullToFront();
        Assert.Same(second.Root, root.GetChild(0));
        Assert.Equal("b", root.Query(".item")?.ElementId);
        first.Close();
        Assert.Throws<ObjectDisposedException>(() => matches[0].ElementId);
        Assert.Equal("b", matches[1].ElementId);
        Assert.Same(second.Root, root.GetChild(0));

        context.UnloadAllDocuments();
        Assert.Equal(0, root.ChildCount);
        Assert.Empty(root.QueryAll(".item"));
        Assert.Throws<ObjectDisposedException>(() => matches[1].ElementId);
    }

    [Fact]
    public void SearchesNestedNativeDocumentElementsThroughTheirLoadedDocument()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("world", 180, 90);
        using var document = context.LoadDocumentFromMemory("<rml><body id='outer'/></rml>").Show();
        var nested = document.Root.Append("body").SetAttribute("id", "nested").SetAttribute("class", "match");
        nested.Append("div").SetAttribute("id", "label").SetAttribute("class", "match");

        Assert.Equal("nested", document.Root.GetById("nested")?.ElementId);
        Assert.Equal("label", document.Root.GetById("label")?.ElementId);
        Assert.Equal("outer", nested.GetById("#parent")?.ElementId);
        var root = context.RootElement;
        Assert.Equal(1, root.ChildCount);
        Assert.Equal("nested", root.Query(".match")?.ElementId);
        var matches = root.QueryAll(".match");
        Assert.Equal(new[] { "nested", "label" }, matches.Select(element => element.ElementId).ToArray());
        document.Close();
        Assert.Empty(root.QueryAll(".match"));
        Assert.Throws<ObjectDisposedException>(() => matches[1].ElementId);
    }
}
