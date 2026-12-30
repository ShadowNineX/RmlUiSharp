using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ContextRootDispatchTests
{
    [Fact]
    public void DispatchesTypedParametersToTheContextRootWithoutDocuments()
    {
        const string eventType = "context-selection";
        using var ui = RmlUi.Create();
        var id = ui.RegisterEventType(eventType, interruptible: true, bubbles: true);
        using var context = ui.CreateContext("standalone", 160, 100);
        var root = context.RootElement;
        var trace = new List<string>();
        RmlEvent snapshot = default;
        using var intercept = context.InterceptWithEndpoints(eventType, (e, endpoints) =>
        {
            trace.Add("synchronous");
            Assert.Equal(RmlEventPhase.Target, e.Phase);
            Assert.True(endpoints.Target.IsContextRoot);
            Assert.True(endpoints.CurrentTarget.IsContextRoot);
            Assert.True(endpoints.Target.IsSameElement(endpoints.CurrentTarget));
            Assert.Equal("#root", endpoints.Target.TagName);
            Assert.Throws<InvalidOperationException>(() => context.DispatchEvent(eventType));
            return RmlEventPropagation.Continue;
        });
        using var subscription = context.SubscribeWithElements(eventType, (e, elements) =>
        {
            trace.Add("deferred");
            Assert.Same(root, elements.Target.ContextRoot);
            Assert.Same(root, elements.CurrentTarget.ContextRoot);
            Assert.Null(elements.Target.Element);
            Assert.Equal(0, context.DocumentCount);
            snapshot = e;
        });

        Assert.True(context.DispatchEvent(eventType, new Dictionary<string, object?>
        {
            ["position"] = new Vector2(3, -2),
            ["token"] = ulong.MaxValue
        }));

        Assert.Equal(["synchronous", "deferred"], trace);
        Assert.Equal(id, snapshot.Id);
        Assert.Equal("standalone", snapshot.TargetId);
        Assert.Equal("standalone", snapshot.CurrentTargetId);
        Assert.Equal(new Vector2(3, -2), snapshot.GetParameter("position", Vector2.Zero));
        Assert.Equal(ulong.MaxValue, snapshot.GetParameter("token", 0UL));
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.DispatchEvent(eventType));
    }

    [Fact]
    public void RootDispatchPreservesNativeCancellationAndSkipsDocumentChildren()
    {
        const string eventType = "context-action";
        using var ui = RmlUi.Create();
        var id = ui.RegisterEventType(eventType, interruptible: true, bubbles: true);
        using var context = ui.CreateContext("cancellation", 160, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var intercepted = new List<RmlEvent>();
        var delivered = new List<RmlEvent>();
        int documentCalls = 0;
        using var interceptor = context.Intercept(id, e =>
        {
            intercepted.Add(e);
            return RmlEventPropagation.StopImmediate;
        });
        using var deferred = context.Subscribe(id, delivered.Add);
        using var documentListener = document.Root.Subscribe(id, _ => documentCalls++);
        var parameters = new Dictionary<string, object?> { ["value"] = "plan" };

        Assert.Throws<RmlException>(() => context.DispatchEvent(0, parameters));
        Assert.False(context.DispatchEvent(id, parameters));
        Assert.True(context.DispatchEvent(eventType, parameters, interruptible: false));
        Assert.False(context.DispatchEvent(eventType, "paused"));

        Assert.Equal([true, false, true], intercepted.Select(e => e.IsInterruptible));
        Assert.Equal(["plan", "plan", "paused"], intercepted.Select(e => e.Value));
        Assert.Equal("plan", Assert.Single(delivered).Value);
        Assert.Equal(0, documentCalls);
    }
}
