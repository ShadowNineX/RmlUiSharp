using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ScrollingTests
{
    private const string Markup = """
        <rml><head><style>
          body { margin:0; }
          #outer { display:block; width:60px; height:60px; overflow:scroll; }
          #inner { display:block; position:relative; margin-top:100px; width:40px; height:40px; overflow:scroll; }
          #space { display:block; width:180px; height:180px; }
          #target { display:block; position:absolute; left:120px; top:130px; width:10px; height:10px; }
        </style></head><body><div id="outer"><div id="inner"><div id="space"></div><div id="target"></div></div></div></body></rml>
        """;

    [Fact]
    public void ScrollbarWidgetsCanBeSizedHiddenAndReusedWithoutExposingNativeChildren()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scrollbar", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            #host { display:block; width:100px; height:80px; }
            scrollbarvertical { width:12px; }
            scrollbarhorizontal { height:9px; }
            </style></head><body><div id="host"/></body></rml>
            """).Show();
        context.Update();
        var host = document["host"];
        const RmlScrollbarOrientation vertical = RmlScrollbarOrientation.Vertical;
        const RmlScrollbarOrientation horizontal = RmlScrollbarOrientation.Horizontal;
        Assert.Null(host.GetScrollbar(vertical));
        Assert.Equal(0f, host.GetScrollbarSize(horizontal));
        Assert.Same(host, host.EnableScrollbar(vertical, 100).EnableScrollbar(horizontal, 100)
            .UpdateScrollbarProperties().FormatScrollbars().UpdateScrollbar(vertical)
            .UpdateScrollbar(horizontal).UpdateScrollbarArrows());
        var bar = Assert.IsType<RmlScrollbar>(host.GetScrollbar(vertical));
        Assert.Equal(12f, bar.Size);
        Assert.Equal(12f, bar.Bounds.Width);
        Assert.Equal(9f, host.GetScrollbarSize(horizontal));
        Assert.Same(host, host.DisableScrollbar(vertical));
        Assert.Equal(0f, host.GetScrollbar(vertical)?.Size);
        Assert.Equal(9f, host.GetScrollbarSize(horizontal));
        Assert.Equal(12f, host.EnableScrollbar(vertical, 100).GetScrollbarSize(vertical));
        Assert.Throws<ArgumentOutOfRangeException>(() => host.GetScrollbar((RmlScrollbarOrientation)2));
        Assert.Throws<ArgumentOutOfRangeException>(() => host.EnableScrollbar(vertical, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => host.EnableScrollbar(horizontal, -1));
        document.Dispose();
        Assert.Equal(12f, bar.Size);
    }

    [Fact]
    public void UpdatingScrollbarPropertiesRefreshesVisibilityBeforeContextUpdate()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scrollbar-properties", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #host { display:block; width:100px; height:80px; overflow-y:scroll; }
              #content { display:block; height:240px; }
              scrollbarvertical { width:12px; }
            </style></head><body><div id="host"><div id="content"/></div></body></rml>
            """).Show();
        context.Update();
        var host = document["host"];
        const RmlScrollbarOrientation vertical = RmlScrollbarOrientation.Vertical;
        var bar = Assert.IsType<RmlElementChildView>(host.GetChildView(host.ChildCount, includeNonDom: true));
        Assert.Equal("scrollbarvertical", bar.TagName);
        Assert.Equal("visible", bar.GetComputedStyle()["visibility"].Text);

        host.DisableScrollbar(vertical);
        Assert.Equal("visible", bar.GetComputedStyle()["visibility"].Text);
        Assert.Same(host, host.UpdateScrollbarProperties());
        Assert.Equal("hidden", bar.GetComputedStyle()["visibility"].Text);

        host.EnableScrollbar(vertical, 100);
        Assert.Equal("hidden", bar.GetComputedStyle()["visibility"].Text);
        host.UpdateScrollbarProperties();
        Assert.Equal("visible", bar.GetComputedStyle()["visibility"].Text);
    }

    [Fact]
    public void UpdatingOneScrollbarRepositionsOnlyItsThumbAfterTheScrollExtentChanges()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scrollbar-position", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin:0; }
              #host { display:block; width:100px; height:80px; overflow:scroll; }
              #content { display:block; width:300px; height:300px; }
              scrollbarvertical { width:12px; }
              scrollbarhorizontal { height:12px; }
              sliderbar { width:12px; height:12px; }
            </style></head><body><div id="host"><div id="content"/></div></body></rml>
            """).Show();
        context.Update();

        var host = document["host"];
        var verticalThumb = FindThumb("scrollbarvertical");
        var horizontalThumb = FindThumb("scrollbarhorizontal");
        var verticalStart = verticalThumb.Bounds.Y;
        var horizontalStart = horizontalThumb.Bounds.X;

        host.SetScrollTop(120).SetScrollLeft(120);
        var verticalBefore = verticalThumb.Bounds.Y;
        var horizontalBefore = horizontalThumb.Bounds.X;
        Assert.True(verticalBefore > verticalStart);
        Assert.True(horizontalBefore > horizontalStart);

        host.SetScrollableOverflowRectangle(host.Layout.ScrollSize * 2, clampScrollOffset: false);
        Assert.Equal(120f, host.ScrollTop);
        Assert.Equal(120f, host.ScrollLeft);
        Assert.Equal(verticalBefore, verticalThumb.Bounds.Y);
        Assert.Equal(horizontalBefore, horizontalThumb.Bounds.X);

        Assert.Same(host, host.UpdateScrollbar(RmlScrollbarOrientation.Vertical));
        var verticalAfter = verticalThumb.Bounds.Y;
        Assert.True(verticalAfter > verticalStart && verticalAfter < verticalBefore);
        Assert.Equal(horizontalBefore, horizontalThumb.Bounds.X);

        host.UpdateScrollbar(RmlScrollbarOrientation.Horizontal);
        Assert.Equal(verticalAfter, verticalThumb.Bounds.Y);
        var horizontalAfter = horizontalThumb.Bounds.X;
        Assert.True(horizontalAfter > horizontalStart && horizontalAfter < horizontalBefore);

        RmlElementChildView FindThumb(string scrollbarTag)
        {
            var scrollbar = Assert.Single(Enumerable.Range(0, host.GetChildCount(includeNonDom: true))
                .Select(index => host.GetChildView(index, includeNonDom: true)!), child => child.TagName == scrollbarTag);
            return Assert.Single(Enumerable.Range(0, scrollbar.GetChildCount(includeNonDom: true))
                .Select(index => scrollbar.GetChildView(index, includeNonDom: true)!), child => child.TagName == "sliderbar");
        }
    }

    [Fact]
    public void HeldScrollbarArrowRepeatsOnTheHostClockUntilRelease()
    {
        var clock = new Clock { Time = 1 };
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("scrollbar-repeat", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin:0; }
            #host { display:block; width:100px; height:80px; overflow-y:scroll; }
            #content { display:block; height:500px; }
            scrollbarvertical { width:12px; }
            scrollbarvertical sliderarrowinc { display:block; width:12px; height:8px; }
            </style></head><body><div id="host"><div id="content"/></div></body></rml>
            """).Show();
        context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant);
        context.Update();

        var host = document["host"];
        var bar = Assert.IsType<RmlScrollbar>(host.GetScrollbar(RmlScrollbarOrientation.Vertical)).Bounds;
        var x = (int)(bar.X + bar.Width / 2);
        var y = (int)(bar.Y + bar.Height - 4);
        Assert.Equal("sliderarrowinc", context.GetElementAtPoint(new(x, y))?.TagName);

        Assert.Equal(0f, host.ScrollTop);
        context.MouseMove(x, y);
        context.MouseDown();
        var afterPress = host.ScrollTop;
        Assert.True(afterPress > 0);

        clock.Time += .25;
        host.UpdateScrollbarArrows();
        Assert.Equal(afterPress, host.ScrollTop);

        clock.Time += .30;
        host.UpdateScrollbarArrows();
        var afterRepeat = host.ScrollTop;
        Assert.True(afterRepeat > afterPress);

        context.MouseUp();
        clock.Time += .25;
        host.UpdateScrollbarArrows();
        Assert.Equal(afterRepeat, host.ScrollTop);
    }

    [Fact]
    public void HitTestingDoesNotTransferOwnershipOfScrollbarParts()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("bar-hit", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin:0; }
            #host { display:block; width:100px; height:80px; overflow:scroll; }
            scrollbarvertical { width:12px; }
            scrollbarhorizontal { height:9px; }
            </style></head><body><div id="host"/></body></rml>
            """).Show();
        context.Update();
        var host = document["host"];
        var bar = host.GetScrollbar(RmlScrollbarOrientation.Vertical)!.Value.Bounds;
        var hit = Assert.IsType<RmlElement>(context.GetElementAtPoint(new(bar.X + 4, bar.Y + 20)));
        var parent = Assert.IsType<RmlElement>(hit.Parent);
        var replacement = document.CreateElement("span");
        Assert.Throws<RmlException>(() => parent.ReplaceChild(replacement, hit));
        Assert.True(replacement.IsDetached);
        Assert.Throws<RmlException>(() => parent.RemoveChild(hit));
        host.AppendChild(replacement, dom: false);
        Assert.True(host.RemoveChild(replacement).IsDetached);
        context.Update();
        Assert.Equal(12f, host.GetScrollbarSize(RmlScrollbarOrientation.Vertical));
    }

    [Theory]
    [InlineData(float.NaN, 0f, "y")]
    [InlineData(float.PositiveInfinity, 0f, "y")]
    [InlineData(float.NegativeInfinity, 0f, "y")]
    [InlineData(0f, float.NaN, "x")]
    [InlineData(0f, float.PositiveInfinity, "x")]
    [InlineData(0f, float.NegativeInfinity, "x")]
    public void MouseWheelRejectsNonFiniteDeltasBeforeDispatch(float y, float x, string parameter)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("wheel-validation", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin:0; }
              #host { display:block; width:100px; height:80px; overflow:scroll; }
              #content { display:block; width:400px; height:400px; }
              scrollbarvertical { width:10px; }
              scrollbarhorizontal { height:10px; }
            </style></head><body><div id="host"><div id="content"/></div></body></rml>
            """).Show();
        context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant);
        context.Update();
        var host = document["host"];
        host.ScrollTo(40, 60);
        ui.DispatchEvents();
        context.MouseMove(20, 20);
        Assert.Equal("content", context.HoverElement?.ElementId);
        var wheelEvents = 0;
        var scrollEvents = 0;
        using var wheel = host.Subscribe("mousescroll", _ => wheelEvents++);
        using var scroll = host.Subscribe("scroll", _ => scrollEvents++);

        var error = Record.Exception(() => { context.MouseWheel(y, x); });
        Assert.True(wheelEvents == 0, $"Observed {wheelEvents} wheel events, {scrollEvents} scroll events, and offset {host.ScrollOffset}.");
        Assert.Equal(parameter, Assert.IsType<ArgumentOutOfRangeException>(error).ParamName);
        Assert.Equal(0, scrollEvents);
        Assert.Equal((40f, 60f), host.ScrollOffset);

        Assert.False(context.MouseWheel(y: .5f, x: .25f));
        Assert.Equal(1, wheelEvents);
        Assert.Equal((60f, 100f), host.ScrollOffset);
    }

    [Fact]
    public void MouseWheelPreservesBothAxesAndReportsNativeConsumption()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("wheel-consumption", 300, 240);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin:0; }
              #outer { display:block; width:120px; height:120px; overflow:scroll; }
              #inner { display:block; width:100px; height:100px; overflow:scroll; }
              #content { display:block; width:400px; height:400px; }
              #space { display:block; width:300px; height:300px; }
              scrollbarvertical { width:10px; }
              scrollbarhorizontal { height:10px; }
            </style></head><body><div id="outer"><div id="inner"><div id="content"/></div><div id="space"/></div></body></rml>
            """).Show();
        context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant);
        context.Update();

        var outer = document["outer"];
        var inner = document["inner"];
        var wheel = new List<(float X, float Y)>();
        using var subscription = inner.Subscribe("mousescroll", e =>
            wheel.Add((e.GetParameter("wheel_delta_x", float.NaN), e.GetParameter("wheel_delta_y", float.NaN))));
        context.MouseMove(20, 20);
        Assert.Equal("content", context.HoverElement?.ElementId);

        Assert.False(context.MouseWheel(y: .5f, x: .25f));
        Assert.Equal((.25f, .5f), Assert.Single(wheel));
        Assert.Equal((20f, 40f), inner.ScrollOffset);
        Assert.Equal((0f, 0f), outer.ScrollOffset);

        Assert.False(context.MouseWheel(.25f));
        Assert.Equal((0f, .25f), wheel[1]);
        Assert.Equal((20f, 60f), inner.ScrollOffset);

        using (inner.Intercept("mousescroll", _ => RmlEventPropagation.Stop))
        {
            Assert.False(context.MouseWheel(1f, 1f));
            Assert.Equal((20f, 60f), inner.ScrollOffset);
        }

        inner.ScrollTo(10000, 10000);
        var limit = inner.ScrollOffset;
        Assert.False(context.MouseWheel(1f, 1f));
        Assert.Equal(limit, inner.ScrollOffset);
        Assert.Equal((0f, 0f), outer.ScrollOffset);

        context.MouseLeave();
        var eventCount = wheel.Count;
        Assert.True(context.MouseWheel(1f));
        Assert.Equal(eventCount, wheel.Count);
    }

    [Fact]
    public void MiddleButtonAutoscrollCanBeBlockedAndCanceledByWheelOrRelease()
    {
        var clock = new Clock { Time = 1 };
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("middle-autoscroll", 220, 180);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin:0; }
              #host { display:block; width:120px; height:100px; overflow-y:scroll; }
              #content { display:block; height:600px; }
              scrollbarvertical { width:10px; }
            </style></head><body><div id="host"><div id="content"/></div></body></rml>
            """).Show();
        context.Update();
        var host = document["host"];
        var autoscrollRequests = new List<bool>();
        using var subscription = host.Subscribe("mousescroll", e => autoscrollRequests.Add(e.GetParameter("autoscroll")));

        context.MouseMove(20, 20);
        Assert.Equal("content", context.HoverElement?.ElementId);
        using (host.Intercept("mousescroll", e => e.GetParameter("autoscroll")
            ? RmlEventPropagation.Stop : RmlEventPropagation.Continue))
        {
            Assert.False(context.MouseDown(RmlMouseButton.Middle));
            context.MouseMove(20, 80);
            Advance();
            Assert.Equal(0f, host.ScrollTop);
            Assert.False(context.MouseUp(RmlMouseButton.Middle));
        }

        context.MouseMove(20, 20);
        Assert.False(context.MouseDown(RmlMouseButton.Middle));
        Assert.True(autoscrollRequests[^1]);
        context.MouseMove(20, 80);
        Advance();
        var beforeWheel = host.ScrollTop;
        Assert.True(beforeWheel > 0);

        var requestCount = autoscrollRequests.Count;
        Assert.False(context.MouseWheel(1f));
        Advance();
        Assert.Equal(requestCount, autoscrollRequests.Count);
        Assert.Equal(beforeWheel, host.ScrollTop);
        context.MouseUp(RmlMouseButton.Middle);

        context.MouseMove(20, 20);
        context.MouseDown(RmlMouseButton.Middle);
        context.MouseMove(20, 80);
        Advance();
        var beforeRelease = host.ScrollTop;
        Assert.True(beforeRelease > beforeWheel);
        Assert.False(context.MouseLeave());
        Assert.True(context.IsMouseInteracting);
        Assert.False(context.MouseUp(RmlMouseButton.Middle));
        Assert.False(context.IsMouseInteracting);
        Advance();
        Assert.Equal(beforeRelease, host.ScrollTop);

        void Advance()
        {
            clock.Time += .1;
            context.Update();
        }
    }

    [Fact]
    public void ScrollToClampsAndDefaultBehaviorCanBeInstant()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scroll-to", 240, 240);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var inner = document["inner"];
        Assert.Same(inner, inner.ScrollTo(20, 30));
        Assert.Equal((20f, 30f), inner.ScrollOffset);
        inner.ScrollTo(new Vector2(-10, -20));
        Assert.Equal((0f, 0f), inner.ScrollOffset);
        inner.ScrollTo(10000, 10000);
        var max = inner.ScrollOffset;
        Assert.True(max.Left > 0 && max.Left < 10000);
        Assert.True(max.Top > 0 && max.Top < 10000);
        context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant);
        Assert.Same(inner, inner.ScrollTo(new Vector2(10, 15), RmlScrollBehavior.Auto));
        Assert.Equal((10f, 15f), inner.ScrollOffset);
    }

    [Fact]
    public void IndependentScrollAxesClampAndDispatchOnlyWhenChanged()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scroll-axes", 240, 240);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var inner = document["inner"];
        var events = 0;
        using var subscription = inner.Subscribe("scroll", _ => events++);
        Assert.Same(inner, inner.SetScrollLeft(15));
        Assert.Equal(15, inner.ScrollLeft);
        Assert.Equal(0, inner.ScrollTop);
        Assert.Same(inner, inner.SetScrollTop(25));
        Assert.Equal((15f, 25f), inner.ScrollOffset);
        inner.SetScrollLeft(15).SetScrollTop(25);
        ui.DispatchEvents();
        Assert.Equal(2, events);
        inner.SetScrollLeft(-100);
        Assert.Equal((0f, 25f), inner.ScrollOffset);
        inner.SetScrollTop(10_000);
        Assert.Equal(0, inner.ScrollLeft);
        Assert.InRange(inner.ScrollTop, 26, 9999);
        ui.DispatchEvents();
        Assert.Equal(4, events);
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.SetScrollLeft(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.SetScrollTop(float.PositiveInfinity));
        ui.DispatchEvents();
        Assert.Equal(4, events);
        subscription.Dispose();
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => inner.SetScrollLeft(0));
        Assert.Throws<ObjectDisposedException>(() => inner.SetScrollTop(0));
        Assert.Throws<ObjectDisposedException>(() => inner.ScrollLeft);
        Assert.Throws<ObjectDisposedException>(() => inner.ScrollTop);
    }

    [Fact]
    public void ScrollIntoViewAlignsAndHonorsClosestParent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scroll-view", 240, 240);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var outer = document["outer"];
        var inner = document["inner"];
        var target = document["target"];
        Assert.Same(target, target.ScrollIntoView(parentage: RmlScrollParentage.Closest));
        Assert.True(inner.ScrollOffset.Top > 0);
        Assert.Equal(0, outer.ScrollOffset.Top);
        inner.ScrollTo(0, 0);
        outer.ScrollTo(0, 0);
        target.ScrollIntoView();
        var start = inner.ScrollOffset.Top;
        Assert.True(start > 0);
        Assert.True(outer.ScrollOffset.Top > 0);
        inner.ScrollTo(0, 0);
        outer.ScrollTo(0, 0);
        target.ScrollIntoView(true);
        Assert.Equal(start, inner.ScrollOffset.Top);
        inner.ScrollTo(0, 0);
        outer.ScrollTo(0, 0);
        target.ScrollIntoView(false);
        Assert.True(inner.ScrollOffset.Top > 0);
        Assert.True(inner.ScrollOffset.Top < start);
        inner.ScrollTo(0, 0);
        outer.ScrollTo(0, 0);
        target.ScrollIntoView(RmlScrollAlignment.Center, RmlScrollAlignment.Center, RmlScrollBehavior.Instant, RmlScrollParentage.Closest);
        Assert.InRange(inner.ScrollOffset.Top, 1, start);
        Assert.Equal(0, outer.ScrollOffset.Top);
        var centered = inner.ScrollOffset;
        target.ScrollIntoView(RmlScrollAlignment.Adaptive, RmlScrollAlignment.Adaptive, parentage: RmlScrollParentage.Closest);
        Assert.Equal(centered, inner.ScrollOffset);
    }

    [Fact]
    public void SmoothScrollAdvancesWithHostClock()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("smooth", 240, 240);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var inner = document["inner"];
        context.SetDefaultScrollBehavior(RmlScrollBehavior.Smooth, 1.5f);
        inner.ScrollTo(0, 80, RmlScrollBehavior.Auto);
        Assert.Equal(0, inner.ScrollOffset.Top);
        for (int i = 0; i < 30 && inner.ScrollOffset.Top < 80; i++)
        {
            clock.Time += .1;
            context.Update();
        }
        Assert.InRange(inner.ScrollOffset.Top, 79, 80);
        context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant);
        inner.ScrollTo(0, 0);
        inner.ScrollTo(0, 80, RmlScrollBehavior.Smooth);
        Assert.Equal(0, inner.ScrollOffset.Top);
        clock.Time += .1;
        context.Update();
        Assert.True(inner.ScrollOffset.Top > 0);
    }

    [Fact]
    public void ScrollArgumentsAndDisposedHandlesAreValidated()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scroll-invalid", 100, 100);
        using var document = context.LoadDocumentFromMemory(Markup);
        var inner = document["inner"];
        Assert.Throws<ArgumentOutOfRangeException>(() => context.SetDefaultScrollBehavior((RmlScrollBehavior)99));
        foreach (float speed in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => context.SetDefaultScrollBehavior(RmlScrollBehavior.Auto, speed));
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.ScrollTo(float.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.ScrollTo(0, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.ScrollTo(0, 0, (RmlScrollBehavior)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.ScrollIntoView((RmlScrollAlignment)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.ScrollIntoView(horizontal: (RmlScrollAlignment)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.ScrollIntoView(behavior: (RmlScrollBehavior)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => inner.ScrollIntoView(parentage: (RmlScrollParentage)99));
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => inner.ScrollTo(0, 0));
        Assert.Throws<ObjectDisposedException>(() => inner.ScrollIntoView());
        Assert.Throws<ObjectDisposedException>(() => document.Unfocus());
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.SetDefaultScrollBehavior(RmlScrollBehavior.Instant));
    }

    [Fact]
    public void UnfocusRestoresPreviousDocumentAndChecksOwnership()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("focus-history", 100, 100);
        using var other = ui.CreateContext("focus-other", 100, 100);
        using var first = context.LoadDocumentFromMemory("<rml><body><input id='first'/></body></rml>").Show();
        using var second = context.LoadDocumentFromMemory("<rml><body><input id='second'/></body></rml>").Show();
        using var foreign = other.LoadDocumentFromMemory("<rml><body/></rml>");
        context.Update();
        first["first"].Focus();
        second["second"].Focus();
        Assert.Equal("second", context.FocusElement?.ElementId);
        Assert.Same(second, second.Unfocus());
        Assert.Equal("first", context.FocusElement?.ElementId);
        Assert.True(second.IsVisible);
        Assert.Same(context, context.UnfocusDocument(first));
        Assert.Throws<ArgumentNullException>(() => context.UnfocusDocument(null!));
        Assert.Throws<ArgumentException>(() => context.UnfocusDocument(foreign));
        second.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.UnfocusDocument(second));
    }

    private sealed class Clock : IRmlSystemInterface
    {
        public double Time { get; set; }
        public double? GetElapsedTime() => Time;
    }
}
