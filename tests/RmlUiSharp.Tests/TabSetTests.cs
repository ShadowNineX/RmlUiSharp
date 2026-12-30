namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TabSetTests
{
    [Fact]
    public void TabOverloadsPreserveSelectionAndLifetimeThroughReplacementAndRemoval()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tab-overloads", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><tabset id='tabs'/></body></rml>").Show();
        var tabs = document["tabs"];
        Assert.Equal(0, tabs.TabCount);
        Assert.Equal(0, tabs.ActiveTabIndex);

        Assert.Same(tabs, tabs.SetTab(-2, "<span id='one'>One</span>").SetTabPanel(-2, "<div id='first'>First</div>"));
        tabs.SetTab(99, "<span id='two'>Two</span>").SetTabPanel(99, "<div id='second'>Second</div>");
        context.Update();
        var firstTitle = Assert.IsType<RmlElement>(document["one"].Parent);
        var firstPanel = Assert.IsType<RmlElement>(document["first"].Parent);
        var oldTitle = Assert.IsType<RmlElement>(document["two"].Parent);
        var oldPanel = Assert.IsType<RmlElement>(document["second"].Parent);
        Assert.Equal(2, tabs.TabCount);
        Assert.Equal("One", firstTitle.TextContent);
        Assert.Equal("Second", oldPanel.TextContent);
        Assert.True(firstTitle.HasPseudoClass("selected"));
        Assert.True(firstPanel.GetVisibility());
        Assert.False(oldTitle.HasPseudoClass("selected"));
        Assert.False(oldPanel.GetVisibility());

        var changes = new List<(string Target, int Index)>();
        using var listener = tabs.Subscribe("tabchange", e =>
            changes.Add((e.TargetId, Assert.IsType<int>(e.Parameters["tab_index"]))));
        Assert.Same(tabs, tabs.SetActiveTab(1).SetActiveTab(1));
        context.Update();
        Assert.Equal(1, tabs.ActiveTabIndex);
        Assert.Equal(("tabs", 1), Assert.Single(changes));
        Assert.False(firstTitle.HasPseudoClass("selected"));
        Assert.False(firstPanel.GetVisibility());
        Assert.True(oldTitle.HasPseudoClass("selected"));
        Assert.True(oldPanel.GetVisibility());

        var replacementTitle = document.CreateElement("tab").SetText("Replacement");
        var replacementPanel = document.CreateElement("panel");
        var panelChild = replacementPanel.Append("div").SetText("New panel");
        Assert.Same(tabs, tabs.SetTab(1, replacementTitle).SetTabPanel(1, replacementPanel));
        context.Update();
        Assert.Throws<RmlException>(() => oldTitle.TagName);
        Assert.Throws<RmlException>(() => oldPanel.TagName);
        Assert.False(replacementTitle.IsDetached);
        Assert.Same(document, panelChild.OwnerDocument);
        Assert.True(replacementTitle.HasPseudoClass("selected"));
        Assert.True(replacementPanel.HasPseudoClass("selected"));
        Assert.True(replacementPanel.GetVisibility());
        Assert.Equal(2, tabs.TabCount);
        Assert.Equal(1, tabs.ActiveTabIndex);
        Assert.Single(changes);

        tabs.RemoveTab(-1).RemoveTab(99);
        Assert.Equal(2, tabs.TabCount);
        Assert.Same(tabs, tabs.RemoveTab(1));
        Assert.Equal(1, tabs.TabCount);
        Assert.Throws<RmlException>(() => replacementTitle.TagName);
        Assert.Throws<RmlException>(() => replacementPanel.TagName);
        Assert.Throws<RmlException>(() => panelChild.TagName);
        Assert.Single(changes);

        tabs.SetActiveTab(0);
        context.Update();
        Assert.Equal(0, tabs.ActiveTabIndex);
        Assert.True(firstTitle.HasPseudoClass("selected"));
        Assert.True(firstPanel.GetVisibility());
        Assert.Equal([("tabs", 1), ("tabs", 0)], changes);
    }
}
