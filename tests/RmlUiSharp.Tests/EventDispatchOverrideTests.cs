namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventDispatchOverrideTests
{
    [Fact]
    public void PropagationOverridesApplyToOneDispatchWhileCaptureStillRuns()
    {
        using var ui = RmlUi.Create();
        var eventId = ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("overrides", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><button id='target'/></body></rml>").Show();
        var target = document["target"];
        var received = new List<RmlEvent>();
        using var capture = context.Subscribe("selection", received.Add, capture: true);
        using var stop = context.Intercept("selection", _ => RmlEventPropagation.StopImmediate, capture: true);
        using var atTarget = target.Subscribe("selection", e =>
        {
            target.SetClass("handled");
            received.Add(e);
        });
        using var bubble = context.Subscribe("selection", received.Add);
        var values = new Dictionary<string, object?> { ["count"] = 42 };

        Assert.True(target.DispatchEvent("selection", values, interruptible: false, bubbles: false));
        Assert.True(target.HasClass("handled"));
        Assert.Equal([RmlEventPhase.Capture, RmlEventPhase.Target], received.Select(e => e.Phase));
        Assert.All(received, e =>
        {
            Assert.Equal(eventId, e.Id);
            Assert.False(e.IsInterruptible);
            Assert.Equal(42, e.Parameters["count"]);
        });

        received.Clear();
        Assert.True(target.DispatchEvent("selection", values, interruptible: false));
        Assert.Equal([RmlEventPhase.Capture, RmlEventPhase.Target, RmlEventPhase.Bubble], received.Select(e => e.Phase));

        received.Clear();
        Assert.False(target.DispatchEvent("selection", values));
        var regular = Assert.Single(received);
        Assert.True(regular.IsInterruptible);
        Assert.Equal(RmlEventPhase.Capture, regular.Phase);

        stop.Dispose();
        received.Clear();
        Assert.True(target.DispatchEvent("selection", values));
        Assert.Equal([RmlEventPhase.Capture, RmlEventPhase.Target, RmlEventPhase.Bubble], received.Select(e => e.Phase));
    }

    [Fact]
    public void OverriddenClickKeepsTheNativeCheckboxDefaultAction()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("click", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><input id='toggle' type='checkbox'/></body></rml>").Show();
        var checkbox = document["toggle"];
        using var capture = context.Intercept("click", _ => RmlEventPropagation.StopImmediate, capture: true);
        var changed = new List<RmlEvent>();
        using var change = checkbox.Subscribe("change", changed.Add);
        var values = new Dictionary<string, object?>();

        Assert.False(checkbox.DispatchEvent("click", values));
        Assert.False(checkbox.HasAttribute("checked"));
        Assert.Empty(changed);

        Assert.True(checkbox.DispatchEvent("click", values, interruptible: false, bubbles: false));
        Assert.True(checkbox.HasAttribute("checked"));
        Assert.True(Assert.IsType<bool>(Assert.Single(changed).Parameters["checked"]));
    }
}
