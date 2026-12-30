namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventEndpointTests
{
    [Fact]
    public void AnonymousEndpointIdentityControlsSynchronousPropagation()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("capture", 160, 100);
        using var other = ui.CreateContext("other", 160, 100);
        const string markup = "<rml><body><div><button/><button/></div></body></rml>";
        using var document = context.LoadDocumentFromMemory(markup);
        using var foreign = other.LoadDocumentFromMemory(markup);
        var parent = document.Query("div")!;
        var allowed = parent.GetChild(0)!;
        var blocked = parent.GetChild(1)!;
        var alias = document.Query("button")!;
        var otherElement = foreign.Query("button")!;
        var captures = 0;
        var atParentCount = 0;
        var atTargetCount = 0;
        using var capture = context.InterceptWithEndpoints("selection", (e, endpoints) =>
        {
            captures++;
            Assert.Equal(RmlEventPhase.Capture, e.Phase);
            Assert.True(endpoints.Target.IsAvailable);
            Assert.False(endpoints.Target.IsContextRoot);
            Assert.Empty(endpoints.Target.ElementId);
            Assert.True(endpoints.CurrentTarget.IsContextRoot);
            Assert.Equal("capture", endpoints.CurrentTarget.ElementId);
            Assert.Equal("#root", endpoints.CurrentTarget.TagName);
            Assert.Equal("button", endpoints.Target.TagName);
            Assert.False(endpoints.CurrentTarget.Matches(parent));
            Assert.False(endpoints.Target.Matches(otherElement));
            Assert.False(endpoints.Target.IsSameElement(endpoints.CurrentTarget));
            if (endpoints.Target.Matches(alias))
                return RmlEventPropagation.Continue;
            Assert.True(endpoints.Target.Matches(blocked));
            return RmlEventPropagation.StopImmediate;
        }, capture: true);
        using var atParent = parent.InterceptWithEndpoints("selection", (e, endpoints) =>
        {
            atParentCount++;
            Assert.Equal(RmlEventPhase.Bubble, e.Phase);
            Assert.True(endpoints.Target.Matches(allowed));
            Assert.True(endpoints.CurrentTarget.Matches(parent));
            return RmlEventPropagation.Continue;
        });
        using var atTarget = allowed.InterceptWithEndpoints("selection", (e, endpoints) =>
        {
            atTargetCount++;
            Assert.Equal(RmlEventPhase.Target, e.Phase);
            Assert.True(endpoints.Target.IsSameElement(endpoints.CurrentTarget));
            Assert.True(endpoints.CurrentTarget.Matches(alias));
            Assert.Throws<InvalidOperationException>(() => allowed.TagName);
            return RmlEventPropagation.Continue;
        });

        Assert.True(allowed.DispatchEvent("selection"));
        Assert.False(blocked.DispatchEvent("selection"));
        Assert.Equal(2, captures);
        Assert.Equal(1, atParentCount);
        Assert.Equal(1, atTargetCount);
    }

    [Fact]
    public void ReadsLiveAncestryThroughUntrackedElementsToTheContextRoot()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("ancestry", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body id="menu"><section id="flygning" class="locked" data-label="lås"><div><button/></div></section></body></rml>
            """);
        var target = document.Query("button")!;
        var retainedLabel = string.Empty;
        using var listener = context.InterceptWithEndpoints("selection", (_, endpoints) =>
        {
            Assert.True(endpoints.Target.TryGetParent(out var wrapper));
            Assert.True(wrapper.IsAvailable);
            Assert.Equal("div", wrapper.TagName);
            Assert.Empty(wrapper.ElementId);
            Assert.False(wrapper.IsSameElement(endpoints.Target));
            Assert.True(endpoints.Target.TryGetParent(out var sameWrapper));
            Assert.True(wrapper.IsSameElement(sameWrapper));

            Assert.True(wrapper.TryGetParent(out var section));
            Assert.False(wrapper.IsSameElement(section));
            Assert.Equal("flygning", section.ElementId);
            Assert.True(section.TryGetAttribute("data-label", out var label));
            retainedLabel = Assert.IsType<string>(label);
            Assert.True(section.TryGetParent(out var body));
            Assert.Equal("menu", body.ElementId);
            Assert.True(body.TryGetParent(out var root));
            Assert.True(root.IsSameElement(endpoints.CurrentTarget));
            Assert.True(root.IsContextRoot);
            Assert.False(root.TryGetParent(out var missing));
            Assert.False(missing.IsAvailable);
            Assert.Throws<InvalidOperationException>(() => target.DispatchEvent("selection"));

            var element = endpoints.Target;
            while (element.TryGetParent(out var ancestor))
            {
                if (ancestor.HasClass("locked")) return RmlEventPropagation.StopImmediate;
                element = ancestor;
            }
            return RmlEventPropagation.Continue;
        }, capture: true);

        Assert.False(target.DispatchEvent("selection"));
        document.Close();
        Assert.Equal("lås", retainedLabel);
    }

    [Fact]
    public void DetachedTargetsStillHaveIdentityDuringTheirOwnCallback()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("detached", 160, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var detached = document.CreateElement("button");
        var observed = false;
        using var listener = detached.InterceptWithEndpoints("selection", (_, endpoints) =>
        {
            observed = true;
            Assert.True(endpoints.Target.Matches(detached));
            Assert.Equal("button", endpoints.Target.TagName);
            Assert.Equal(endpoints.Target.TagName, endpoints.CurrentTarget.TagName);
            Assert.True(endpoints.Target.IsSameElement(endpoints.CurrentTarget));
            Assert.False(endpoints.Target.TryGetParent(out var missing));
            Assert.False(missing.IsAvailable);
            return RmlEventPropagation.Continue;
        });

        Assert.True(detached.DispatchEvent("selection"));
        Assert.True(observed);
        detached.ReleaseDetached();
    }

    [Fact]
    public void DetachedSubtreeAncestorsStopAtTheirOwnTopmostElement()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("detached-subtree", 160, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var detached = document.CreateElement("div");
        var button = detached.AppendChild(document.CreateElement("button"));
        var observed = false;
        using var listener = detached.InterceptWithEndpoints("selection", (_, endpoints) =>
        {
            observed = true;
            Assert.True(endpoints.Target.Matches(button));
            Assert.Equal("button", endpoints.Target.TagName);
            Assert.True(endpoints.Target.TryGetParent(out var parent));
            Assert.Equal("div", parent.TagName);
            Assert.True(parent.Matches(detached));
            Assert.True(parent.IsSameElement(endpoints.CurrentTarget));
            Assert.False(parent.IsContextRoot);
            Assert.False(endpoints.CurrentTarget.TryGetParent(out var missing));
            Assert.False(missing.IsAvailable);
            return RmlEventPropagation.Continue;
        });

        Assert.True(button.DispatchEvent("selection"));
        Assert.True(observed);
        detached.ReleaseDetached();
    }

    [Fact]
    public void ReportsUnavailableEndpointHandlesDuringSessionShutdown()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("closing", 160, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body id='menu'/></rml>");
        var root = document.Root;
        var observed = false;
        using var listener = context.InterceptWithEndpoints("unload", (e, endpoints) =>
        {
            observed = true;
            Assert.Equal("menu", e.TargetId);
            Assert.False(endpoints.Target.IsAvailable);
            Assert.False(endpoints.CurrentTarget.IsAvailable);
            Assert.Empty(endpoints.Target.TagName);
            Assert.Empty(endpoints.CurrentTarget.TagName);
            Assert.False(endpoints.Target.HasFocusPseudoClass);
            Assert.False(endpoints.CurrentTarget.HasFocusPseudoClass);
            Assert.False(endpoints.CurrentTarget.IsContextRoot);
            Assert.False(endpoints.Target.Matches(root));
            Assert.False(endpoints.Target.IsSameElement(endpoints.CurrentTarget));
            Assert.False(endpoints.Target.TryGetParent(out var parent));
            Assert.False(parent.IsAvailable);
            Assert.Empty(parent.ElementId);
            Assert.False(endpoints.Target.HasClass("menu"));
            Assert.False(endpoints.CurrentTarget.HasPseudoClass("focus"));
            Assert.False(endpoints.Target.TryGetAttribute("id", out var missing));
            Assert.Null(missing);
            return RmlEventPropagation.Continue;
        }, capture: true);

        ui.Dispose();
        Assert.True(observed);
    }

    [Fact]
    public void EndpointTagAndFocusPseudoClassReflectEachDispatch()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("metadata", 160, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div><button/></div></body></rml>");
        var parent = document.Query("div")!;
        var button = document.Query("button")!;
        var observed = new List<bool>();
        using var listener = parent.InterceptWithEndpoints("selection", (_, endpoints) =>
        {
            Assert.Equal("button", endpoints.Target.TagName);
            Assert.Equal("div", endpoints.CurrentTarget.TagName);
            Assert.False(endpoints.CurrentTarget.HasFocusPseudoClass);
            Assert.Throws<InvalidOperationException>(() => button.HasPseudoClass("focus"));
            observed.Add(endpoints.Target.HasFocusPseudoClass);
            return endpoints.Target.HasFocusPseudoClass ? RmlEventPropagation.StopImmediate : RmlEventPropagation.Continue;
        }, capture: true);

        button.SetPseudoClass("focus");
        Assert.True(button.HasPseudoClass("focus"));
        Assert.False(button.DispatchEvent("selection"));
        button.SetPseudoClass("focus", false);
        Assert.True(button.DispatchEvent("selection"));
        Assert.Equal([true, false], observed);
    }

    [Fact]
    public void ReadsLiveEndpointClassesAndCopiesStoredAttributesDuringDispatch()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("inspection", 160, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><div class='container' data-label='parent'><button class='enabled' data-label='mål'/></div></body></rml>");
        var parent = document.Query("div")!;
        var button = document.Query("button")!;
        button.SetAttribute("data-count", 37);
        button.SetAttributes(new Dictionary<string, object?> { ["data-empty"] = null });
        button.SetPseudoClass("checked");
        var retained = new List<string>();
        var state = new List<(bool Enabled, bool Checked)>();
        using var listener = parent.InterceptWithEndpoints("selection", (_, endpoints) =>
        {
            Assert.True(endpoints.CurrentTarget.HasClass("container"));
            Assert.False(endpoints.Target.HasClass("container"));
            Assert.False(endpoints.CurrentTarget.HasPseudoClass("checked"));
            Assert.True(endpoints.CurrentTarget.TryGetAttribute("data-label", out var parentLabel));
            Assert.Equal("parent", Assert.IsType<string>(parentLabel));
            Assert.True(endpoints.Target.TryGetAttribute("data-count", out var count));
            Assert.Equal(37, Assert.IsType<int>(count));
            Assert.True(endpoints.Target.TryGetAttribute("data-empty", out var empty));
            Assert.Null(empty);
            Assert.False(endpoints.Target.TryGetAttribute("missing", out var missing));
            Assert.Null(missing);
            Assert.True(endpoints.Target.TryGetAttribute("data-label", out var targetLabel));
            retained.Add(Assert.IsType<string>(targetLabel));
            Assert.Throws<InvalidOperationException>(() => button.HasClass("enabled"));
            var enabled = endpoints.Target.HasClass("enabled");
            var isChecked = endpoints.Target.HasPseudoClass("checked");
            state.Add((enabled, isChecked));
            return enabled && isChecked
                ? RmlEventPropagation.StopImmediate : RmlEventPropagation.Continue;
        }, capture: true);

        Assert.False(button.DispatchEvent("selection"));
        button.SetClass("enabled", false);
        button.SetPseudoClass("checked", false);
        button.SetAttribute("data-label", "ny");
        Assert.True(button.DispatchEvent("selection"));
        document.Close();
        Assert.Equal(["mål", "ny"], retained);
        Assert.Equal([(true, true), (false, false)], state);
    }

    [Fact]
    public void HandlerFailuresAndInvalidPropagationReturnToTheDispatchCaller()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", interruptible: true, bubbles: true);
        using var context = ui.CreateContext("failures", 160, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><button/></body></rml>");
        var button = document.Query("button")!;
        var failure = new ArgumentException("endpoint callback failed");
        using (button.InterceptWithEndpoints("selection", (_, _) => throw failure))
            Assert.Same(failure, Assert.Throws<ArgumentException>(() => button.DispatchEvent("selection")));
        using (button.InterceptWithEndpoints("selection", (_, _) => (RmlEventPropagation)42))
            Assert.Throws<InvalidOperationException>(() => button.DispatchEvent("selection"));

        Assert.True(button.DispatchEvent("selection"));
    }
}
