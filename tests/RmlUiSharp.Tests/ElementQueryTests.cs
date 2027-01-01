namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementQueryTests
{
    [Fact]
    public void DirectQueriesUseExactNamesAndBreadthFirstDescendants()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("direct-query", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="root" class="token">
              <span id="outer"><span id="nested"/></span><span id="sibling"/>
            </div></body></rml>
            """);
        var root = document["root"];
        document["nested"].SetClass("menu:item");
        document["sibling"].SetClass("menu:item");
        Assert.Equal(new[] { "outer", "sibling", "nested" }, root.GetElementsByTagName("span").Select(e => e.ElementId));
        Assert.Equal(new[] { "outer", "sibling" }, root.GetElementsByTagName("span", stopTag: "span").Select(e => e.ElementId));
        Assert.Equal(3, root.GetElementsByTagName("span", stopTag: "").Count);
        Assert.Equal(new[] { "sibling", "nested" }, root.GetElementsByClassName("menu:item").Select(e => e.ElementId));
        Assert.Empty(root.GetElementsByTagName("SPAN"));
        Assert.Empty(root.GetElementsByClassName("Menu:item"));
        Assert.Empty(root.GetElementsByClassName("token"));
        Assert.Equal(3, root.QueryAll("span").Count);
    }

    [Fact]
    public void ClosestStartsAtTheParentWhileScopedQueriesVisitDescendantsInTreeOrder()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scoped-query", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="root" class="hit">
              <div id="branch"><span id="nested" class="hit"/></div><span id="sibling" class="hit"/>
            </div></body></rml>
            """);

        var root = document["root"];
        var nested = document["nested"];
        Assert.True(root.Matches(".hit"));
        Assert.Null(root.Closest(".hit"));
        Assert.Equal("root", nested.Closest(".hit")?.ElementId);
        Assert.Equal("branch", nested.Closest(".hit, #branch")?.ElementId);
        Assert.Equal("nested", root.Query(".hit")?.ElementId);
        Assert.Equal(new[] { "nested", "sibling" }, root.QueryAll(".hit, span").Select(element => element.ElementId));
        Assert.Equal("sibling", root.Query(":scope > .hit")?.ElementId);
    }

    [Fact]
    public void LiteralIdsAndDensityUseNativeSubtreeAndContextRules()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("literal-query", 100, 100).SetScale(2.5f);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="root"><span id="#self"/></div></body></rml>
            """);
        var root = document["root"];
        Assert.Equal("root", root.GetById("#self")?.ElementId);
        Assert.Equal("#self", root.GetByExactId("#self")?.ElementId);
        Assert.Equal("root", root.GetByExactId("root")?.ElementId);
        Assert.Null(root.GetByExactId("#parent"));
        Assert.Equal(2.5f, root.DensityIndependentPixelRatio);
        Assert.Equal(2.5f, root.GetByExactId("#self")!.DensityIndependentPixelRatio);
        var detached = document.CreateElement("div");
        Assert.Equal(1, detached.DensityIndependentPixelRatio);
        root.AppendChild(detached);
        Assert.Equal(2.5f, detached.DensityIndependentPixelRatio);
    }

    [Fact]
    public void InvalidUtf16CannotAliasAnElementOrDocumentWithAReplacementCharacterId()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-identifier-query", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body id='doc-�'><div id='item-�'/></body></rml>");
        var root = document.Root;
        var element = Assert.IsType<RmlElement>(root.GetByExactId("item-\uFFFD"));

        Assert.Throws<System.Text.EncoderFallbackException>(() => context.LoadDocumentFromMemory("<rml><body id='doc-\uD800'/></rml>"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => root.SetInnerRml("<div id='item-\uD800'/>"));
        Assert.Equal(1, context.DocumentCount);
        Assert.Throws<System.Text.EncoderFallbackException>(() => root.GetByExactId("item-\uD800"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => root.GetById("item-\uD800"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => root.Query("#item-\uD800"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => root.QueryAll("#item-\uD800"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => context.RootElement.Query("#item-\uD800"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => context.RootElement.QueryAll("#item-\uD800"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => context.GetDocument("doc-\uD800"));
        Assert.Throws<System.Text.EncoderFallbackException>(() => element.SetElementId("other-\uD800"));

        element.SetClass("class-\uFFFD").SetPseudoClass("state-\uFFFD");
        Assert.Throws<System.Text.EncoderFallbackException>(() => element.SetClass("class-\uD800", false));
        Assert.Throws<System.Text.EncoderFallbackException>(() => element.HasPseudoClass("state-\uD800"));
        Assert.True(element.HasClass("class-\uFFFD"));
        Assert.True(element.HasPseudoClass("state-\uFFFD"));
        element.SetClassNames("class-\uFFFD \u00A0");
        Assert.True(element.HasClass("\u00A0"));
        Assert.Equal(element.ElementId, Assert.Single(root.GetElementsByClassName("\u00A0")).ElementId);
        Assert.False(element.SetClass("\u00A0", false).HasClass("\u00A0"));

        Assert.Equal("item-\uFFFD", element.ElementId);
        Assert.Same(document, context.GetDocument("doc-\uFFFD"));
        Assert.Equal("item-\uFFFD", root.GetById("item-\uFFFD")?.ElementId);
        element.SetElementId("item-\U0001F680");
        Assert.Equal("item-\U0001F680", root.GetByExactId("item-\U0001F680")?.ElementId);

        root.SetElementId("\u00A0");
        element.SetElementId("\u2002");
        Assert.Same(document, context.GetDocument("\u00A0"));
        Assert.Equal("\u2002", root.GetById("\u2002")?.ElementId);
        root.SetElementId("");
        Assert.Same(document, context.GetDocument(""));
        Assert.Equal("", root.GetById("")?.ElementId);
    }

    [Fact]
    public void DirectQueriesWorkOnDetachedTreesAndReturnSnapshots()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("detached-query", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='host'/></body></rml>");
        var root = document.CreateElement("div");
        var child = document.CreateElement("span").SetClass("part:one");
        root.AppendChild(child);
        var tags = root.GetElementsByTagName("span");
        var classes = root.GetElementsByClassName("part:one");
        root.AppendChild(document.CreateElement("span").SetClass("part:one"));
        Assert.Single(tags);
        Assert.Single(classes);
        Assert.Equal(2, root.GetElementsByTagName("span").Count);
        Assert.Equal(2, root.GetElementsByClassName("part:one").Count);
        root.ReleaseDetached();
    }

    [Fact]
    public void PseudoClassesAreSnapshotsAndAllNamesAreValidated()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("pseudo-query", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];
        element.SetPseudoClass("custom-one").SetPseudoClass("custom-two");
        var snapshot = element.ActivePseudoClasses;
        Assert.Contains("custom-one", snapshot);
        Assert.Contains("custom-two", snapshot);
        Assert.True(element.HasPseudoClasses());
        Assert.True(element.HasPseudoClasses("custom-one", "custom-one", "custom-two"));
        Assert.False(element.HasPseudoClasses("custom-one", "missing"));
        Assert.False(element.HasPseudoClasses("CUSTOM-ONE"));
        Assert.Throws<ArgumentException>(() => element.HasPseudoClasses("missing", ""));
        Assert.Throws<ArgumentException>(() => element.HasPseudoClasses("missing", "bad\0name"));
        element.SetPseudoClass("custom-one", false);
        Assert.Contains("custom-one", snapshot);
        Assert.DoesNotContain("custom-one", element.ActivePseudoClasses);
    }

    [Fact]
    public void QueryAndPseudoApisRejectInvalidNamesAndDisposedElements()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("disposed-query", 100, 100);
        var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];
        Assert.Throws<ArgumentException>(() => element.GetElementsByTagName(" "));
        Assert.Throws<ArgumentException>(() => element.GetElementsByClassName("bad\0name"));
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => element.GetElementsByTagName("span"));
        Assert.Throws<ObjectDisposedException>(() => element.GetElementsByClassName("class"));
        Assert.Throws<ObjectDisposedException>(() => element.QueryAll("span"));
        Assert.Throws<ObjectDisposedException>(() => element.ActivePseudoClasses);
        Assert.Throws<ObjectDisposedException>(() => element.HasPseudoClasses());
    }
}
