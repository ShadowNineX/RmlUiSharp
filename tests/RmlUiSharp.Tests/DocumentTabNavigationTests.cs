namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DocumentTabNavigationTests
{
    [Fact]
    public void FindsTabStopsFromTheDocumentRootWithoutMovingFocus()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tab-navigation", 320, 240);
        using var active = context.LoadDocumentFromMemory("<rml><body><input id='active' tabindex='1'/></body></rml>").Show();
        using var panel = context.LoadDocumentFromMemory("""
            <rml><body>
              <input id="hidden-first" tabindex="1" style="display:none"/>
              <div><input id="first" tabindex="1"/></div>
              <input id="middle" tabindex="2"/>
              <div><input id="last" tabindex="3"/></div>
              <input id="hidden-last" tabindex="4" style="display:none"/>
            </body></rml>
            """).Show(RmlModalFlag.None, RmlFocusFlag.None);
        using var empty = context.LoadDocumentFromMemory("<rml><body><div/></body></rml>");
        context.Update();
        active["active"].Focus();

        var start = panel.FindNextTabElement();
        Assert.Equal("first", start?.ElementId);
        Assert.Same(panel, start?.OwnerDocument);
        Assert.Equal("last", panel.FindNextTabElement(forward: false)?.ElementId);
        Assert.Equal("active", context.FocusElement?.ElementId);
        Assert.Null(empty.FindNextTabElement());
        Assert.Null(empty.FindNextTabElement(forward: false));

        panel["first"].SetStyle("display", "none");
        panel.UpdateDocument();
        Assert.Equal("middle", panel.FindNextTabElement()?.ElementId);
        Assert.Equal("active", context.FocusElement?.ElementId);
        panel.Close();
        Assert.Throws<ObjectDisposedException>(() => panel.FindNextTabElement());
        Assert.Throws<ObjectDisposedException>(() => start!.ElementId);
    }
}
