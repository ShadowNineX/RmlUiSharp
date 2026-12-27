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
}
