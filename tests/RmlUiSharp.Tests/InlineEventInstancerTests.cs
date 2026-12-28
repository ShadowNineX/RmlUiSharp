namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class InlineEventInstancerTests
{
    private const string ButtonMarkup = "<rml><body><button id='launch'/></body></rml>";

    [Fact]
    public void InlineCaptureCanStopNativePropagation()
    {
        using var ui = RmlUi.Create();
        var received = new List<RmlEvent>();
        var factoryContexts = new List<RmlInlineEventListenerContext>();
        ui.RegisterEventListenerInstancer(args =>
        {
            factoryContexts.Add(args);
            return args.Value == "filter" ? new Listener(eventData =>
            {
                received.Add(eventData);
                return RmlEventPropagation.StopImmediate;
            }) : null;
        });
        var eventId = ui.RegisterEventType("attempt", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent" onattemptcapture="filter"><button id="launch" onattempt="ignore"/></div></body></rml>
            """).Show();
        var target = document["launch"];
        int targetCalls = 0;
        using var observer = target.Subscribe("attempt", _ => targetCalls++);

        Assert.False(target.DispatchEvent("attempt", new Dictionary<string, object?> { ["count"] = 42 }));

        Assert.Contains(new RmlInlineEventListenerContext("filter", "div", "parent"), factoryContexts);
        Assert.Contains(new RmlInlineEventListenerContext("ignore", "button", "launch"), factoryContexts);
        var snapshot = Assert.Single(received);
        Assert.Equal(eventId, snapshot.Id);
        Assert.Equal("launch", snapshot.TargetId);
        Assert.Equal("parent", snapshot.CurrentTargetId);
        Assert.Equal(RmlEventPhase.Capture, snapshot.Phase);
        Assert.Equal(42, snapshot.Parameters["count"]);
        Assert.Equal(0, targetCalls);
    }

    [Fact]
    public void ReplacementRemovalAndDocumentDestructionDetachExactlyOnce()
    {
        using var ui = RmlUi.Create();
        var trace = new List<string>();
        ui.RegisterEventListenerInstancer(args => new Listener(_ =>
        {
            trace.Add(args.Value + " click");
            return RmlEventPropagation.Continue;
        }, () => trace.Add(args.Value + " attach"), () => trace.Add(args.Value + " detach")));
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(ButtonMarkup).Show();
        var target = document["launch"];

        target.SetAttribute("onclick", "first").Click();
        target.SetAttribute("onclick", "second").Click();
        target.RemoveAttribute("onclick").Click();
        target.SetAttribute("onclick", "third");
        document.Dispose();
        context.Update();

        Assert.Equal(["first attach", "first click", "first detach", "second attach", "second click",
            "second detach", "third attach", "third detach"], trace);
    }

    [Fact]
    public void ShutdownDetachesTheInlineListenerAndClearsRegistration()
    {
        int detached = 0;
        using (var ui = RmlUi.Create())
        {
            ui.RegisterEventListenerInstancer(args => new Listener(_ => RmlEventPropagation.Continue, detach: () => detached++));
            using var context = ui.CreateContext("app", 240, 160);
            using var document = context.LoadDocumentFromMemory(ButtonMarkup).Show();
            document["launch"].SetAttribute("onclick", "shutdown");
            ui.Dispose();
        }
        Assert.Equal(1, detached);

        using var next = RmlUi.Create();
        Assert.Same(next, next.RegisterEventListenerInstancer(_ => null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacingInlineTextWithATypedAttributeDetachesTheListener(bool bulk)
    {
        using var ui = RmlUi.Create();
        int clicks = 0;
        int detached = 0;
        ui.RegisterEventListenerInstancer(args => new Listener(_ =>
        {
            clicks++;
            return RmlEventPropagation.Continue;
        }, detach: () => detached++));
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(ButtonMarkup).Show();
        var target = document["launch"].SetAttribute("onclick", "launch");
        target.Click();

        if (bulk) target.SetAttributes(new Dictionary<string, object?> { ["onclick"] = false, ["count"] = 4 });
        else target.SetAttribute("onclick", false);
        target.Click();

        Assert.Equal(1, clicks);
        Assert.Equal(1, detached);
        Assert.False(Assert.IsType<bool>(target.GetAttributes()["onclick"]));
        if (bulk) Assert.Equal(4, target.GetAttribute("count", 0));

        target.SetAttribute("onclick", "launch").Click();
        Assert.Equal(2, clicks);
    }

    [Fact]
    public void TypedReplacementRejectsDetachReentryWithoutRetainingTheListener()
    {
        using var ui = RmlUi.Create();
        int clicks = 0;
        ui.RegisterEventListenerInstancer(args => new Listener(_ =>
        {
            clicks++;
            return RmlEventPropagation.Continue;
        }, detach: () => _ = ui.Version));
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(ButtonMarkup).Show();
        var target = document["launch"].SetAttribute("onclick", "launch");

        var error = Assert.Throws<InvalidOperationException>(() => target.SetAttribute("onclick", false));
        Assert.Contains("Do not re-enter", error.Message, StringComparison.Ordinal);
        Assert.False(Assert.IsType<bool>(target.GetAttributes()["onclick"]));
        target.Click();
        Assert.Equal(0, clicks);
    }

    [Fact]
    public void FactoryExceptionLeavesTheSessionUsable()
    {
        using var ui = RmlUi.Create();
        var failure = new InvalidOperationException("inline factory failed");
        ui.RegisterEventListenerInstancer(args => args.Value == "fail" ? throw failure : null);
        using var context = ui.CreateContext("app", 240, 160);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => context.LoadDocumentFromMemory(
            "<rml><body><button onclick='fail'/></body></rml>")));

        using var document = context.LoadDocumentFromMemory(ButtonMarkup).Show();
        document["launch"].Click();
    }

    [Fact]
    public void DispatchAndDetachExceptionsSurfaceWithoutRetainingTheListener()
    {
        using var ui = RmlUi.Create();
        var dispatchFailure = new InvalidOperationException("inline command failed");
        var detachFailure = new InvalidOperationException("inline cleanup failed");
        int calls = 0;
        ui.RegisterEventListenerInstancer(args => new Listener(_ =>
        {
            calls++;
            throw dispatchFailure;
        }, detach: () => throw detachFailure));
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(ButtonMarkup).Show();
        var target = document["launch"].SetAttribute("onclick", "test");

        Assert.Same(dispatchFailure, Assert.Throws<InvalidOperationException>(() => target.Click()));
        Assert.Same(detachFailure, Assert.Throws<InvalidOperationException>(() => target.RemoveAttribute("onclick")));
        target.Click();

        Assert.Equal(1, calls);
    }

    [Fact]
    public void AttachCallbackCannotReenterTheSessionAndStillDetaches()
    {
        using var ui = RmlUi.Create();
        int detached = 0;
        ui.RegisterEventListenerInstancer(args => new Listener(_ => RmlEventPropagation.Continue,
            () => _ = ui.Version, () => detached++));
        using var context = ui.CreateContext("app", 240, 160);
        using var document = context.LoadDocumentFromMemory(ButtonMarkup).Show();
        var target = document["launch"];

        var error = Assert.Throws<InvalidOperationException>(() => target.SetAttribute("onclick", "reenter"));
        Assert.Contains("Do not re-enter", error.Message, StringComparison.Ordinal);
        target.RemoveAttribute("onclick");

        Assert.Equal(1, detached);
    }

    [Fact]
    public void OnlyOneInlineEventFactoryCanBeRegistered()
    {
        using var ui = RmlUi.Create();
        Assert.Throws<ArgumentNullException>(() => ui.RegisterEventListenerInstancer(null!));
        Assert.Same(ui, ui.RegisterEventListenerInstancer(_ => null));
        Assert.Throws<InvalidOperationException>(() => ui.RegisterEventListenerInstancer(_ => null));
    }

    private sealed class Listener(Func<RmlEvent, RmlEventPropagation> process, Action? attach = null, Action? detach = null)
        : IRmlInlineEventListener
    {
        public void OnAttach() => attach?.Invoke();
        public RmlEventPropagation ProcessEvent(RmlEvent eventData) => process(eventData);
        public void OnDetach() => detach?.Invoke();
    }
}
