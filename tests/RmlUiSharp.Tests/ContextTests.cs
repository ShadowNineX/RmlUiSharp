using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ContextTests
{
    [Fact]
    public void MalformedThemeNamesCannotQueryOrDeactivateAReplacementCharacterTheme()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("theme-key-encoding", 100, 50);
        const string genuine = "theme-\ufffd";
        const string malformed = "theme-\ud800";

        Assert.False(context.IsThemeActive(genuine));
        Assert.Throws<EncoderFallbackException>(() => context.SetTheme(malformed));
        Assert.False(context.IsThemeActive(genuine));
        Assert.Same(context, context.SetTheme(genuine));
        Assert.Throws<EncoderFallbackException>(() => context.IsThemeActive(malformed));
        Assert.Throws<EncoderFallbackException>(() => context.SetTheme(malformed, false));
        Assert.True(context.IsThemeActive(genuine));

        context.SetTheme(genuine, false);
        context.Update();
        Assert.False(context.IsThemeActive(genuine));
    }

    [Fact]
    public void UpdateSchedulingKeepsTheEarliestRequestUntilThatContextUpdates()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("update-first", 100, 100);
        using var second = ui.CreateContext("update-second", 100, 100);
        first.Update();
        second.Update();

        Assert.Equal(double.PositiveInfinity, first.NextUpdateDelay);
        Assert.Equal(double.PositiveInfinity, second.NextUpdateDelay);

        first.RequestNextUpdate(0.5).RequestNextUpdate(2);
        second.RequestNextUpdate(0.75);
        Assert.Equal(0.5, first.NextUpdateDelay);
        Assert.Equal(0.75, second.NextUpdateDelay);

        first.RequestNextUpdate(0).RequestNextUpdate(1);
        Assert.Equal(0, first.NextUpdateDelay);

        first.Update();
        Assert.Equal(double.PositiveInfinity, first.NextUpdateDelay);
        Assert.Equal(0.75, second.NextUpdateDelay);
        second.Update();
        Assert.Equal(double.PositiveInfinity, second.NextUpdateDelay);
    }

    [Fact]
    public void ContextExposesDimensionsThemesAndEmptyDocuments()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("context-extra", 320, 240);
        Assert.Equal((320, 240), context.Dimensions);
        context.Resize(640, 480).SetScale(1.5f).SetTheme("dark").EnableMouseCursor(false);
        Assert.Equal((640, 480), context.Dimensions);
        Assert.Equal(1.5f, context.Scale);
        Assert.True(context.IsThemeActive("dark"));
        context.SetTheme("dark", false);
        Assert.False(context.IsThemeActive("dark"));
        Assert.False(context.IsMouseInteracting);
        Assert.False(double.IsNaN(context.NextUpdateDelay));
        context.RequestNextUpdate(0);
        Assert.Equal(0, context.NextUpdateDelay);
        Assert.Throws<ArgumentOutOfRangeException>(() => context.RequestNextUpdate(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.RequestNextUpdate(double.NaN));
        using var document = context.CreateDocument();
        document.Root.Append("div").SetAttribute("id", "created");
        Assert.Equal("div", document["created"].TagName);
        Assert.Throws<RmlException>(() => context.CreateDocument("no-such-instancer"));
        var touch = new RmlTouch[] { new(7, 10, 10) };
        context.TouchStart(touch);
        context.TouchMove(touch);
        context.TouchEnd(touch);
        context.TouchStart(touch);
        context.TouchCancel(touch);
        Assert.Throws<ArgumentOutOfRangeException>(() => context.TouchMove([new(1, float.NaN, 0)]));
    }

    [Fact]
    public void TraversalStaysWithinTheDocumentAndStaleElementsFail()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("traversal", 320, 240);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='parent'><p id='a' class='item'/><p id='b'/></div></body></rml>");
        var parent = document["parent"];
        var a = document["a"];
        var b = document["b"];
        Assert.Equal(2, parent.ChildCount);
        Assert.Equal("a", parent.GetChild(0)?.ElementId);
        Assert.Null(parent.GetChild(-1));
        Assert.Null(parent.GetChild(100));
        Assert.Equal("parent", a.Parent?.ElementId);
        Assert.Equal("b", a.NextSibling?.ElementId);
        Assert.Equal("a", b.PreviousSibling?.ElementId);
        Assert.True(a.Matches("p.item"));
        Assert.Equal("parent", a.Closest("#parent")?.ElementId);
        Assert.Null(a.Closest(".missing"));
        Assert.Null(document.Root.Parent);
        a.SetPseudoClass("checked");
        Assert.True(a.HasPseudoClass("checked"));
        a.SetPseudoClass("checked", false);
        Assert.False(a.HasPseudoClass("checked"));
        Assert.Equal((0f, 0f), a.ScrollOffset);
        a.SetScroll(0, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.SetScroll(float.NaN, 0));
        parent.SetInnerRml("<p id='new'/>");
        Assert.Throws<RmlException>(() => a.Parent);
    }

    private sealed class UpdateCounter : IRmlCustomElement
    {
        public int Updates { get; private set; }
        public Exception? Failure { get; set; }
        public void OnUpdate()
        {
            Updates++;
            if (Failure is { } error) throw error;
        }
    }

    private sealed class FailDebuggerInitialization(Exception failure) : IRmlPlugin
    {
        private bool _failed;

        public void OnElementCreate(RmlPluginElement element)
        {
            if (_failed) return;
            _failed = true;
            throw failure;
        }
    }

    [Fact]
    public void DebuggerInitializationRollsBackWhenAManagedCallbackFails()
    {
        using var ui = RmlUi.Create();
        using var host = ui.CreateContext("debug-host", 640, 480);
        var failure = new InvalidOperationException("debugger initialization callback failed");
        using var plugin = ui.RegisterPlugin(new FailDebuggerInitialization(failure));

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => RmlDebugger.Initialize(host)));
        Assert.Equal(0, host.DocumentCount);
        using var debugger = RmlDebugger.Initialize(host);
        Assert.NotNull(host.GetDocument("rmlui-debug-hook"));
    }

    [Fact]
    public void DebuggerDisposalStaysCommittedWhenAHostUpdateCallbackFails()
    {
        using var ui = RmlUi.Create();
        var counter = new UpdateCounter();
        ui.RegisterElementInstancer("update-counter", _ => counter);
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var document = host.LoadDocumentFromMemory("<rml><body><update-counter/></body></rml>").Show();
        using var debugger = RmlDebugger.Initialize(host);
        counter.Failure = new InvalidOperationException("debugger shutdown callback failed");

        Assert.Same(counter.Failure, Assert.Throws<InvalidOperationException>(debugger.Dispose));
        counter.Failure = null;
        debugger.Dispose();
        Assert.Throws<ObjectDisposedException>(() => debugger.ClearContext());
        using var replacement = RmlDebugger.Initialize(host);
    }

    [Fact]
    public void DebuggerLogSurvivesExternalBeaconClose()
    {
        using var ui = RmlUi.Create();
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var debugger = RmlDebugger.Initialize(host);
        var beacon = Assert.IsType<RmlDocument>(host.GetDocument("rmlui-debug-log-beacon"));
        var log = Assert.IsType<RmlDocument>(host.GetDocument("rmlui-debug-log"));
        beacon.Close();
        host.Update();

        ui.LogMessage(RmlLogType.Warning, "after external beacon close");
        var warning = log["warning_button"];
        warning.Click();
        Assert.Equal("Off", warning.InnerRml);
        Assert.Null(host.GetDocument("rmlui-debug-log-beacon"));
        debugger.Dispose();
        Assert.Equal(0, host.DocumentCount);

        using var replacement = RmlDebugger.Initialize(host);
        Assert.NotNull(host.GetDocument("rmlui-debug-log-beacon"));
    }

    [Fact]
    public void DebuggerDetachesTargetListenersWhenTheHostClosesInfo()
    {
        using var ui = RmlUi.Create();
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var target = ui.CreateContext("debug-target", 640, 480);
        using var document = target.LoadDocumentFromMemory("<rml><body><button id='button'/></body></rml>").Show();
        int clicks = 0;
        var button = document["button"].On("click", _ => clicks++);
        using var debugger = RmlDebugger.Initialize(host);
        debugger.SetContext(target);
        debugger.IsVisible = true;
        host.Update();

        var info = Assert.IsType<RmlDocument>(host.GetDocument("rmlui-debug-info"));
        info.Close();
        host.Update();
        Assert.False(debugger.IsVisible);
        button.Click();
        Assert.Equal(1, clicks);
        target.Update();
        debugger.Dispose();

        using var replacement = RmlDebugger.Initialize(host);
        replacement.SetContext(target);
        // The replacement inspector consumes the first click to select its source element.
        button.Click();
        Assert.Equal(1, clicks);
        button.Click();
        Assert.Equal(2, clicks);
    }

    [Fact]
    public void DebuggerShutdownToleratesAnAlreadyClosedHostHook()
    {
        using var ui = RmlUi.Create();
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var debugger = RmlDebugger.Initialize(host);
        var hook = Assert.IsType<RmlDocument>(host.GetDocument("rmlui-debug-hook"));
        hook.Close();
        Assert.Null(host.GetDocument("rmlui-debug-hook"));

        // The hook is still awaiting destruction. Shutdown performs the host update.
        debugger.Dispose();
        Assert.Equal(0, host.DocumentCount);
        foreach (var tag in new[] { "debug-hook", "debug-document", "debug-info", "debug-log", "debug-data-models" })
            Assert.False(ui.HasElementInstancer(tag));
        using var replacement = RmlDebugger.Initialize(host);
        replacement.ClearContext();
    }

    [Fact]
    public void DebuggerVisibilityIsInactiveAfterTheHostClosesItsMenu()
    {
        using var ui = RmlUi.Create();
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var debugger = RmlDebugger.Initialize(host);
        debugger.IsVisible = true;
        host.Update();
        Assert.True(debugger.IsVisible);

        var menu = Assert.IsType<RmlDocument>(host.GetDocument("rmlui-debug-menu"));
        menu.Close();
        Assert.False(debugger.IsVisible);
        debugger.IsVisible = true;
        host.Update();
        debugger.IsVisible = true;
        Assert.False(debugger.IsVisible);
        debugger.Dispose();
        using var replacement = RmlDebugger.Initialize(host);
        replacement.IsVisible = true;
        host.Update();
        Assert.True(replacement.IsVisible);
    }

    [Fact]
    public void DebuggerRestoresApplicationFactoriesWithoutUpdatingTheInspectionTarget()
    {
        using var ui = RmlUi.Create();
        string[] tags = ["debug-hook", "debug-document", "debug-info", "debug-log", "debug-data-models"];
        var created = new List<string>();
        foreach (var tag in tags)
            ui.RegisterElementInstancer(tag, _ =>
            {
                created.Add(tag);
                return new UpdateCounter();
            });
        var counter = new UpdateCounter();
        ui.RegisterElementInstancer("update-counter", _ => counter);
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var target = ui.CreateContext("debug-target", 320, 240);
        using var document = target.LoadDocumentFromMemory("<rml><body><update-counter/></body></rml>").Show();
        target.Update();
        int updates = counter.Updates;
        using (var debugger = RmlDebugger.Initialize(host))
            debugger.SetContext(target);

        Assert.Equal(updates, counter.Updates);
        Assert.Empty(created);
        foreach (var tag in tags)
            document.Root.Append(tag);
        Assert.Equal(tags, created);
        target.Update();
        Assert.True(counter.Updates > updates);
    }

    [Fact]
    public void DebuggerCanClearAndResumeInspectionWithoutUpdatingTargets()
    {
        using var ui = RmlUi.Create();
        var counter = new UpdateCounter();
        ui.RegisterElementInstancer("update-counter", _ => counter);
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var first = ui.CreateContext("first-target", 320, 240);
        using var second = ui.CreateContext("second-target", 320, 240);
        using var document = first.LoadDocumentFromMemory("<rml><body><update-counter/></body></rml>").Show();
        first.Update();
        int initialUpdates = counter.Updates;
        Assert.True(initialUpdates > 0);
        using var debugger = RmlDebugger.Initialize(host);
        debugger.IsVisible = true;
        host.Update();
        int hostCount = host.DocumentCount;

        debugger.ClearContext();
        debugger.ClearContext();
        Assert.Equal(hostCount - 1, host.DocumentCount);
        Assert.True(debugger.IsVisible);
        debugger.SetContext(first);
        debugger.SetContext(first);
        Assert.Equal(2, first.DocumentCount);
        debugger.SetContext(second);
        Assert.Equal(1, first.DocumentCount);
        Assert.Equal(1, second.DocumentCount);
        debugger.ClearContext();
        Assert.Equal(0, second.DocumentCount);
        Assert.True(debugger.IsVisible);
        debugger.SetContext(host);
        Assert.Equal(hostCount, host.DocumentCount);
        debugger.ClearContext();
        Assert.Equal(initialUpdates, counter.Updates);

        // Both targets still own deferred hook documents when the debugger shuts down.
        debugger.Dispose();
        Assert.False(ui.HasElementInstancer("debug-hook"));
        Assert.Throws<ObjectDisposedException>(() => debugger.ClearContext());
        Assert.Equal(initialUpdates, counter.Updates);
        first.Update();
        Assert.True(counter.Updates > initialUpdates);
        Assert.Equal(1, first.DocumentCount);
        second.Dispose();
    }

    [Fact]
    public void DebuggerClearSurvivesTargetUnloadAndHostTeardown()
    {
        using var ui = RmlUi.Create();
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var target = ui.CreateContext("debug-target", 320, 240);
        using var debugger = RmlDebugger.Initialize(host);
        debugger.SetContext(target);
        target.UnloadAllDocuments().Update();
        debugger.ClearContext();
        debugger.SetContext(target);
        Assert.Equal(1, target.DocumentCount);
        debugger.ClearContext();
        host.Dispose();
        Assert.Throws<ObjectDisposedException>(() => debugger.ClearContext());
        target.Update();
        Assert.Equal(0, target.DocumentCount);
        using var replacement = RmlDebugger.Initialize(target);
        replacement.ClearContext();
    }

    [Fact]
    public void DebuggerCanSwitchContextsAndReinitializeAfterHostDisposal()
    {
        using var ui = RmlUi.Create();
        using var host = ui.CreateContext("debug-host", 640, 480);
        using var target = ui.CreateContext("debug-target", 640, 480);
        using var debugger = RmlDebugger.Initialize(host);
        debugger.IsVisible = true;
        host.Update();
        Assert.True(debugger.IsVisible);
        debugger.SetContext(target);
        debugger.IsVisible = false;
        host.Update();
        Assert.False(debugger.IsVisible);
        Assert.Throws<RmlException>(() => RmlDebugger.Initialize(target));
        host.Dispose();
        Assert.Throws<ObjectDisposedException>(() => debugger.IsVisible);
        using var replacement = RmlDebugger.Initialize(target);
        replacement.IsVisible = true;
        target.Update();
        Assert.True(replacement.IsVisible);
        replacement.Dispose();
        Assert.Throws<ObjectDisposedException>(() => replacement.SetContext(target));
    }
}
