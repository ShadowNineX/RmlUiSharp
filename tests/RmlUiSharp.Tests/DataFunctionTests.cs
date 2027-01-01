using System.Collections.ObjectModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed partial class DataFunctionTests
{
    [Fact]
    public void FunctionBindingsReadLiveValuesAndReceiveNativeAssignments()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("function-bindings", 320, 200);
        var points = 3;
        var title = "Pilot";
        var active = true;
        using var model = context.CreateDataModel("hud")
            .BindFunc("points", () => points, value => points = value)
            .BindFunc("title", () => title, value => title = value)
            .BindFunc("active", () => active, value => active = value)
            .BindFunc("doubled", () => points * 2)
            .BindFunc("ratio", () => 1.25f)
            .BindFunc("speed", () => 2.5);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body data-model="hud">
              <p id="output">{{title}} {{points}} / {{doubled}}</p>
              <button id="award" data-event-click="points = points + 2"/>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("Pilot 3 / 6", doc["output"].TextContent);
        doc["award"].Click();
        Assert.Equal(5, points);
        model.Set("title", "Ace").Set("active", false).DirtyVariable("doubled");
        context.Update();
        Assert.Equal("Ace", title);
        Assert.False(active);
        Assert.Equal("Ace 5 / 10", doc["output"].TextContent);
        Assert.Equal(1.25, model.GetNumber("ratio"));
        Assert.Equal(2.5, model.GetNumber("speed"));
        Assert.Throws<RmlException>(() => model.Set("doubled", 10));
        Assert.Throws<OverflowException>(() => model.Set("points", 1.5));
        Assert.Equal(5, points);
    }

    [Fact]
    public void FunctionBindingsValidateDelegatesAndRecoverFromHostErrors()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("function-errors", 320, 200);
        using var model = context.CreateDataModel("hud");
        Assert.Throws<ArgumentNullException>(() => model.BindFunc<string>("title", null!));
        Assert.Throws<NotSupportedException>(() => model.BindFunc("time", () => TimeSpan.Zero));
        Assert.Throws<ArgumentException>(() => model.BindFunc("", () => true));
        var error = new FormatException("not ready");
        var ready = false;
        model.BindFunc("title", () => ready ? "Ready" : throw error, _ => throw error);
        Assert.Throws<RmlException>(() => model.BindFunc("title", () => "duplicate"));
        Assert.Same(error, Assert.Throws<FormatException>(() => model.GetString("title")));
        ready = true;
        Assert.Same(error, Assert.Throws<FormatException>(() => model.Set("title", "failed")));
        Assert.Equal("Ready", model.GetString("title"));
        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => model.BindFunc("title", () => "late"));
    }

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
    public void AttributedCommandCanRefreshAPlainListAfterNativeDispatch()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attributed-command-refresh", 320, 200);
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="flight">
              <p data-for="item : items"><span class="item">{{item}}</span></p>
              <button id="append" data-event-click="append_unsignalled()"/>
              <button id="refresh" data-event-click="append_and_refresh()"/>
            </body></rml>
            """, new FlightCommands()).Show();
        context.Update();
        Assert.Equal("Fly", Assert.Single(view.Document.QueryAll(".item")).TextContent);

        view.Document["append"].Click();
        Assert.Equal(2, view.ViewModel.Items.Count);
        context.Update();
        Assert.Equal("Fly", Assert.Single(view.Document.QueryAll(".item")).TextContent);

        view.Document["refresh"].Click();
        context.Update();
        Assert.Collection(view.Document.QueryAll(".item"),
            item => Assert.Equal("Fly", item.TextContent),
            item => Assert.Equal("Climb", item.TextContent),
            item => Assert.Equal("Land", item.TextContent));
    }

    [RmlModel("flight")]
    private sealed class FlightCommands
    {
        [RmlBind] public List<string> Items { get; } = ["Fly"];

        [RmlCommand] public void AppendUnsignalled() => Items.Add("Climb");
        [RmlCommand(DirtyAllVariables = true)] public void AppendAndRefresh() => Items.Add("Land");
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

    [Fact]
    public void CommandsOnlyDirtyNativeModelAfterSuccessfulOptInCallback()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("command-dirty", 320, 200);
        var caption = "ready";
        var count = 0;
        using var model = context.CreateDataModel("deck")
            .BindFunc("caption", () => caption)
            .BindFunc("count", () => count)
            .BindEventCallback("legacy", _ => caption = "legacy")
            .BindEventCallback("refresh", _ => { caption = "selected"; count++; }, dirtyAllVariables: true)
            .BindEventCallback("fail", _ =>
            {
                caption = "failed";
                count++;
                throw new FormatException("command failed");
            }, dirtyAllVariables: true);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="deck">
              <p id="output">{{caption}}: {{count}}</p>
              <button id="legacy" data-event-click="legacy()"/>
              <button id="refresh" data-event-click="refresh()"/>
              <button id="fail" data-event-click="fail()"/>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("ready: 0", document["output"].TextContent);

        document["legacy"].Click();
        Assert.Equal("legacy", caption);
        Assert.False(model.IsDirty("caption"));
        context.Update();
        Assert.Equal("ready: 0", document["output"].TextContent);

        document["refresh"].Click();
        Assert.True(model.IsDirty("caption"));
        Assert.True(model.IsDirty("count"));
        context.Update();
        Assert.Equal("selected: 1", document["output"].TextContent);

        Assert.Equal("command failed", Assert.Throws<FormatException>(() => document["fail"].Click()).Message);
        Assert.Equal("failed", caption);
        Assert.Equal(2, count);
        Assert.False(model.IsDirty("caption"));
        Assert.False(model.IsDirty("count"));
        context.Update();
        Assert.Equal("selected: 1", document["output"].TextContent);
    }

    [Fact]
    public void StandaloneTransformsShareExpressionRegistryAndPreserveVariantTypes()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("standalone-transforms", 320, 200);
        using (var registrar = context.CreateDataModel("registrar"))
        {
            registrar.RegisterTransform("describe", values => $"{values[0]} {values[1]}");
            registrar.RegisterTransform("typed", values => Assert.IsType<uint>(values[0]));
            registrar.RegisterTransform("empty", _ => null);
            registrar.RegisterTransform("broken", _ => throw new FormatException("transform failed"));
        }
        using var model = context.CreateDataModel("menu").Bind("name", "Pilot");
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body data-model="menu"><p id="output">{{name | describe('飛行')}}</p></body></rml>
            """).Show();
        context.Update();

        Assert.True(model.TryInvokeTransform("describe", ["Pilot", "飛行"], out var named));
        Assert.Equal(doc["output"].TextContent, Assert.IsType<string>(named));
        Assert.True(model.TryInvokeTransform("typed", [uint.MaxValue], out var typed));
        Assert.Equal(uint.MaxValue, Assert.IsType<uint>(typed));
        Assert.True(model.TryInvokeTransform("empty", [], out var empty));
        Assert.Null(empty);
        Assert.False(model.TryInvokeTransform("unknown", [], out var unknown));
        Assert.Null(unknown);
        Assert.True(model.TryInvokeTransform("format", [1.25, 2], out var formatted));
        Assert.Equal("1.25", Assert.IsType<string>(formatted));
        Assert.True(model.TryInvokeTransform("format", [1.25, "2147483648"], out var rejected));
        Assert.Null(rejected);
        Assert.Equal("transform failed", Assert.Throws<FormatException>(() => model.TryInvokeTransform("broken", [], out _)).Message);
        Assert.Throws<NotSupportedException>(() => model.TryInvokeTransform("typed", [new object()], out _));

        using var otherContext = ui.CreateContext("other-transforms", 320, 200);
        using var other = otherContext.CreateDataModel("menu");
        Assert.False(other.TryInvokeTransform("describe", [], out _));
    }

    [Fact]
    public void NativeCommandArgumentsUseContextTransformsAndReadTheCurrentGeneratedRow()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-event-transforms", 160, 80);
        const ulong offset = 1UL << 53;
        using (var registrar = context.CreateDataModel("registrar"))
        {
            registrar.RegisterTransform("encode_score", args =>
            {
                Assert.Equal(1, args.Length);
                return offset + (ulong)Assert.IsType<double>(args[0]);
            });
        }

        var source = new GeneratedNestedModel();
        var events = new List<RmlDataEvent>();
        using var model = context.CreateDataModel(source).BindEventCallback("inspect", events.Add);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="generated_nested">
              <div data-alias-selected="current_party.players[0]">
                <p id="score">{{selected.score}}</p>
                <button id="inspect" data-event-click="inspect('before', encode_score(selected.score), 'after')"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();

        var button = document["inspect"];
        Assert.Equal("3", document["score"].TextContent);
        button.Click();
        AssertCommand(Assert.Single(events), offset + 3);

        source.CurrentParty.Players[0] = new GeneratedNestedPlayer { Score = 27 };
        context.Update();
        Assert.Equal("27", document["score"].TextContent);
        button.Click();
        Assert.Collection(events, first => AssertCommand(first, offset + 3), second => AssertCommand(second, offset + 27));

        static void AssertCommand(RmlDataEvent data, ulong expected)
        {
            Assert.Equal("click", data.Event.Type);
            Assert.Equal("inspect", data.Event.TargetId);
            Assert.Collection(data.Arguments,
                first => Assert.Equal("before", first),
                result => Assert.Equal(expected, Assert.IsType<ulong>(result)),
                last => Assert.Equal("after", last));
        }
    }

    private sealed class InvalidCommand { [RmlCommand] public static void Action() { } }

    [Theory]
    [InlineData("1.25", "2", "1.25", 1)]
    [InlineData(" -2.6 ", " +2 ", "-2.60", -3)]
    [InlineData("1.25", "2147483648", null, 1)]
    [InlineData("1.25", "2.5", null, 1)]
    [InlineData("1.25", "1e5000", null, 1)]
    [InlineData("1e5000", "2", null, null)]
    [InlineData("2.5tail", "2", null, null)]
    public void BuiltInNumericTransformsShareCheckedConversionWithRmlPipes(
        string value, string precision, string? formatted, int? rounded)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("checked-transforms", 320, 200);
        using var model = context.CreateDataModel("menu").Bind("value", value).Bind("precision", precision);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body data-model="menu"><p id="format">{{value | format(precision)}}</p><p id="round">{{value | round}}</p></body></rml>
            """).Show();
        context.Update();

        Assert.True(model.TryInvokeTransform("format", [value, precision], out var formatResult));
        Assert.True(model.TryInvokeTransform("round", [value], out var roundResult));
        if (formatted is null) Assert.Null(formatResult);
        else Assert.Equal(formatted, Assert.IsType<string>(formatResult));
        if (rounded is null) Assert.Null(roundResult);
        else Assert.Equal((double)rounded.Value, Assert.IsType<double>(roundResult));
        Assert.Equal(formatted ?? "", doc["format"].TextContent);
        Assert.Equal(rounded?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "", doc["round"].TextContent);
    }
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
