namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataInstancerTests
{
    [Fact]
    public void ViewUsesNativeExpressionResultAndDirtyRootScheduling()
    {
        using var ui = RmlUi.Create();
        var creations = new List<RmlDataBindingContext>();
        var updates = new List<object?>();
        Assert.Same(ui, ui.RegisterDataViewInstancer("projection", binding =>
        {
            creations.Add(binding);
            return new View(value =>
            {
                updates.Add(value);
                return RmlDataViewMutation.ToggleClass(binding.Modifier, value is true);
            });
        }));
        using var context = ui.CreateContext("native-views", 320, 200);
        using var model = context.CreateDataModel("model").Bind("score", 4).Bind("other", false);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><div id="output" data-projection-ready="score > 5"/></body></rml>
            """).Show();
        context.Update();
        Assert.Equal(new RmlDataBindingContext("score > 5", "ready", "div", "output"), Assert.Single(creations));
        Assert.False(document["output"].HasClass("ready"));

        updates.Clear();
        model.Set("other", true);
        context.Update();
        Assert.Empty(updates);
        model.Set("score", 7);
        context.Update();
        Assert.Equal(true, Assert.Single(updates));
        Assert.True(document["output"].HasClass("ready"));
    }

    [Fact]
    public void ControllerWritesThroughAliasAndOnlyHandlesEventsForItsOwnElement()
    {
        using var ui = RmlUi.Create();
        var events = new List<RmlEvent>();
        ui.RegisterEventType("commit", true, true);
        ui.RegisterDataControllerInstancer("edit", binding =>
        {
            Assert.Equal("entry", binding.Expression);
            Assert.Equal("commit", binding.Modifier);
            return new Controller((e, current) =>
            {
                events.Add(e);
                return e.Value == "skip" ? null : $"{current}:{e.Value}";
            });
        });
        using var context = ui.CreateContext("native-controllers", 320, 200);
        var items = new List<string> { "One", "Two" };
        using var model = context.CreateDataModel("model").Bind("items", items);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <div data-for="entry : items">
                <button class="edit" data-edit-commit="entry"><span>{{entry}}</span></button>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        var buttons = document.QueryAll(".edit");
        Assert.Equal(2, buttons.Count);
        Assert.True(buttons[1].Query("span")!.DispatchEvent("commit", new Dictionary<string, object?> { ["value"] = "child" }));
        Assert.Empty(events);
        Assert.True(buttons[1].DispatchEvent("commit", new Dictionary<string, object?> { ["value"] = "skip" }));
        Assert.Equal(["One", "Two"], items);
        Assert.True(buttons[1].DispatchEvent("commit", new Dictionary<string, object?> { ["value"] = "updated" }));
        context.Update();
        Assert.Equal(["One", "Two:updated"], items);
        Assert.Equal("Two:updated", buttons[1].TextContent);
        Assert.Equal(["skip", "updated"], events.Select(e => e.Value));
    }

    [Fact]
    public void RegisteredControllersSelectTheirDeclarationsAndReleaseOnDocumentUnload()
    {
        using var ui = RmlUi.Create();
        var creations = new List<(string Type, RmlDataBindingContext Binding)>();
        var releases = new List<string>();
        IRmlCustomDataController Create(string type, RmlDataBindingContext binding)
        {
            creations.Add((type, binding));
            return new Controller((_, current) => $"{current}:{type}", () => releases.Add(binding.ElementId));
        }

        Assert.Same(ui, ui.RegisterDataControllerInstancer("approve", binding => Create("approve", binding)));
        ui.RegisterDataControllerInstancer("reject", binding => Create("reject", binding));
        using var context = ui.CreateContext("controller-document-unload", 320, 200);
        using var model = context.CreateDataModel("model").Bind("status", "initial");
        using var first = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="first" data-approve-click="status"/></body></rml>
            """).Show();
        using var second = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="second" data-reject-click="status"/>
              <button id="unknown" data-unregistered-click="status"/></body></rml>
            """).Show();
        context.Update();

        Assert.Collection(creations,
            item => Assert.Equal(("approve", new RmlDataBindingContext("status", "click", "button", "first")), item),
            item => Assert.Equal(("reject", new RmlDataBindingContext("status", "click", "button", "second")), item));
        second["unknown"].Click();
        Assert.Equal("initial", model.GetString("status"));
        first["first"].Click();
        Assert.Equal("initial:approve", model.GetString("status"));
        Assert.Empty(releases);

        first.Close();
        context.Update();
        Assert.Equal("first", Assert.Single(releases));
        second["second"].Click();
        Assert.Equal("initial:approve:reject", model.GetString("status"));

        second.Close();
        context.Update();
        Assert.Equal(["first", "second"], releases);
        Assert.Equal(2, creations.Count);
    }

    [Fact]
    public void DetachedAndReattachedViewsRetirePendingAndPreviouslyActiveBindings()
    {
        using var ui = RmlUi.Create();
        var released = new List<int>();
        var updated = new List<int>();
        int nextId = 0;
        ui.RegisterDataViewInstancer("project", _ =>
        {
            int id = ++nextId;
            return new View(value =>
            {
                updated.Add(id);
                return value is true ? RmlDataViewMutation.SetAttribute("title", "Ready") : RmlDataViewMutation.RemoveAttribute("title");
            }, () => released.Add(id));
        });
        using var context = ui.CreateContext("view-release", 320, 200);
        using var model = context.CreateDataModel("model").Bind("active", true);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><div id="host"/></body></rml>
            """).Show();
        var host = document["host"];
        var child = host.AppendChild(document.CreateElement("div").SetAttribute("data-project", "active"));
        child = host.AppendChild(host.RemoveChild(child));
        context.Update();
        Assert.Equal(2, nextId);
        Assert.Equal([1], released);
        Assert.Equal([2], updated);
        Assert.Equal("Ready", child.GetAttribute("title"));

        child = host.AppendChild(host.RemoveChild(child));
        model.Set("active", false);
        context.Update();
        Assert.Equal([2, 3], updated);
        Assert.Equal([1, 2], released);
        Assert.Null(child.GetAttribute("title"));
        model.Dispose();
        Assert.Equal([1, 2, 3], released);
    }

    [Fact]
    public void ControllerFailurePreservesExceptionAndDiscardsItsDeferredDispatch()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("changevalue", true, true);
        var failure = new InvalidOperationException("controller failed");
        bool fail = true;
        int releases = 0;
        ui.RegisterDataControllerInstancer("edit", _ =>
            new Controller((_, _) => fail ? throw failure : "updated", () => releases++));
        using var context = ui.CreateContext("controller-failure", 320, 200);
        using var model = context.CreateDataModel("model").Bind("text", "original");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="input" data-edit-changevalue="text"/></body></rml>
            """).Show();
        var input = document["input"];
        int delivered = 0;
        using var subscription = input.Subscribe("changevalue", _ => delivered++);
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => input.DispatchEvent("changevalue")));
        ui.DispatchEvents();
        Assert.Equal(0, delivered);
        Assert.Equal("original", model.GetString("text"));
        fail = false;
        Assert.True(input.DispatchEvent("changevalue"));
        Assert.Equal(1, delivered);
        Assert.Equal("updated", model.GetString("text"));
        model.Dispose();
        Assert.Equal(1, releases);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("items[0oops]")]
    [InlineData("items[0]extra")]
    [InlineData("items[2147483648]")]
    [InlineData("items[0].")]
    [InlineData("items[0]..name")]
    public void InvalidControllerAddressNeverCreatesAWriter(string address)
    {
        using var ui = RmlUi.Create();
        var creations = 0;
        ui.RegisterDataControllerInstancer("edit", _ =>
        {
            creations++;
            return new Controller((_, _) => "changed");
        });
        using var context = ui.CreateContext("invalid-address", 100, 100);
        var items = new List<string> { "original" };
        using var model = context.CreateDataModel("model").Bind("items", items);
        using var document = context.LoadDocumentFromMemory(
            $"<rml><body data-model='model'><button id='edit' data-edit-click='{address}'/></body></rml>").Show();
        context.Update();
        document["edit"].Click();
        Assert.Equal(0, creations);
        Assert.Equal("original", Assert.Single(items));
    }

    [Fact]
    public void FailedReadsPreventViewMutationAndControllerWrites()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("getter failed");
        int views = 0, controllers = 0, writes = 0;
        bool fail = false;
        ui.RegisterDataViewInstancer("display", _ => new View(_ =>
        {
            views++;
            return RmlDataViewMutation.SetAttribute("title", "updated");
        }));
        ui.RegisterDataControllerInstancer("edit", _ => new Controller((_, _) =>
        {
            controllers++;
            return "replacement";
        }));
        using var context = ui.CreateContext("failed-read", 100, 100);
        using var model = context.CreateDataModel("model").BindFunc("title", () => fail ? throw error : "original", _ => writes++);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="edit" data-edit-click="title" data-display="title"/></body></rml>
            """).Show();
        context.Update();
        Assert.True(views > 0);
        views = 0;
        fail = true;
        var button = document["edit"];
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => button.Click()));
        Assert.Equal(0, controllers);
        Assert.Equal(0, writes);
        model.DirtyAll();
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Update()));
        Assert.Equal(0, views);
        fail = false;
        button.Click();
        Assert.Equal(1, controllers);
        Assert.Equal(1, writes);
    }

    [Fact]
    public void FailedControllerSetterLeavesVariableClean()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("setter failed");
        ui.RegisterDataControllerInstancer("edit", _ => new Controller((_, _) => "replacement"));
        using var context = ui.CreateContext("failed-setter", 100, 100);
        using var model = context.CreateDataModel("model").BindFunc("title", () => "original", _ => throw error);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body data-model='model'><button id='edit' data-edit-click='title'/></body></rml>").Show();
        context.Update();
        Assert.False(model.IsDirty("title"));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => document["edit"].Click()));
        Assert.False(model.IsDirty("title"));
    }

    [Fact]
    public void ReadOnlyControllerDestinationAndDeclinedBindingPreserveModel()
    {
        using var ui = RmlUi.Create();
        int declined = 0;
        int processed = 0;
        ui.RegisterDataControllerInstancer("edit", binding =>
        {
            if (binding.ElementId == "declined")
            {
                declined++;
                return null;
            }
            return new Controller((_, _) =>
            {
                processed++;
                return "new value";
            });
        });
        using var context = ui.CreateContext("read-only-destination", 320, 200);
        using var model = context.CreateDataModel("model").BindFunc("title", () => "original");
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="declined" data-edit-click="title"/>
              <button id="readonly" data-edit-click="title"/>
              <button id="missing" data-edit-click="missing_variable"/></body></rml>
            """).Show();
        context.Update();
        document["declined"].Click();
        document["missing"].Click();
        Assert.Equal(1, declined);
        Assert.Equal(0, processed);
        document["readonly"].Click();
        Assert.Equal(1, processed);
        Assert.Equal("original", model.GetString("title"));
        Assert.False(model.IsDirty("title"));
    }

    [Fact]
    public void ManagedRegistrationsRespectNativeNamesAndAreSessionLocal()
    {
        using (var ui = RmlUi.Create())
        {
            Assert.Throws<RmlException>(() => ui.RegisterDataViewInstancer("for", _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterDataViewInstancer("model", _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterDataControllerInstancer("model", _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterDataControllerInstancer("value", _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterDataViewInstancer("split-type", _ => null));
            ui.RegisterDataViewInstancer("appbinding", _ => null);
            ui.RegisterDataControllerInstancer("appbinding", _ => null);
            Assert.Throws<RmlException>(() => ui.RegisterDataViewInstancer("appbinding", _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterDataControllerInstancer("appbinding", _ => null));
            Assert.Throws<ArgumentException>(() => RmlDataViewMutation.SetAttribute("onclick", "command"));
            Assert.Throws<ArgumentException>(() => RmlDataViewMutation.RemoveAttribute("data-model"));
        }
        using var next = RmlUi.Create();
        Assert.Same(next, next.RegisterDataViewInstancer("appbinding", _ => null));
    }

    private sealed class View(Func<object?, RmlDataViewMutation?> update, Action? release = null) : IRmlCustomDataView
    {
        public RmlDataViewMutation? Update(object? value) => update(value);
        public void OnRelease() => release?.Invoke();
    }

    private sealed class Controller(Func<RmlEvent, object?, object?> process, Action? release = null) : IRmlCustomDataController
    {
        public object? ProcessEvent(RmlEvent eventData, object? currentValue) => process(eventData, currentValue);
        public void OnRelease() => release?.Invoke();
    }
}
