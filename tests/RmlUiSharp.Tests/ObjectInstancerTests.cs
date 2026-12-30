using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ObjectInstancerTests
{
    private const string Markup = "<rml><body><button id='launch'/></body></rml>";

    [Fact]
    public void ContextFactoryObservesCreationAndReleaseWhileDeclineKeepsNativeContext()
    {
        using var ui = RmlUi.Create();
        var seen = new List<string>();
        var released = new List<string>();
        ui.RegisterContextInstancer(info =>
        {
            seen.Add(info.Name);
            return info.Name == "plain" ? null : () => released.Add(info.Name);
        });
        using var first = ui.CreateContext("tracked", 200, 150);
        using var second = ui.CreateContext("plain", 120, 110);
        using var third = ui.CreateContext("shutdown", 180, 90);
        using var document = second.LoadDocumentFromMemory(Markup).Show();
        Assert.Equal("launch", document["launch"].ElementId);
        Assert.Equal(["tracked", "plain", "shutdown"], seen);
        first.Dispose();
        second.Dispose();
        Assert.Equal(["tracked"], released);
        ui.Dispose();
        Assert.Equal(["tracked", "shutdown"], released);
    }

    [Fact]
    public void FailedContextFactoryLeavesNameAvailableAndReleaseFailureStillInvalidatesContext()
    {
        using var ui = RmlUi.Create();
        var creationError = new InvalidOperationException("failed context factory");
        var releaseError = new InvalidOperationException("failed context release");
        int calls = 0;
        ui.RegisterContextInstancer(_ => ++calls == 1 ? throw creationError : () => throw releaseError);

        Assert.Same(creationError, Assert.Throws<InvalidOperationException>(() => ui.CreateContext("retry", 200, 150)));
        Assert.Null(ui.GetContext("retry"));
        using var context = ui.CreateContext("retry", 200, 150);
        Assert.Same(releaseError, Assert.Throws<InvalidOperationException>(context.Dispose));
        Assert.True(context.IsDisposed);
        Assert.Null(ui.GetContext("retry"));
    }

    [Fact]
    public void ReplacingTheContextFactoryPreservesExistingReleaseActions()
    {
        using var ui = RmlUi.Create();
        var trace = new List<string>();
        ui.RegisterContextInstancer(info =>
        {
            trace.Add("original create " + info.Name);
            return () =>
            {
                var error = Assert.Throws<InvalidOperationException>(() => ui.ReplaceContextInstancer(_ => null));
                Assert.Contains("Do not re-enter", error.Message, StringComparison.Ordinal);
                trace.Add("original release " + info.Name);
            };
        });
        using var existing = ui.CreateContext("existing", 160, 100);

        Assert.Same(ui, ui.ReplaceContextInstancer(info =>
        {
            trace.Add("replacement create " + info.Name);
            return () => trace.Add("replacement release " + info.Name);
        }));
        Assert.Equal(["original create existing"], trace);

        using var fresh = ui.CreateContext("fresh", 200, 150);
        Assert.Equal((160, 100), existing.Dimensions);
        Assert.Equal((200, 150), fresh.Dimensions);
        existing.Dispose();
        ui.Dispose();

        Assert.Equal(["original create existing", "replacement create fresh", "original release existing",
            "replacement release fresh"], trace);
    }

    [Fact]
    public void CustomEventFactoryOverridesTypedParametersAndReleasesEvenWhenCanceled()
    {
        using var ui = RmlUi.Create();
        int id = ui.RegisterEventType("launch", interruptible: true, bubbles: true);
        var trace = new List<string>();
        ui.RegisterEventInstancer(info =>
        {
            if (info.Type != "launch") return null;
            Assert.Equal(id, info.Id);
            Assert.Equal("launch", info.TargetId);
            Assert.Equal("button", info.TargetTag);
            Assert.True(info.IsCustom);
            Assert.True(info.IsInterruptible);
            Assert.Equal(3, info.Parameters["count"]);
            trace.Add("factory");
            return new(new Dictionary<string, object?> { ["count"] = 7, ["point"] = new Vector2(1, 2), ["clear"] = null },
                () => trace.Add("release"));
        });
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        using var listener = target.Intercept("launch", e =>
        {
            trace.Add("listener");
            Assert.Equal(RmlEventPhase.Target, e.Phase);
            Assert.Equal(7, e.Parameters["count"]);
            Assert.Equal(new Vector2(1, 2), e.Parameters["point"]);
            Assert.Null(e.Parameters["clear"]);
            Assert.Equal("keep", e.Parameters["other"]);
            return RmlEventPropagation.StopImmediate;
        });

        Assert.False(target.DispatchEvent("launch", new Dictionary<string, object?> { ["count"] = 3, ["clear"] = 42, ["other"] = "keep" }));
        Assert.Equal(["factory", "listener", "release"], trace);
    }

    [Fact]
    public void ReplacingTheEventFactoryChangesFuturePlansAndReleaseActions()
    {
        const string eventType = "factory-replacement";
        using var ui = RmlUi.Create();
        ui.RegisterEventType(eventType, interruptible: true, bubbles: true);
        var trace = new List<string>();
        var seen = new List<object?>();
        ui.RegisterEventInstancer(info =>
        {
            if (info.Type != eventType) return null;
            var error = Assert.Throws<InvalidOperationException>(() => ui.ReplaceEventInstancer(_ => null));
            Assert.Contains("Do not re-enter", error.Message, StringComparison.Ordinal);
            trace.Add("original factory");
            return new(new Dictionary<string, object?> { ["count"] = 7 }, () => trace.Add("original release"));
        });
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        using var listener = target.Intercept(eventType, e =>
        {
            trace.Add("listener");
            seen.Add(e.Parameters["count"]);
            return seen.Count == 1 ? RmlEventPropagation.Continue : RmlEventPropagation.StopImmediate;
        });
        using var replaceAfterRelease = target.Subscribe(eventType, _ =>
        {
            trace.Add("deferred replacement");
            Assert.Same(ui, ui.ReplaceEventInstancer(info =>
            {
                if (info.Type != eventType) return null;
                trace.Add("replacement factory");
                Assert.Equal(3, info.Parameters["count"]);
                return new(new Dictionary<string, object?> { ["count"] = new Vector2(1, 2) }, () =>
                {
                    var error = Assert.Throws<InvalidOperationException>(() => ui.ReplaceEventInstancer(_ => null));
                    Assert.Contains("Do not re-enter", error.Message, StringComparison.Ordinal);
                    trace.Add("replacement release");
                });
            }));
        });
        var parameters = new Dictionary<string, object?> { ["count"] = 3 };

        Assert.True(target.DispatchEvent(eventType, parameters));
        Assert.False(target.DispatchEvent(eventType, parameters));

        Assert.Equal([7, new Vector2(1, 2)], seen);
        Assert.Equal(["original factory", "listener", "original release", "deferred replacement",
            "replacement factory", "listener", "replacement release"], trace);
    }

    [Theory]
    [InlineData("click", "attempt", typeof(InvalidOperationException))]
    [InlineData("custom", "mouse_x", typeof(InvalidOperationException))]
    [InlineData("custom", "unsupported", typeof(NotSupportedException))]
    public void RejectedEventOverridesPreserveOriginalPayloadAndReleaseResources(string kind, string key, Type errorType)
    {
        using var ui = RmlUi.Create();
        if (kind == "custom") ui.RegisterEventType(kind, true, true);
        int released = 0;
        ui.RegisterEventInstancer(info => info.Type == kind ? new(new Dictionary<string, object?>
        {
            ["original"] = "changed",
            [key] = key == "unsupported" ? new object() : 12
        }, () => released++) : null);
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        RmlEvent? observed = null;
        using var listener = target.Intercept(kind, e =>
        {
            observed = e;
            return RmlEventPropagation.Continue;
        });

        Assert.Throws(errorType, () =>
        {
            target.DispatchEvent(kind, new Dictionary<string, object?> { ["original"] = "unchanged" });
        });
        Assert.NotNull(observed);
        Assert.Equal("unchanged", observed.Value.Parameters["original"]);
        Assert.False(observed.Value.Parameters.ContainsKey(key));
        Assert.Equal(1, released);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EventFactoryCannotReenterTheSessionAndNativeDispatchStillCompletes(bool typed)
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("launch", true, true);
        bool attemptReentry = true;
        ui.RegisterEventInstancer(info =>
        {
            if (info.Type == "launch" && attemptReentry) _ = ui.Version;
            return null;
        });
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        var received = new List<string>();
        var deferred = new List<string>();
        using var listener = target.Intercept("launch", e =>
        {
            received.Add(e.TargetId);
            return RmlEventPropagation.Continue;
        });
        using var subscription = target.Subscribe("launch", e => deferred.Add(e.TargetId));

        bool Dispatch() => typed ? target.DispatchEvent("launch", new Dictionary<string, object?> { ["count"] = 1 })
            : target.DispatchEvent("launch");
        var error = Assert.Throws<InvalidOperationException>(() => Dispatch());
        Assert.Contains("Do not re-enter", error.Message, StringComparison.Ordinal);
        Assert.Equal(["launch"], received);
        ui.DispatchEvents();
        Assert.Empty(deferred);
        attemptReentry = false;
        Assert.True(Dispatch());
        Assert.Equal(["launch", "launch"], received);
        Assert.Equal(["launch"], deferred);
    }

    [Theory]
    [InlineData("click")]
    [InlineData("keydown")]
    public void ClickAndKeyInputDiscardDeferredSnapshotsFromTheFailedNativeCall(string type)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"].Focus();
        var failure = new InvalidOperationException("failed native event factory");
        ui.RegisterEventInstancer(info => info.Type == type ? throw failure : null);
        int intercepted = 0;
        int deferred = 0;
        using var listener = context.Intercept(type, _ => { intercepted++; return RmlEventPropagation.Continue; }, capture: true);
        using var subscription = context.Subscribe(type, _ => deferred++, capture: true);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
        {
            if (type == "click") target.Click();
            else context.KeyDown(RmlKey.A);
        }));
        Assert.Equal(1, intercepted);
        context.Update();
        Assert.Equal(0, deferred);
    }

    [Fact]
    public void FailedReentrantDispatchPreservesEarlierDeferredSnapshotsAndTheirOrder()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("outer", true, true);
        ui.RegisterEventType("prior", true, true);
        ui.RegisterEventType("failed", true, true);
        var failure = new InvalidOperationException("failed nested factory");
        ui.RegisterEventInstancer(info => info.Type == "failed" ? throw failure : null);
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        var trace = new List<string>();
        using var first = target.Subscribe("outer", _ =>
        {
            trace.Add("first");
            target.DispatchEvent("prior");
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => target.DispatchEvent("failed")));
        });
        using var second = target.Subscribe("outer", _ => trace.Add("second"));
        using var prior = target.Subscribe("prior", _ => trace.Add("prior"));
        using var failed = target.Subscribe("failed", _ => trace.Add("failed"));

        Assert.True(target.DispatchEvent("outer"));
        Assert.Equal(["first", "second", "prior"], trace);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EventReleaseFailureDiscardsDeferredSnapshotsAndPreservesTheFirstError(bool interceptorFails)
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("launch", true, true);
        var firstError = new InvalidOperationException("failed event interception");
        var releaseError = new InvalidOperationException("failed event release");
        int releases = 0;
        ui.RegisterEventInstancer(info => info.Type == "launch" ? new(Release: () =>
        {
            if (++releases == 1) throw releaseError;
        }) : null);
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var target = document["launch"];
        var intercepted = new List<string>();
        var delivered = new List<string>();
        using var interceptor = target.Intercept("launch", e =>
        {
            intercepted.Add(e.Value);
            if (interceptorFails && e.Value == "failed") throw firstError;
            return RmlEventPropagation.Continue;
        });
        using var subscription = target.Subscribe("launch", e => delivered.Add(e.Value));

        var observed = Assert.Throws<InvalidOperationException>(() => target.DispatchEvent("launch", "failed"));
        Assert.Same(interceptorFails ? firstError : releaseError, observed);
        Assert.Equal(["failed"], intercepted);
        Assert.Empty(delivered);

        Assert.True(target.DispatchEvent("launch", "successful"));
        Assert.Equal(["failed", "successful"], intercepted);
        Assert.Equal(["successful"], delivered);
        Assert.Equal(2, releases);
    }

    [Fact]
    public void ContextAndEventInstancersRejectDuplicateFactories()
    {
        using var ui = RmlUi.Create();
        Assert.Throws<InvalidOperationException>(() => ui.ReplaceContextInstancer(_ => null));
        Assert.Throws<InvalidOperationException>(() => ui.ReplaceEventInstancer(_ => null));
        ui.RegisterContextInstancer(_ => null).RegisterEventInstancer(_ => null);
        Assert.Throws<InvalidOperationException>(() => ui.RegisterContextInstancer(_ => null));
        Assert.Throws<InvalidOperationException>(() => ui.RegisterEventInstancer(_ => null));
        Assert.Throws<ArgumentNullException>(() => ui.ReplaceContextInstancer(null!));
        Assert.Throws<ArgumentNullException>(() => ui.ReplaceEventInstancer(null!));
    }
}
