namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TabDefaultActionTests
{
    [Fact]
    public void DirectTabClickInvokesSelectionAndTabChangeWithoutDispatchingClick()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tab-default-click", 400, 300);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><tabset id="tabs"/></body></rml>
            """).Show();
        var tabs = document["tabs"];
        tabs.SetTab(0, "<span id='one'>One</span>").SetTabPanel(0, "<span id='panel'>First</span>")
            .SetTab(1, "<span id='two'>Two</span>").SetTabPanel(1, "Second");
        context.Update();
        Assert.Equal(0, tabs.ActiveTabIndex);

        var clicks = 0;
        var changes = new List<int>();
        using var click = tabs.Subscribe("click", _ => clicks++);
        using var change = tabs.Subscribe("tabchange", e => changes.Add(Assert.IsType<int>(e.Parameters["tab_index"])));
        var two = document["two"];
        Assert.Same(tabs, tabs.ProcessTabClick(two));
        Assert.Equal(1, tabs.ActiveTabIndex);
        Assert.True(two.Parent!.HasPseudoClass("selected"));
        Assert.Equal([1], changes);
        Assert.Equal(0, clicks);

        tabs.ProcessTabClick(two).ProcessTabClick(document["panel"]).ProcessTabClick(tabs);
        Assert.Equal(1, tabs.ActiveTabIndex);
        Assert.Equal([1], changes);

        document["one"].Click();
        Assert.Equal(0, tabs.ActiveTabIndex);
        Assert.Equal([1, 0], changes);
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void DirectTabClickRejectsAnUnrelatedOrExpiredTarget()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tab-default-invalid", 400, 300);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><tabset id="tabs"/><span id="outside">Outside</span></body></rml>
            """).Show();
        using var other = context.LoadDocumentFromMemory("<rml><body><span id='other'>Other</span></body></rml>");
        var tabs = document["tabs"];
        var outside = document["outside"];
        tabs.SetTab(0, "One").SetTabPanel(0, "First");
        Assert.Throws<RmlException>(() => tabs.ProcessTabClick(outside));
        Assert.Throws<RmlException>(() => tabs.ProcessTabClick(other["other"]));
        Assert.Throws<RmlException>(() => tabs.ProcessTabClick(document.CreateElement("tab")));
        Assert.Throws<RmlException>(() => outside.ProcessTabClick(outside));
        Assert.Throws<ArgumentNullException>(() => tabs.ProcessTabClick(null!));
        Assert.Equal(0, tabs.ActiveTabIndex);

        var expired = other["other"];
        other.Dispose();
        Assert.Throws<ObjectDisposedException>(() => tabs.ProcessTabClick(expired));
    }
}
