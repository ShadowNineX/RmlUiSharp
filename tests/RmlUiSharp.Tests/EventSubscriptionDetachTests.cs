namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventSubscriptionDetachTests
{
    [Fact]
    public void ExplicitDisposalNotifiesOnceAndPreventsNativeReentry()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("subscription-disposal", 200, 150);
        var delivered = 0;
        var detachments = 0;
        using var subscription = context.Subscribe("observe", _ => delivered++, capture: false, onDetach: () =>
        {
            detachments++;
            Assert.Throws<InvalidOperationException>(() => _ = ui.Version);
        });

        context.DispatchEvent("observe");
        Assert.Equal(1, delivered);
        Assert.Equal(0, detachments);
        subscription.Dispose();
        subscription.Dispose();
        context.DispatchEvent("observe");
        Assert.Equal(1, delivered);
        Assert.Equal(1, detachments);
    }

    [Fact]
    public void ReplacingAnElementAndClosingItsContextNotifyTheirOwnSubscriptions()
    {
        using var ui = RmlUi.Create();
        var eventId = ui.RegisterEventType("observe", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("subscription-replacement", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='host'><span id='child'/></div></body></rml>");
        var oldChildDetachments = 0;
        var newChildDetachments = 0;
        var rootDetachments = 0;
        using var root = context.Subscribe(eventId, _ => { }, capture: false, onDetach: () => rootDetachments++);
        using var oldChild = document["child"].Subscribe(eventId, _ => { }, capture: false, onDetach: () => oldChildDetachments++);

        document["host"].SetInnerRml("<span id='child'/>");
        Assert.Equal(1, oldChildDetachments);
        Assert.Equal(0, rootDetachments);
        oldChild.Dispose();

        using var newChild = document["child"].Subscribe("observe", _ => { }, capture: false, onDetach: () => newChildDetachments++);
        context.Dispose();
        root.Dispose();
        newChild.Dispose();
        Assert.Equal(1, oldChildDetachments);
        Assert.Equal(1, newChildDetachments);
        Assert.Equal(1, rootDetachments);
    }

    [Fact]
    public void ADetachExceptionPropagatesWithoutLeavingTheSubscriptionRegistered()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("subscription-failure", 200, 150);
        var failure = new IOException("detach failed");
        var detachments = 0;
        using var subscription = context.Subscribe("observe", _ => Assert.Fail("listener remained registered"),
            capture: false, onDetach: () =>
            {
                detachments++;
                throw failure;
            });

        Assert.Same(failure, Assert.Throws<IOException>(subscription.Dispose));
        subscription.Dispose();
        context.DispatchEvent("observe");
        Assert.Equal(1, detachments);
    }
}
