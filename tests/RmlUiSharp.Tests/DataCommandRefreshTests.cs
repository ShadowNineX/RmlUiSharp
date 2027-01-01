namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataCommandRefreshTests
{
    [Fact]
    public void SuccessfulCommandRefreshesPlainCollectionsBeforeTheNextStatementDuringUpdate()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("command-refresh-animation", 240, 100);
        var names = new List<string> { "first" };
        var rows = new List<Row> { new("original") };
        int commandCalls = 0;
        IReadOnlyList<object?>? sizes = null;
        using var model = context.CreateDataModel("model")
            .Bind("names", names)
            .BindStructures("rows", rows, schema => schema.Member("name", row => row.Name))
            .BindEventCallback("append", _ =>
            {
                commandCalls++;
                names.Add("second");
                rows.Add(new("added"));
            }, dirtyAllVariables: true)
            .BindEventCallback("inspect", command => sizes = command.Arguments);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <div id="trigger" data-event-animationend="append(); inspect(names.size, rows.size)"/>
              <div data-for="name : names"><p class="name">{{name}}</p></div>
              <div data-for="row : rows"><p class="row">{{row.name}}</p></div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("first", Assert.Single(document.QueryAll(".name")).TextContent);
        Assert.Equal("original", Assert.Single(document.QueryAll(".row")).TextContent);
        Assert.True(document["trigger"].Animate("opacity", "1", TimeSpan.FromSeconds(.05), start: "0"));
        Assert.Equal(0, commandCalls);

        clock.Time = .08;
        context.Update();
        Assert.Equal(1, commandCalls);
        Assert.Equal(new object?[] { 2, 2 }, sizes);
        Assert.Equal(2, model.Variable("names").GetArraySize());
        Assert.Equal(2, model.Variable("rows").GetArraySize());
        Assert.True(model.Variable("rows").At(1).Member("name").TryGetValue(out var added));
        Assert.Equal("added", added);

        context.Update();
        Assert.Equal(["first", "second"], document.QueryAll(".name").Select(element => element.TextContent));
        Assert.Equal(["original", "added"], document.QueryAll(".row").Select(element => element.TextContent));
        Assert.Equal(1, commandCalls);
    }

    [Fact]
    public void FailedCommandRefreshRetainsThePreviousGraphAndCanBeRetried()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("command-refresh-rollback", 240, 100);
        var failure = new FormatException("Could not read the second collection.");
        IReadOnlyList<string> items = new[] { "original" };
        var extras = new[] { "extra" };
        bool fail = true;
        int observed = 0;
        using var model = context.CreateDataModel("model")
            .BindStructure("panel", new object(), schema => schema.Collection("items", _ => items)
                .Collection("extras", _ => fail && items.Count > 1 ? throw failure : extras))
            .BindEventCallback("replace", _ => items = ["first", "second"], dirtyAllVariables: true)
            .BindEventCallback("inspect", command => observed = Assert.IsType<int>(Assert.Single(command.Arguments)));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <button id="replace" data-event-click="replace(); inspect(panel.items.size)"/>
              <div data-for="item : panel.items"><p class="item">{{item}}</p></div>
            </body></rml>
            """).Show();
        context.Update();
        var address = model.Variable("panel").Member("items");

        Assert.Same(failure, Assert.Throws<FormatException>(() => document["replace"].Click()));
        Assert.Equal(1, observed);
        Assert.Equal(1, address.GetArraySize());
        Assert.True(address.At(0).TryGetValue(out var original));
        Assert.Equal("original", original);
        Assert.False(model.IsDirty("panel"));
        context.Update();
        Assert.Equal("original", Assert.Single(document.QueryAll(".item")).TextContent);

        fail = false;
        document["replace"].Click();
        Assert.Equal(2, observed);
        Assert.Equal(2, address.GetArraySize());
        Assert.True(model.IsDirty("panel"));
        context.Update();
        Assert.Equal(["first", "second"], document.QueryAll(".item").Select(element => element.TextContent));
    }

    private sealed record Row(string Name);

    private sealed class Clock : IRmlSystemInterface
    {
        public double Time { get; set; }
        public double? GetElapsedTime() => Time;
    }
}
