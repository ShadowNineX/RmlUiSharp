namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CustomElementDefaultActionTests
{
    private class Observer(object? script = null) : IRmlCustomElement
    {
        public object? ScriptObject => script;
        public List<string> Calls { get; } = [];

        public void OnPseudoClassChanged(string name, bool enabled)
        {
            if (enabled && name is "focus" or "focus-visible") Calls.Add(name);
        }

        public void OnDefaultAction(RmlEvent value)
        {
            if (value.Type == "focus") Calls.Add("observer");
        }
    }

    private sealed class Policy(Func<RmlEvent, bool> decide, object? script = null, string eventType = "focus")
        : Observer(script), IRmlDefaultActionPolicy
    {
        public bool ShouldRunBaseDefaultAction(RmlEvent value)
        {
            if (value.Type != eventType) return true;
            Calls.Add("policy");
            return decide(value);
        }
    }

    private sealed class PointerPolicy(string id, bool runBase, List<string> steps, List<RmlEvent> snapshots)
        : IRmlDefaultActionPolicy
    {
        public bool ShouldRunBaseDefaultAction(RmlEvent value)
        {
            if (value.Type != "mousedown") return true;
            steps.Add($"{id} policy");
            snapshots.Add(value);
            return runBase;
        }

        public void OnPseudoClassChanged(string name, bool enabled)
        {
            if (name == "active" && enabled) steps.Add($"{id} base");
        }

        public void OnDefaultAction(RmlEvent value)
        {
            if (value.Type != "mousedown") return;
            steps.Add($"{id} observer");
            snapshots.Add(value);
        }
    }

    [Fact]
    public void PointerDownSkipsTheTargetBaseActionAndRunsAncestorObserversInOrder()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("pointer-policy", 160, 100);
        var steps = new List<string>();
        var snapshots = new List<RmlEvent>();
        ui.RegisterElementInstancer("pointer-probe", args =>
        {
            var id = Assert.IsType<string>(args.Attributes["id"]);
            return new PointerPolicy(id, id != "target", steps, snapshots);
        });
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin:0; }
              pointer-probe { display:block; width:80px; height:40px; }
            </style></head><body><pointer-probe id="parent"><pointer-probe id="target"/></pointer-probe></body></rml>
            """).Show();
        context.Update();
        var target = document["target"];
        var parent = document["parent"];

        context.MouseMove(20, 15);
        Assert.Equal("target", context.HoverElement?.ElementId);
        context.MouseDown(RmlMouseButton.Left);
        Assert.Equal(["target policy", "target observer", "parent policy", "parent base", "parent observer"], steps);
        Assert.False(target.HasPseudoClass("active"));
        Assert.True(parent.HasPseudoClass("active"));

        context.MouseUp(RmlMouseButton.Left);
        Assert.False(parent.HasPseudoClass("active"));
        document.Close();
        context.Update();
        Assert.Equal([
            ("target", RmlEventPhase.Target), ("target", RmlEventPhase.Target),
            ("parent", RmlEventPhase.Bubble), ("parent", RmlEventPhase.Bubble)
        ], snapshots.Select(value => (value.CurrentTargetId, value.Phase)).ToArray());
        Assert.All(snapshots, value =>
        {
            Assert.Equal("target", value.TargetId);
            Assert.Equal(0, value.GetParameter("button", -1));
            Assert.Equal(20f, value.GetParameter("mouse_x", -1f));
            Assert.Equal(15f, value.GetParameter("mouse_y", -1f));
        });
    }

    [Fact]
    public void FocusPolicyIsPerInstanceAndKeepsListenersAndPostObserver()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("focus-policy", 160, 80);
        var snapshots = new List<RmlEvent>();
        var script = new object();
        var skip = new Policy(value =>
        {
            snapshots.Add(value);
            return !value.GetParameter("focus_visible");
        });
        var allow = new Policy(_ => true, script);
        var ordinary = new Observer();
        ui.RegisterElementInstancer("focus-probe", args => args.Attributes["id"] switch
        {
            "skip" => skip,
            "allow" => allow,
            _ => ordinary
        });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><focus-probe id="skip"/><focus-probe id="allow"/><focus-probe id="ordinary"/></body></rml>
            """);
        var target = document["skip"];
        Assert.Null(target.GetScriptObject());
        Assert.Same(script, document["allow"].GetScriptObject());
        using var intercept = target.Intercept("focus", _ =>
        {
            skip.Calls.Add("listener");
            return RmlEventPropagation.Continue;
        });
        using var deferred = target.Subscribe("focus", _ => skip.Calls.Add("deferred"));
        var parameters = new Dictionary<string, object?> { ["focus_visible"] = true };
        Assert.True(target.DispatchEvent("focus", parameters));
        Assert.Equal(["listener", "policy", "observer", "deferred"], skip.Calls);
        Assert.False(target.HasPseudoClass("focus"));
        Assert.False(target.HasPseudoClass("focus-visible"));

        Assert.True(document["allow"].DispatchEvent("focus", parameters));
        Assert.Equal(["policy", "focus", "focus-visible", "observer"], allow.Calls);
        Assert.True(document["allow"].HasPseudoClass("focus-visible"));
        Assert.True(document["ordinary"].DispatchEvent("focus", parameters));
        Assert.Equal(["focus", "focus-visible", "observer"], ordinary.Calls);

        parameters["focus_visible"] = false;
        Assert.True(target.DispatchEvent("focus", parameters));
        Assert.True(target.HasPseudoClass("focus"));
        Assert.False(target.HasPseudoClass("focus-visible"));
        document.Close();
        context.Update();
        Assert.Equal(2, snapshots.Count);
        Assert.Equal("skip", snapshots[0].CurrentTargetId);
        Assert.Equal(RmlEventPhase.Target, snapshots[0].Phase);
        Assert.True(snapshots[0].GetParameter("focus_visible"));
        Assert.False(snapshots[1].GetParameter("focus_visible"));
    }

    [Fact]
    public void SkippingTargetBehaviorKeepsAncestorActionsWhileStoppingPropagationSkipsBoth()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("bubble-policy", 160, 80);
        ui.RegisterEventType("measure", true, true, RmlDefaultActionPhase.TargetAndBubble);
        var actions = new List<(string, RmlEventPhase)>();
        ui.RegisterElementInstancer("custom-box", _ => new Policy(value =>
        {
            actions.Add((value.CurrentTargetId, value.Phase));
            return value.Phase != RmlEventPhase.Target;
        }, eventType: "measure"));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><custom-box id="parent"><custom-box id="target"/></custom-box></body></rml>
            """);
        var target = document["target"];
        Assert.True(target.DispatchEvent("measure"));
        Assert.Equal([("target", RmlEventPhase.Target), ("parent", RmlEventPhase.Bubble)], actions);

        actions.Clear();
        using var stop = target.Intercept("measure", _ => RmlEventPropagation.Stop);
        Assert.False(target.DispatchEvent("measure"));
        Assert.Empty(actions);
    }

    [Fact]
    public void ReentryFailureRunsTheBaseActionAndObserverBeforeReportingTheError()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("focus-failure", 160, 80);
        var policy = new Policy(_ =>
        {
            context.Update();
            return false;
        });
        ui.RegisterElementInstancer("focus-probe", _ => policy);
        using var document = context.LoadDocumentFromMemory("<rml><body><focus-probe id='target'/></body></rml>");
        var target = document["target"];
        var error = Assert.Throws<InvalidOperationException>(() =>
            target.DispatchEvent("focus", new Dictionary<string, object?> { ["focus_visible"] = true }));
        Assert.Contains("re-enter", error.Message);
        Assert.Equal(["policy", "focus", "focus-visible", "observer"], policy.Calls);
        Assert.True(target.HasPseudoClass("focus"));
        Assert.True(target.HasPseudoClass("focus-visible"));
        Assert.True(target.DispatchEvent("blur"));
        Assert.False(target.HasPseudoClass("focus"));
        Assert.False(target.HasPseudoClass("focus-visible"));
    }
}
