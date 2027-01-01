using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventDispatchTests
{
    private const string Markup = "<rml><body><div id='parent'><button id='launch'/></div></body></rml>";

    [Fact]
    public void DispatchSnapshotsTypedValuesAtEachPhaseAndDefersDomWork()
    {
        using var ui = RmlUi.Create();
        var id = ui.RegisterEventType("selection", true, true);
        using var context = ui.CreateContext("app", 400, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        var parent = document["parent"];
        var received = new List<RmlEvent>();
        using var first = context.Subscribe("selection", received.Add, capture: true);
        using var second = parent.Subscribe("selection", received.Add, capture: true);
        using var third = target.Subscribe("selection", e =>
        {
            received.Add(e);
            target.SetClass("handled");
        });
        using var fourth = parent.Subscribe("selection", received.Add);
        using var fifth = context.Subscribe("selection", received.Add);
        Dictionary<string, object?> data = new()
        {
            ["value"] = "飛行", ["empty"] = "", ["flag"] = true, ["nothing"] = null,
            ["byte"] = byte.MaxValue, ["char"] = (sbyte)-2,
            ["count"] = -8, ["large"] = long.MinValue, ["uint"] = uint.MaxValue, ["ulong"] = ulong.MaxValue,
            ["float"] = 1.25f, ["double"] = 3.125, ["position"] = new Vector2(5, 6),
            ["direction"] = new Vector3(1, 2, 3), ["color"] = new Vector4(1, 2, 3, 4)
        };
        Assert.True(target.DispatchEvent("selection", data));
        Assert.True(target.HasClass("handled"));
        Assert.Equal([RmlEventPhase.Capture, RmlEventPhase.Capture, RmlEventPhase.Target,
            RmlEventPhase.Bubble, RmlEventPhase.Bubble], received.Select(e => e.Phase));
        Assert.Equal("parent", received[1].CurrentTargetId);
        Assert.Equal("launch", received[2].CurrentTargetId);
        Assert.All(received, e =>
        {
            Assert.Equal(id, e.Id);
            Assert.Equal("launch", e.TargetId);
            Assert.Equal("飛行", e.Value);
            Assert.True(e.IsInterruptible);
            Assert.True(e.IsPropagating);
            Assert.True(e.IsImmediatePropagating);
            foreach (var pair in data) Assert.Equal(pair.Value, e.Parameters[pair.Key]);
        });
        data.Clear();
        document.Dispose();
        Assert.Equal(-8, received[0].Parameters["count"]);
    }

    [Fact]
    public void RemovingANamedContextCaptureListenerDuringDeliveryKeepsBubbleAndNestedDeliveries()
    {
        using var ui = RmlUi.Create();
        const string eventType = "selection";
        ui.RegisterEventType(eventType, interruptible: true, bubbles: true);
        using var context = ui.CreateContext("named-context-listeners", 400, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        var delivered = new List<(RmlEventPhase Phase, string Value)>();
        IDisposable? capture = null;
        using var captureSubscription = context.Subscribe(eventType, Observe, capture: true);
        capture = captureSubscription;
        using var bubble = context.Subscribe(eventType, Observe);

        Assert.True(target.DispatchEvent(eventType, "outer"));
        Assert.Equal([
            (RmlEventPhase.Capture, "outer"),
            (RmlEventPhase.Bubble, "outer"),
            (RmlEventPhase.Bubble, "nested")
        ], delivered);

        captureSubscription.Dispose();
        delivered.Clear();
        Assert.True(target.DispatchEvent(eventType, "later"));
        Assert.Equal((RmlEventPhase.Bubble, "later"), Assert.Single(delivered));
        context.Dispose();
        bubble.Dispose();

        void Observe(RmlEvent value)
        {
            delivered.Add((value.Phase, value.Value));
            if (value.Phase != RmlEventPhase.Capture || value.Value != "outer")
                return;
            capture!.Dispose();
            Assert.True(target.DispatchEvent(eventType, "nested"));
        }
    }

    [Theory]
    [InlineData(RmlEventPropagation.Stop, true, false, 1)]
    [InlineData(RmlEventPropagation.StopImmediate, true, false, 0)]
    [InlineData(RmlEventPropagation.StopImmediate, false, true, 2)]
    [InlineData(RmlEventPropagation.Continue, true, true, 2)]
    public void NativeCancellationHonorsInterruptibilityAndCurrentLevel(RmlEventPropagation action,
        bool interruptible, bool continued, int calls)
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("attempt", interruptible, true);
        using var context = ui.CreateContext("app", 400, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var received = new List<RmlEvent>();
        var target = document["launch"];
        using var filter = context.Intercept("attempt", _ => action, capture: true);
        using var sibling = context.Subscribe("attempt", received.Add, capture: true);
        using var listener = target.Subscribe("attempt", received.Add);
        Assert.Equal(continued, target.DispatchEvent("attempt"));
        Assert.Equal(calls, received.Count);
        if (!continued && calls != 0) Assert.False(received[0].IsPropagating);
        filter.Dispose();
        received.Clear();
        Assert.True(target.DispatchEvent("attempt"));
        Assert.Equal(2, received.Count);
    }

    [Fact]
    public void InvalidCallbacksAndParameterTypesAreReportedToTheCaller()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("test", true, true);
        using var context = ui.CreateContext("app", 400, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        using (target.Intercept("test", _ => (RmlEventPropagation)42))
            Assert.Throws<InvalidOperationException>(() => target.DispatchEvent("test"));
        using (target.Intercept("test", _ =>
        {
            target.SetClass("invalid");
            return RmlEventPropagation.Continue;
        }))
            Assert.Throws<InvalidOperationException>(() => target.DispatchEvent("test"));
        Assert.False(target.HasClass("invalid"));
        Assert.Throws<NotSupportedException>(() => target.DispatchEvent("test", new Dictionary<string, object?> { ["time"] = DateTime.UnixEpoch }));
        Assert.Throws<ArgumentException>(() => target.DispatchEvent("test", new Dictionary<string, object?> { ["key"] = "a\0b" }));
        Assert.Throws<ArgumentNullException>(() => target.DispatchEvent("test", (IReadOnlyDictionary<string, object?>)null!));
        Assert.True(target.DispatchEvent("test", new Dictionary<string, object?>()));
        Assert.True(target.DispatchEvent("test", null));
        Assert.Throws<ArgumentNullException>(() => context.Intercept("test", null!));
        using var filter = target.Intercept("test", _ => RmlEventPropagation.Stop);
        Assert.False(target.DispatchEvent("test"));
        context.Dispose();
        filter.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.Subscribe("test", _ => { }));
    }

    private sealed class Controller
    {
        public RmlEvent? Last { get; private set; }

        [RmlOn("mousedown", "#parent", Capture = true)]
        public void Press(RmlEvent e) => Last = e;
    }

    [Fact]
    public void AttributedCaptureGetsNativeMouseParameters()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 400, 200);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><div id="parent"><div id="launch" style="display:block;width:60px;height:60px"/></div></body></rml>
            """).Show();
        var controller = new Controller();
        using var subscription = document.BindEvents(controller);
        context.Update();
        context.MouseMove(18, 19);
        context.MouseDown();
        var e = Assert.IsType<RmlEvent>(controller.Last);
        Assert.Equal("launch", e.TargetId);
        Assert.Equal(RmlEventPhase.Capture, e.Phase);
        Assert.Equal("parent", e.CurrentTargetId);
        Assert.Equal(new Vector2(18, 19), e.UnprojectedMousePosition);
        Assert.Equal(0, e.Parameters["button"]);
    }
}
