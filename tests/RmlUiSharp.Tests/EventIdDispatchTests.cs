namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventIdDispatchTests
{
    [Fact]
    public void DispatchesTypedParametersByRegisteredIdAndRejectsUnregisteredIds()
    {
        using var ui = RmlUi.Create();
        var eventId = ui.RegisterEventType("selection", interruptible: true, bubbles: false);
        using var context = ui.CreateContext("event-id", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><button id='target'/></body></rml>").Show();
        var target = document["target"];
        var received = new List<RmlEvent>();
        var bubbled = new List<RmlEvent>();
        using var atTarget = target.Subscribe("selection", received.Add);
        using var bubble = context.Subscribe("selection", bubbled.Add);
        var values = new Dictionary<string, object?> { ["count"] = 42, ["value"] = "飛行" };

        Assert.Equal("type", Assert.Throws<ArgumentNullException>(() => target.DispatchEvent(default!, null)).ParamName);
        Assert.Throws<RmlException>(() => target.DispatchEvent(0, values));
        Assert.Throws<RmlException>(() => target.DispatchEvent(eventId + 1, values));
        Assert.Throws<RmlException>(() => target.DispatchEvent(eventId + 65536, values));
        Assert.Empty(received);

        Assert.True(target.DispatchEvent(eventId, values));
        var delivered = Assert.Single(received);
        Assert.Equal(eventId, delivered.Id);
        Assert.Equal("selection", delivered.Type);
        Assert.True(delivered.IsInterruptible);
        Assert.Equal("飛行", delivered.Value);
        Assert.Equal(42, delivered.Parameters["count"]);
        Assert.Empty(bubbled);

        using var cancel = target.Intercept("selection", _ => RmlEventPropagation.StopImmediate);
        Assert.False(target.DispatchEvent(delivered.Id, values));
    }

    [Fact]
    public void ListensByRegisteredIdAndSharesExistingPropagationAndDisposal()
    {
        using var ui = RmlUi.Create();
        int customId = ui.RegisterEventType("selection-by-id", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("named-event", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><button id='target'/></body></rml>").Show();
        var target = document["target"];
        var names = new List<string>();
        var dispatchOrder = new List<string>();
        int clickId;
        {
            var clicks = new List<RmlEvent>();
            using var click = target.Subscribe("click", clicks.Add);
            target.Click();
            clickId = Assert.Single(clicks).Id;
        }

        Assert.Equal("click", ui.GetRegisteredEventName(clickId));
        Assert.Equal("selection-by-id", ui.GetRegisteredEventName(customId));
        Assert.Throws<RmlException>(() => context.Subscribe(customId + 65536, _ => { }));
        Assert.Throws<RmlException>(() => target.Intercept(0, _ => RmlEventPropagation.Continue));
        Assert.Equal("type", Assert.Throws<ArgumentNullException>(() => target.Subscribe(default!, e => names.Add(e.Type))).ParamName);

        using var builtIn = target.Subscribe(clickId, e => names.Add(e.Type));
        using var capture = context.InterceptWithEndpoints(customId, (e, endpoints) =>
        {
            Assert.Equal(customId, e.Id);
            Assert.True(endpoints.Target.Matches(target));
            Assert.True(endpoints.CurrentTarget.IsContextRoot);
            dispatchOrder.Add("capture");
            return RmlEventPropagation.Continue;
        }, capture: true);
        using var deferred = target.SubscribeWithElements(customId, (e, endpoints) =>
        {
            Assert.Equal(customId, e.Id);
            Assert.Equal("target", endpoints.Target.Element?.ElementId);
            dispatchOrder.Add("target");
        });
        target.Click();
        Assert.Equal(["click"], names);
        Assert.True(target.DispatchEvent(customId, new Dictionary<string, object?>()));
        Assert.Equal(["capture", "target"], dispatchOrder);

        capture.Dispose();
        deferred.Dispose();
        using var cancel = target.Intercept(customId, _ => RmlEventPropagation.StopImmediate);
        Assert.False(target.DispatchEvent(customId, new Dictionary<string, object?>()));
        Assert.Equal(["capture", "target"], dispatchOrder);
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.Subscribe(customId, _ => { }));
    }
}
