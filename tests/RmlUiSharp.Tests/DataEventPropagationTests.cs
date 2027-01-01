namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataEventPropagationTests
{
    [Theory]
    [InlineData(RmlEventPropagation.Continue, true, true, true)]
    [InlineData(RmlEventPropagation.Stop, true, true, false)]
    [InlineData(RmlEventPropagation.StopImmediate, true, false, false)]
    [InlineData(RmlEventPropagation.Stop, false, true, true)]
    [InlineData(RmlEventPropagation.StopImmediate, false, true, true)]
    public void DataHandlersRespectNativeDeliveryAndCheckboxDefaultAction(RmlEventPropagation decision,
        bool interruptible, bool laterTarget, bool bubble)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("data-event-propagation", 240, 100);
        var calls = new List<string>();
        int value = 0;
        using var model = context.CreateDataModel("model")
            .BindFunc("value", () => value)
            .BindEventHandler("handle_click", data =>
            {
                calls.Add("data handler");
                Assert.Equal(RmlEventPhase.Target, data.Event.Phase);
                Assert.Equal(interruptible, data.Event.IsInterruptible);
                value = Assert.IsType<int>(Assert.Single(data.Arguments));
                return decision;
            }, dirtyAllVariables: true)
            .BindEventCallback("follow_up", _ => calls.Add("same expression"));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><div id="parent">
              <input id="toggle" type="checkbox" data-event-click="handle_click(ev.number); follow_up()"/>
            </div></body></rml>
            """).Show();
        context.Update();

        var checkbox = document["toggle"];
        using var capture = document["parent"].Intercept("click", _ =>
        {
            calls.Add("capture");
            return RmlEventPropagation.Continue;
        }, capture: true);
        using var sibling = checkbox.Intercept("click", _ =>
        {
            calls.Add("later target");
            return RmlEventPropagation.Continue;
        });
        using var ancestor = document["parent"].Intercept("click", _ =>
        {
            calls.Add("bubble");
            return RmlEventPropagation.Continue;
        });
        using var change = checkbox.Subscribe("change", _ => calls.Add("default action"));

        var parameters = new Dictionary<string, object?> { ["number"] = 42 };
        Assert.Equal(bubble, checkbox.DispatchEvent("click", parameters, interruptible));
        var expected = new List<string> { "capture", "data handler", "same expression" };
        if (laterTarget) expected.Add("later target");
        if (bubble) expected.AddRange(["bubble", "default action"]);
        Assert.Equal(expected, calls);
        Assert.Equal(bubble, checkbox.HasAttribute("checked"));
        Assert.Equal(42, value);
        Assert.True(model.IsDirty("value"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedDataHandlersLeavePropagationAndDirtyStateAlone(bool invalidDecision)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("data-event-propagation-failure", 240, 100);
        var failure = new FormatException("Handler failed.");
        using var model = context.CreateDataModel("model")
            .BindFunc("value", static () => 0)
            .BindEventHandler("handle_click", _ => invalidDecision ? (RmlEventPropagation)42 : throw failure,
                dirtyAllVariables: true);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><input id="toggle" type="checkbox" data-event-click="handle_click()"/></body></rml>
            """).Show();
        context.Update();
        var checkbox = document["toggle"];
        int captured = 0;
        using var later = checkbox.Intercept("click", _ =>
        {
            captured++;
            return RmlEventPropagation.Continue;
        });

        var parameters = new Dictionary<string, object?>();
        if (invalidDecision)
            Assert.Throws<InvalidOperationException>(() => checkbox.DispatchEvent("click", parameters));
        else
            Assert.Same(failure, Assert.Throws<FormatException>(() => checkbox.DispatchEvent("click", parameters)));
        Assert.Equal(1, captured);
        Assert.True(checkbox.HasAttribute("checked"));
        Assert.False(model.IsDirty("value"));
    }
}
