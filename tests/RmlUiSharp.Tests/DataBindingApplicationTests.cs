namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataBindingApplicationTests
{
    [Fact]
    public void AddsNativeViewAndControllerWithoutDuplicatingTheController()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("apply", 140, 80);
        using var model = context.CreateDataModel("model").Bind("count", 0);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="action" data-event-click="count = count + 1"/></body></rml>
            """).Show();
        var action = document["action"];
        Assert.False(action.ApplyDataViewsAndControllers());
        action.SetAttribute("data-attr-title", "count").SetAttribute("data-event-mouseover", "count = count + 2");
        Assert.True(action.ApplyDataViewsAndControllers());
        Assert.False(action.ApplyDataViewsAndControllers());
        context.Update();
        Assert.Equal("0", action.GetAttribute("title"));
        action.Click();
        Assert.Equal(1d, model.GetNumber("count"));
        Assert.True(action.DispatchEvent("mouseover"));
        context.Update();
        Assert.Equal(3d, model.GetNumber("count"));
        Assert.Equal("3", action.GetAttribute("title"));
    }

    [Fact]
    public void RetriesADeclinedControllerWithoutRecreatingTheMatchingView()
    {
        using var ui = RmlUi.Create();
        int views = 0, controllerAttempts = 0;
        bool acceptController = false;
        ui.RegisterDataViewInstancer("reflect", _ =>
        {
            views++;
            return new ReflectionView();
        });
        ui.RegisterDataControllerInstancer("reflect", _ =>
        {
            controllerAttempts++;
            return acceptController ? new ReplacementController() : null;
        });
        using var context = ui.CreateContext("retry-binding", 140, 80);
        using var model = context.CreateDataModel("model").Bind("value", "initial");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="action" data-reflect-click="value"/></body></rml>
            """).Show();
        context.Update();
        Assert.Equal(1, views);
        Assert.Equal(1, controllerAttempts);
        var action = document["action"];
        acceptController = true;
        Assert.True(action.ApplyDataViewsAndControllers());
        Assert.False(action.ApplyDataViewsAndControllers());
        Assert.Equal(1, views);
        Assert.Equal(2, controllerAttempts);
        action.Click();
        context.Update();
        Assert.Equal("updated", action.GetAttribute("title"));
    }

    [Fact]
    public void DetachingRetiresTheOldBindingAndReattachesTheEditedExpression()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("reattach-binding", 140, 80);
        using var model = context.CreateDataModel("model").Bind("first", "old").Bind("second", "new");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><div id="parent"><div id="output" data-attr-title="first"/></div></body></rml>
            """).Show();
        context.Update();
        var output = document["output"];
        Assert.Equal("old", output.GetAttribute("title"));
        output.SetAttribute("data-attr-title", "second");
        Assert.False(output.ApplyDataViewsAndControllers());
        var parent = document["parent"];
        var detached = parent.RemoveChild(output);
        Assert.False(detached.ApplyDataViewsAndControllers());
        output = parent.AppendChild(detached);
        Assert.False(output.ApplyDataViewsAndControllers());
        context.Update();
        Assert.Equal("new", output.GetAttribute("title"));
        model.Set("first", "stale");
        context.Update();
        Assert.Equal("new", output.GetAttribute("title"));
    }

    [Fact]
    public void LateBindingsDoNotInterruptAnAttachedStructuralView()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structural-binding", 140, 80);
        var entries = new List<string> { "One", "Two" };
        using var model = context.CreateDataModel("model").Bind("items", entries).Bind("caption", "changed");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <div id="parent"><div data-for="entry : items"><span class="entry">{{entry}}</span></div></div>
              <div id="late"><span id="keep">keep</span></div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal(2, document.QueryAll(".entry").Count);
        var owner = Assert.IsType<RmlElement>(document.Query("[data-for]"));
        owner.SetAttribute("data-attr-title", "caption");
        Assert.False(owner.ApplyDataViewsAndControllers());
        var late = document["late"].SetAttribute("data-for", "entry : items");
        Assert.False(late.ApplyDataViewsAndControllers());
        context.Update();
        Assert.Null(owner.GetAttribute("title"));
        Assert.Equal(2, document.QueryAll(".entry").Count);
        Assert.NotNull(document.Query("#keep"));
    }

    [Fact]
    public void InvalidStructuralViewDoesNotBlockLaterBindingApplication()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-structural-binding", 140, 80);
        using var model = context.CreateDataModel("model").Bind("caption", "attached");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><div id="output" data-for="entry : [0]" data-attr-title="caption"/></body></rml>
            """).Show();
        context.Update();
        var output = document["output"];
        Assert.Null(output.GetAttribute("title"));
        output.RemoveAttribute("data-for");
        Assert.True(output.ApplyDataViewsAndControllers());
        Assert.False(output.ApplyDataViewsAndControllers());
        context.Update();
        Assert.Equal("attached", output.GetAttribute("title"));
    }

    private sealed class ReflectionView : IRmlCustomDataView
    {
        public RmlDataViewMutation? Update(object? value) =>
            RmlDataViewMutation.SetAttribute("title", (string)value!);
    }

    private sealed class ReplacementController : IRmlCustomDataController
    {
        public object ProcessEvent(RmlEvent eventData, object? currentValue) => "updated";
    }
}
