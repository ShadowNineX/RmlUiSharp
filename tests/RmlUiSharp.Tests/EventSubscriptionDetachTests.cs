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
    public void DetachingASiblingDuringDeferredDeliverySkipsItsQueuedEvent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("subscription-queued-sibling", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><span id='target'/></body></rml>");
        var target = document["target"];
        var eventId = ui.RegisterEventType("observe", interruptible: true, bubbles: true);
        var siblingDeliveries = 0;
        var siblingDetachments = 0;
        var disposeSibling = false;
        using var sibling = context.Subscribe(eventId, _ => siblingDeliveries++, capture: false,
            onDetach: () => siblingDetachments++);
        using var first = target.Subscribe(eventId, _ =>
        {
            if (disposeSibling) sibling.Dispose();
        });

        target.DispatchEvent("observe");
        Assert.Equal(1, siblingDeliveries);
        Assert.Equal(0, siblingDetachments);

        disposeSibling = true;
        target.DispatchEvent("observe");
        sibling.Dispose();
        Assert.Equal(1, siblingDeliveries);
        Assert.Equal(1, siblingDetachments);
    }

    [Fact]
    public void ShutdownDetachesRemainingSubscriptionsAfterACallbackThrows()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("subscription-shutdown", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><span id='target'/></body></rml>");
        var failure = new IOException("shutdown detach failed");
        var detachments = new List<string>();
        using var root = context.Subscribe("observe", _ => { }, capture: false, onDetach: () => Detach("root"));
        using var child = document["target"].Subscribe("observe", _ => { }, capture: false, onDetach: () => Detach("child"));

        Assert.Same(failure, Assert.Throws<IOException>(ui.Dispose));
        root.Dispose();
        child.Dispose();
        Assert.Equal(2, detachments.Count);
        Assert.Contains("root", detachments);
        Assert.Contains("child", detachments);

        using var next = RmlUi.Create();
        using var nextContext = next.CreateContext("subscription-shutdown", 200, 150);
        Assert.Equal(0, nextContext.DocumentCount);

        void Detach(string target)
        {
            detachments.Add(target);
            if (detachments.Count == 1) throw failure;
        }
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
