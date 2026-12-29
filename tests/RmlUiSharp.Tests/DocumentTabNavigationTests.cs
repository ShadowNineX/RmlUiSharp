namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DocumentTabNavigationTests
{
    [Theory]
    [InlineData(RmlKey.Down, RmlKey.Up)]
    [InlineData(RmlKey.Right, RmlKey.Left)]
    public void TreeOrderArrowsCrossScrollContainersAndStopAtDocumentEdges(RmlKey forward, RmlKey backward)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("tree-navigation", 320, 240);
        context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              .stop { display:block; width:30px; height:12px; tab-index:auto; nav:tree-order; }
              #viewport { display:block; width:100px; height:40px; overflow:auto; }
              #gap { display:block; height:80px; }
            </style></head><body>
              <div id="first" class="stop"/>
              <div id="viewport">
                <div id="upper" class="stop"/>
                <div id="gap"/>
                <div id="lower" class="stop"/>
              </div>
              <div id="last" class="stop"/>
            </body></rml>
            """).Show();
        context.Update();
        var viewport = document["viewport"];
        Assert.True(viewport.Layout.ScrollSize.Y > viewport.Layout.Client.Height);
        document["first"].Focus();

        void Press(RmlKey key, string expected, RmlModifiers modifiers = default)
        {
            context.KeyDown(key, modifiers);
            context.KeyUp(key, modifiers);
            Assert.Equal(expected, context.FocusElement?.ElementId);
        }

        Press(backward, "first");
        Press(forward, "upper");
        Assert.Equal(0f, viewport.ScrollTop);
        Press(forward, "lower");
        Assert.True(viewport.ScrollTop > 0);
        Press(forward, "last");
        Press(forward, "last");
        Press(backward, "lower");
        Press(backward, "upper");
        Press(backward, "first");
        Press(RmlKey.Tab, "last", RmlModifiers.Shift);
        Press(RmlKey.Tab, "first");
    }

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
