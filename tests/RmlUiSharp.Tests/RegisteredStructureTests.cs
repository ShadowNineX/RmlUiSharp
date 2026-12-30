using System.Collections.ObjectModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RegisteredStructureTests
{
    private sealed class Player
    {
        public int Score { get; set; } = 7;
        public string Name { get; set; } = "Miles";
    }
    private sealed class Party
    {
        public Player Captain { get; } = new();
        public ObservableCollection<Player> Players { get; } = [new()];
    }
    private static void Register(RmlContext context) => context
        .RegisterDataStructure<Player>(schema => schema.Member("score", player => player.Score, (player, score) => player.Score = score)
            .Member("name", player => player.Name))
        .RegisterDataStructure<Party>(schema => schema.Structure("captain", party => party.Captain)
            .CollectionOfStructures("players", party => party.Players));

    [Fact]
    public void RegisteredSchemaReusesTypedMembersAcrossIndependentNativeModels()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("registered", 200, 80);
        Register(context);
        var first = new Party();
        var second = new Party();
        using var a = context.CreateDataModel("first").BindStructure("party", first);
        using var b = context.CreateDataModel("second").BindStructures("parties", new[] { second });
        using var da = context.LoadDocumentFromMemory("""
            <rml><body data-model="first"><p id="score">{{party.captain.score}}</p>
            <div data-alias-player="party.captain"><button id="edit" data-event-click="player.score = 24"/></div></body></rml>
            """).Show();
        using var db = context.LoadDocumentFromMemory("""
            <rml><body data-model="second"><p id="score">{{parties[0].players[0].score}}</p></body></rml>
            """).Show();
        context.Update();
        Assert.Equal("7", da["score"].TextContent);
        Assert.Equal("7", db["score"].TextContent);
        da["edit"].Click();
        context.Update();
        Assert.Equal(24, first.Captain.Score);
        Assert.Equal(7, second.Captain.Score);
        Assert.Equal("24", da["score"].TextContent);
        Assert.True(context.UnregisterDataStructure<Player>());
        Assert.False(context.HasDataStructure<Player>());
        Assert.False(context.UnregisterDataStructure<Player>());
        second.Players[0] = new() { Score = 29 };
        context.Update();
        Assert.Equal("29", db["score"].TextContent);
        using var c = context.CreateDataModel("third");
        Assert.Throws<InvalidOperationException>(() => c.BindStructure("party", new Party()));
        context.RegisterDataStructure<Player>(schema => schema.Member("score", player => player.Score));
        c.BindStructure("party", new Party());
    }

    [Fact]
    public void RegistrationsAreContextScopedAndRecursiveSchemasAreRejected()
    {
        using var ui = RmlUi.Create();
        using var a = ui.CreateContext("a", 100, 100);
        using var b = ui.CreateContext("b", 100, 100);
        Register(a);
        Assert.True(a.HasDataStructure<Party>());
        Assert.False(b.HasDataStructure<Party>());
        Assert.Throws<ArgumentNullException>(() => b.RegisterDataStructure<Party>(null!));
        Assert.Throws<InvalidOperationException>(() => a.RegisterDataStructure<Party>(_ => { }));
        using var missing = b.CreateDataModel("missing");
        Assert.Throws<InvalidOperationException>(() => missing.BindStructure("party", new Party()));
        b.RegisterDataStructure<Party>(schema => schema.UseRegisteredSchema());
        Assert.Throws<InvalidOperationException>(() => missing.BindStructure("party", new Party()));
        Assert.True(b.UnregisterDataStructure<Party>());
        b.RegisterDataStructure<Party>(schema => schema.Member("score", party => party.Captain.Score));
        missing.BindStructure("party", new Party());
        a.Dispose();
        Assert.Throws<ObjectDisposedException>(() => a.HasDataStructure<Party>());
        Assert.True(b.HasDataStructure<Party>());
    }

    [Fact]
    public void StructureGetterRebindsExistingAddressesAndRetiresOldNotifications()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-selection", 200, 80)
            .RegisterDataStructure<Selection>(ConfigureSelection);
        var first = new Selection(7, ["first"]);
        var second = new Selection(12, ["second", "extra"]);
        var current = first;
        int readCount = 0;
        using var model = context.CreateDataModel("model").BindStructureFunc("selection", () =>
        {
            readCount++;
            return current;
        }, static schema => schema.UseRegisteredSchema());
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <p id="output">{{selection.score}} / {{selection.items.size}} / {{selection.items[0]}}</p>
              <button id="edit" data-event-click="selection.score = 24"/>
            </body></rml>
            """).Show();
        var root = model.Variable("selection");
        var score = root.Member("score");
        var items = root.Member("items");
        var firstItem = items.At(0);
        context.Update();
        Assert.Equal("7 / 1 / first", document["output"].TextContent);

        current = second;
        model.DirtyVariable("selection");
        context.Update();
        Assert.Equal("12 / 2 / second", document["output"].TextContent);
        Assert.Equal(2, items.GetArraySize());
        Assert.True(score.TryGetValue(out var selectedScore));
        Assert.Equal(12d, selectedScore);
        Assert.True(firstItem.TryGetValue(out var selectedItem));
        Assert.Equal("second", selectedItem);

        first.Score = 8;
        first.Items.Add("unobserved");
        int readsAfterSwitch = readCount;
        context.Update();
        Assert.Equal(readsAfterSwitch, readCount);
        Assert.False(model.IsDirty("selection"));
        Assert.Equal("12 / 2 / second", document["output"].TextContent);

        second.Items.Add("observed");
        second.Score = 14;
        context.Update();
        Assert.True(readCount > readsAfterSwitch);
        Assert.Equal("14 / 3 / second", document["output"].TextContent);

        Assert.True(firstItem.TrySetValue("updated"));
        document["edit"].Click();
        context.Update();
        Assert.Equal((8, "first"), (first.Score, first.Items[0]));
        Assert.Equal((24, "updated"), (second.Score, second.Items[0]));
        Assert.Equal("24 / 3 / updated", document["output"].TextContent);
    }

    [Fact]
    public void StructureGetterPreservesTheLastPublishedRootAfterAFailedRefresh()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-selection-failure", 200, 80);
        using var model = context.CreateDataModel("model");
        Assert.Throws<ArgumentNullException>(() => model.BindStructureFunc<Selection>("selection", null!, ConfigureSelection));
        Selection? current = null;
        var failure = new InvalidOperationException("The selected object could not be read.");
        bool throwOnRead = false;
        Selection ReadSelection() => throwOnRead ? throw failure : current!;
        Assert.Throws<ArgumentException>(() => model.BindStructureFunc("selection", ReadSelection, ConfigureSelection));
        Assert.Null(model.Variable("selection").GetDefinition());

        var first = new Selection(7, ["first"]);
        var second = new Selection(12, ["second", "extra"]);
        current = first;
        model.BindStructureFunc("selection", ReadSelection, ConfigureSelection);
        var score = model.Variable("selection").Member("score");
        context.Update();
        current = null;
        Assert.Throws<ArgumentException>(() => model.DirtyVariable("selection"));
        throwOnRead = true;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => model.DirtyVariable("selection")));
        Assert.False(model.IsDirty("selection"));
        Assert.True(score.TryGetValue(out var retained));
        Assert.Equal(7d, retained);

        current = first;
        throwOnRead = false;
        first.Score = 8;
        Assert.True(model.IsDirty("selection"));
        context.Update();
        Assert.True(score.TryGetValue(out var stillObserved));
        Assert.Equal(8d, stillObserved);

        current = second;
        model.DirtyVariable("selection");
        context.Update();
        Assert.True(score.TryGetValue(out var replacement));
        Assert.Equal(12d, replacement);
    }

    private static void ConfigureSelection(RmlStructure<Selection> schema) => schema
        .Member("score", item => item.Score, (item, value) => item.Score = value)
        .Collection("items", item => item.Items);

    private sealed class Selection(int score, string[] items) : RmlObservableObject
    {
        private int _score = score;
        public int Score
        {
            get => _score;
            set => SetProperty(ref _score, value);
        }

        public ObservableCollection<string> Items { get; } = new(items);
    }
}
