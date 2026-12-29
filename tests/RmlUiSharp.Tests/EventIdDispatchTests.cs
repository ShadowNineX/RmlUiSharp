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
}
