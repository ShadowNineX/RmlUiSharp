namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ContextTests
{
    [Fact]
    public void ContextExposesDimensionsThemesAndEmptyDocuments()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("context-extra", 320, 240);
        Assert.Equal((320, 240), context.Dimensions);
        context.Resize(640, 480).SetScale(1.5f).SetTheme("dark").EnableMouseCursor(false);
        Assert.Equal((640, 480), context.Dimensions);
        Assert.Equal(1.5f, context.Scale);
        Assert.True(context.IsThemeActive("dark"));
        context.SetTheme("dark", false);
        Assert.False(context.IsThemeActive("dark"));
        Assert.False(context.IsMouseInteracting);
        Assert.False(double.IsNaN(context.NextUpdateDelay));
        context.RequestNextUpdate(0);
        Assert.Equal(0, context.NextUpdateDelay);
        Assert.Throws<ArgumentOutOfRangeException>(() => context.RequestNextUpdate(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.RequestNextUpdate(double.NaN));
        using var document = context.CreateDocument();
        document.Root.Append("div").SetAttribute("id", "created");
        Assert.Equal("div", document["created"].TagName);
        Assert.Throws<RmlException>(() => context.CreateDocument("no-such-instancer"));
        var touch = new RmlTouch[] { new(7, 10, 10) };
        context.TouchStart(touch);
        context.TouchMove(touch);
        context.TouchEnd(touch);
        context.TouchStart(touch);
        context.TouchCancel(touch);
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TouchMove([new(1, float.NaN, 0)]));
    }

    [Fact]
    public void TraversalStaysWithinTheDocumentAndStaleElementsFail()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("traversal", 320, 240);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='parent'><p id='a' class='item'/><p id='b'/></div></body></rml>");
        var parent = document["parent"];
        var a = document["a"];
        var b = document["b"];
        Assert.Equal(2, parent.ChildCount);
        Assert.Equal("a", parent.GetChild(0)?.ElementId);
        Assert.Null(parent.GetChild(-1));
        Assert.Null(parent.GetChild(100));
        Assert.Equal("parent", a.Parent?.ElementId);
        Assert.Equal("b", a.NextSibling?.ElementId);
        Assert.Equal("a", b.PreviousSibling?.ElementId);
        Assert.True(a.Matches("p.item"));
        Assert.Equal("parent", a.Closest("#parent")?.ElementId);
        Assert.Null(a.Closest(".missing"));
        Assert.Null(document.Root.Parent);
        a.SetPseudoClass("checked");
        Assert.True(a.HasPseudoClass("checked"));
        a.SetPseudoClass("checked", false);
        Assert.False(a.HasPseudoClass("checked"));
        Assert.Equal((0f, 0f), a.ScrollOffset);
        a.SetScroll(0, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.SetScroll(float.NaN, 0));
        parent.SetInnerRml("<p id='new'/>");
        Assert.Throws<RmlException>(() => a.Parent);
    }

    [Fact]
    public void DebuggerCanSwitchContextsAndReinitializeAfterHostDisposal()
    {
        using var ui = RmlUi.Create();
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var target = ui.CreateContext("debug-target", 640, 480);
        using var debugger = RmlDebugger.Initialize(host);
        debugger.IsVisible = true;
        host.Update();
        Assert.True(debugger.IsVisible);
        debugger.SetContext(target);
        debugger.IsVisible = false;
        host.Update();
        Assert.False(debugger.IsVisible);
        Assert.Throws<RmlException>(() => RmlDebugger.Initialize(target));
        host.Dispose();
        Assert.Throws<ObjectDisposedException>(() => debugger.IsVisible);
        using var replacement = RmlDebugger.Initialize(target);
        replacement.IsVisible = true;
        target.Update();
        Assert.True(replacement.IsVisible);
        replacement.Dispose();
        Assert.Throws<ObjectDisposedException>(() => replacement.SetContext(target));
    }
}
