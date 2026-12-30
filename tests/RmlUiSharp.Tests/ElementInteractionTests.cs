namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementInteractionTests
{
    [Fact]
    public void FocusAndBlurHonorNativeFocusRulesAndAncestorVisibility()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("element-focus", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent">
              <input id="field" style="visibility:visible;"/>
              <input id="blocked" style="focus:none;"/>
            </div></body></rml>
            """).Show();
        context.Update();
        var parent = document["parent"];
        var field = document["field"];
        var blocked = document["blocked"];
        var events = new List<(string Type, string Target)>();
        using var blur = field.Subscribe("blur", e => events.Add((e.Type, e.TargetId)));
        using var focus = parent.Subscribe("focus", e => events.Add((e.Type, e.TargetId)));

        Assert.True(field.TryFocus(focusVisible: true));
        Assert.Equal("field", context.FocusElement?.ElementId);
        Assert.True(field.HasPseudoClass("focus"));
        Assert.True(field.HasPseudoClass("focus-visible"));
        Assert.False(blocked.TryFocus());
        Assert.Equal("field", context.FocusElement?.ElementId);
        ui.DispatchEvents();
        events.Clear();

        Assert.Same(field, field.Blur());
        Assert.Equal("parent", context.FocusElement?.ElementId);
        Assert.False(field.HasPseudoClass("focus"));
        Assert.False(field.HasPseudoClass("focus-visible"));
        ui.DispatchEvents();
        Assert.Equal([("blur", "field")], events);

        Assert.True(field.GetVisibility(includeAncestors: true));
        parent.SetStyle("visibility", "hidden");
        context.Update();
        Assert.False(parent.GetVisibility());
        Assert.True(field.GetVisibility());
        Assert.False(field.GetVisibility(includeAncestors: true));
    }

    [Fact]
    public void ClickRunsNativeCheckboxActionAndRespectsCaptureListenerRemoval()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("element-click", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><input id="prior"/><div id="parent"><input id="box" type="checkbox"/></div></body></rml>
            """).Show();
        context.Update();
        var prior = document["prior"];
        var parent = document["parent"];
        var box = document["box"];
        Assert.True(prior.TryFocus());
        var clicks = new List<(string Current, RmlEventPhase Phase, int Button)>();
        var presses = 0;
        using var capture = parent.Subscribe("click", RecordClick, capture: true);
        using var target = box.Subscribe("click", RecordClick);
        using var bubble = parent.Subscribe("click", RecordClick);
        using var press = box.Subscribe("mousedown", _ => presses++);

        Assert.Same(box, box.Click());
        Assert.True(box.IsSubmitted);
        Assert.Equal([
            ("parent", RmlEventPhase.Capture, 0), ("box", RmlEventPhase.Target, 0), ("parent", RmlEventPhase.Bubble, 0)
        ], clicks);
        Assert.Equal("prior", context.FocusElement?.ElementId);

        capture.Dispose();
        clicks.Clear();
        box.Click();
        Assert.False(box.IsSubmitted);
        Assert.Equal([("box", RmlEventPhase.Target, 0), ("parent", RmlEventPhase.Bubble, 0)], clicks);
        Assert.Equal(0, presses);

        void RecordClick(RmlEvent value) =>
            clicks.Add((value.CurrentTargetId, value.Phase, value.GetParameter("button", -1)));
    }
}
