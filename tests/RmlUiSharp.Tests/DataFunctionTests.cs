using System.Collections.ObjectModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed partial class DataFunctionTests
{
    [RmlModel("menu")]
    private sealed partial class Menu
    {
        [RmlBind] public ObservableCollection<string> Items { get; } = ["Fly", "Land"];
        [RmlBind] public partial string Choice { get; private set; } = "Waiting";
        public RmlDataEvent? Last { get; private set; }

        [RmlCommand]
        public void ChooseItem(RmlDataEvent data)
        {
            Last = data;
            Choice = (string)data.Arguments[0]!;
        }

        [RmlCommand("reset")] public void ResetChoice() => Choice = "Waiting";
    }

    [Fact]
    public void CommandsReceiveEvaluatedArgumentsFromDynamicRowsAndRefreshGeneratedProperties()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 320, 200);
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="menu">
              <p id="choice">{{choice}}</p>
              <div data-for="action, index : items">
                <button class="pick" data-event-click="choose_item(action, index, true, '飛行')">{{action}}</button>
              </div>
              <button id="clear" data-event-click="reset()"/>
            </body></rml>
            """, new Menu()).Show();
        context.Update();
        view.ViewModel.Items.Add("Climb");
        context.Update();
        var rows = view.Document.QueryAll(".pick");
        Assert.Equal(3, rows.Count);
        rows[2].Click();
        var command = Assert.IsType<RmlDataEvent>(view.ViewModel.Last);
        Assert.Equal("click", command.Event.Type);
        Assert.Equal("Climb", command.Arguments[0]);
        Assert.Equal(2, command.Arguments[1]);
        Assert.Equal(true, command.Arguments[2]);
        Assert.Equal("飛行", command.Arguments[3]);
        context.Update();
        Assert.Equal("Climb", view.Document["choice"].TextContent);
        view.Document["clear"].Click();
        context.Update();
        Assert.Equal("Waiting", view.Document["choice"].TextContent);
    }

    [Fact]
    public void TransformsLiveForTheContextAndCommandsLiveForTheirModel()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 320, 200);
        var calls = 0;
        using (var model = context.CreateDataModel("initial"))
        {
            Assert.Same(model, model.RegisterTransform("label", args => $"{args[1]} {args[0]}"));
            Assert.Throws<ArgumentException>(() => model.RegisterTransform("round", _ => 0));
            Assert.Throws<ArgumentNullException>(() => model.RegisterTransform("unused", null!));
            Assert.Throws<ArgumentNullException>(() => model.BindEventCallback("unused", null!));
            Assert.Throws<RmlException>(() => model.BindEventCallback("bad name", _ => { }));
            Assert.Same(model, model.BindEventCallback("press", _ => calls++));
            Assert.Throws<RmlException>(() => model.BindEventCallback("press", _ => calls++));
        }
        using var next = context.CreateDataModel("next").Bind("name", "Miles")
            .BindEventCallback("press", data => { Assert.Empty(data.Arguments); calls++; })
            .BindEventCallback("fail", _ => throw new FormatException("command failed"));
        Assert.Throws<ArgumentException>(() => next.RegisterTransform("label", _ => "conflict"));
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body data-model="next">
              <p id="output">{{name | label('Pilot')}}</p>
              <button id="press" data-event-click="press()"/>
              <button id="fail" data-event-click="fail()"/>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("Pilot Miles", doc["output"].TextContent);
        doc["press"].Click();
        Assert.Equal(1, calls);
        Assert.Equal("command failed", Assert.Throws<FormatException>(() => doc["fail"].Click()).Message);
        next.Set("name", "テスト");
        context.Update();
        Assert.Equal("Pilot テスト", doc["output"].TextContent);
        next.Dispose();
        doc["press"].Click();
        Assert.Equal(1, calls);
        using var second = ui.CreateContext("other", 320, 200);
        using var other = second.CreateDataModel("new").RegisterTransform("label", _ => 1);
    }

    private sealed class InvalidCommand { [RmlCommand] public static void Action() { } }
    private sealed class DuplicateCommand
    {
        [RmlCommand("run")] public void A() { }
        [RmlCommand("run")] public void B() { }
    }
    private sealed class OnlyCommand
    {
        public int Count { get; private set; }
        [RmlCommand] public void Increment() => Count++;
    }

    [Fact]
    public void CommandOnlyModelsValidateBeforeRegistrationAndSurfaceTransformErrors()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 320, 200);
        Assert.Throws<ArgumentException>(() => context.CreateDataModel("menu", new InvalidCommand()));
        Assert.Throws<ArgumentException>(() => context.CreateDataModel("menu", new DuplicateCommand()));
        var source = new OnlyCommand();
        using var model = context.CreateDataModel("menu", source)
            .Bind("name", "Pilot")
            .RegisterTransform("broken", _ => throw new FormatException("transform failed"));
        var exception = Assert.Throws<FormatException>(() => context.LoadDocumentFromMemory("""
            <rml><body data-model="menu"><p>{{name | broken}}</p></body></rml>
            """));
        Assert.Equal("transform failed", exception.Message);
        Assert.Equal(0, context.DocumentCount);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body data-model="menu"><button id="add" data-event-click="increment()"/></body></rml>
            """).Show();
        doc["add"].Click();
        Assert.Equal(1, source.Count);
    }
}
