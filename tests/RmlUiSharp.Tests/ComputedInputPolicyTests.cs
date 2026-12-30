namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ComputedInputPolicyTests
{
    [Fact]
    public void InheritedPointerAndFocusPoliciesDriveHitTestingCursorAndTabNavigation()
    {
        var host = new CursorHost();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(host).Build();
        using var context = ui.CreateContext("computed-input-policy", 160, 120).EnableMouseCursor();
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #back, #overlay { position: absolute; left: 0; top: 0; width: 100px; height: 70px; }
            #back { cursor: pointer; tab-index: auto; }
            #overlay { z-index: 1; pointer-events: none; focus: none; cursor: crosshair; }
            #target { display: block; width: 100px; height: 70px; tab-index: auto; }
            </style></head>
            <body><div id="back"/><div id="overlay"><div id="target"/></div></body></rml>
            """).Show(RmlModalFlag.None, RmlFocusFlag.None);
        var target = doc["target"];
        context.Update();

        var disabled = target.GetComputedStyle();
        Assert.Equal("none", disabled["pointer-events"].Text);
        Assert.Equal("none", disabled["focus"].Text);
        Assert.Equal("auto", disabled["tab-index"].Text);
        Assert.Equal("crosshair", disabled.GetString("cursor"));
        Assert.Equal("back", context.GetElementAtPoint(new(20, 20))?.ElementId);
        Assert.Equal("back", doc.FindNextTabElement(forward: false)?.ElementId);
        Assert.False(target.TryFocus());
        context.MouseMove(20, 20);
        Assert.Equal("pointer", host.Cursor);

        doc["overlay"].SetStyle("pointer-events", "auto").SetStyle("focus", "auto");
        context.Update();
        var enabled = target.GetComputedStyle();
        Assert.Equal("auto", enabled["pointer-events"].Text);
        Assert.Equal("auto", enabled["focus"].Text);
        Assert.Equal("target", context.GetElementAtPoint(new(21, 21))?.ElementId);
        Assert.Equal("target", doc.FindNextTabElement(forward: false)?.ElementId);
        Assert.True(target.TryFocus());
        Assert.Equal("target", context.FocusElement?.ElementId);
        context.MouseMove(21, 21);
        Assert.Equal("crosshair", enabled.GetString("cursor"));
        Assert.Equal("crosshair", host.Cursor);

        target.SetStyle("tab-index", "none");
        context.Update();
        Assert.Equal("none", target.GetComputedStyle()["tab-index"].Text);
        Assert.Equal("back", doc.FindNextTabElement(forward: false)?.ElementId);
    }

    [Fact]
    public void ResolvedScrollPoliciesContainTheWheelAndSizeTheNativeScrollbar()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-scroll-policy", 200, 150)
            .SetScale(2).SetDefaultScrollBehavior(RmlScrollBehavior.Instant);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #scroll, #stop, #spacer { display: block; }
            #scroll { width: 120px; height: 80px; overflow: auto; }
            #stop { width: 90px; height: 40px; overscroll-behavior: contain; drag: clone; }
            #spacer { height: 240px; }
            scrollbarvertical { width: 10px; }
            #stop, scrollbarvertical { scrollbar-margin: 3dp; }
            </style></head>
            <body><div id="scroll"><div id="stop"/><div id="spacer"/></div></body></rml>
            """).Show();
        var scroll = doc["scroll"];
        var stop = doc["stop"];
        context.Update();

        var contained = stop.GetComputedStyle();
        Assert.Equal("contain", contained["overscroll-behavior"].Text);
        Assert.Equal("clone", contained["drag"].Text);
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Pixels, 6), contained.GetLength("scrollbar-margin"));
        var scrollbar = Assert.IsType<RmlScrollbar>(scroll.GetScrollbar(RmlScrollbarOrientation.Vertical));
        Assert.Equal(74f, scrollbar.Bounds.Height);
        context.MouseMove(20, 20);
        Assert.Equal("stop", context.HoverElement?.ElementId);
        context.MouseWheel(1);
        Assert.Equal(0f, scroll.ScrollTop);

        stop.SetStyle("overscroll-behavior", "auto").SetStyle("drag", "block").SetStyle("scrollbar-margin", "1dp");
        context.Update();
        var forwarded = stop.GetComputedStyle();
        Assert.Equal("auto", forwarded["overscroll-behavior"].Text);
        Assert.Equal("block", forwarded["drag"].Text);
        Assert.Equal(2f, forwarded.GetNumber("scrollbar-margin"));
        context.MouseWheel(1);
        Assert.True(scroll.ScrollTop > 0f);
    }

    [Fact]
    public void NumericAndKeywordClipPoliciesControlTheNativeScissor()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-clip-policy", 200, 150);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #outer, #inner, #fill { display: block; }
            #outer { position: relative; left: 12px; top: 19px; width: 100px; height: 80px; clip: always; }
            #inner { position: relative; left: 7px; top: 11px; width: 47px; height: 31px; overflow: hidden; clip: always; }
            #fill { width: 130px; height: 90px; clip: 1; }
            </style></head><body><div id="outer"><div id="inner"><div id="fill"/></div></div></body></rml>
            """).Show();
        var fill = doc["fill"];
        context.Update();
        var numeric = fill.GetComputedStyle();
        Assert.Equal(RmlUnit.Number, numeric["clip"].Unit);
        Assert.Equal(1f, numeric.GetNumber("clip"));
        Assert.Equal(new RmlClip(12, 19, 100, 80), fill.GetScissorRegion());

        fill.SetStyle("clip", "auto");
        context.Update();
        var automatic = fill.GetComputedStyle();
        Assert.Equal(RmlUnit.Keyword, automatic["clip"].Unit);
        Assert.Equal("auto", automatic["clip"].Text);
        Assert.Equal(new RmlClip(19, 30, 47, 31), fill.GetScissorRegion());

        fill.SetStyle("clip", "none");
        context.Update();
        Assert.Equal("none", fill.GetComputedStyle()["clip"].Text);
        Assert.Null(fill.GetScissorRegion());
    }

    private sealed class CursorHost : IRmlSystemInterface
    {
        public string? Cursor { get; private set; }
        public void SetMouseCursor(string name) => Cursor = name;
    }
}
