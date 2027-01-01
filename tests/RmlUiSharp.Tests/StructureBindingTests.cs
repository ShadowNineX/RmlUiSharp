using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StructureBindingTests
{
    private sealed class Player : INotifyPropertyChanged
    {
        private string _name = "Miles";
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Name { get => _name; set { _name = value; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
        public bool Observed => PropertyChanged is not null;
        public int Score { get; set; }
        public IReadOnlyList<int>? Scores { get; set; } = new ObservableCollection<int> { 2, 4 };
        public IReadOnlyList<string> Labels { get; } = new List<string> { "fixed" }.AsReadOnly();
    }

    private sealed class Group
    {
        public ObservableCollection<Player> Players { get; } = [];
    }

    private sealed class Team : RmlObservableObject
    {
        private Player _captain = new();
        public Player Captain { get => _captain; set => SetProperty(ref _captain, value); }
        public ObservableCollection<Group> Groups { get; } = [];
    }

    private static void ConfigurePlayer(RmlStructure<Player> player) => player
        .Member("name", value => value.Name, (value, name) => value.Name = name)
        .Member("score", value => value.Score)
        .Collection("scores", value => value.Scores)
        .Collection("labels", value => value.Labels);

    private static void ConfigureTeam(RmlStructure<Team> team) => team
        .Structure("captain", value => value.Captain, ConfigurePlayer)
        .Collection("groups", value => value.Groups, group => group
            .Collection("players", value => value.Players, ConfigurePlayer));

    [Fact]
    public void StructureMemberNamesRejectMalformedUtf16WithoutClaimingTheReplacementCharacter()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-member-names", 100, 100);
        using var model = context.CreateDataModel("team");
        var player = new Player { Score = 7 };
        var row = model.Variable("player");
        const string replacementCharacter = "\ufffd";

        Assert.Throws<EncoderFallbackException>(() => model.BindStructure("player", player,
            schema => schema.Member("\ud800", value => value.Score)));
        Assert.Null(row.GetDefinition());

        model.BindStructure("player", player, schema =>
        {
            Assert.Throws<EncoderFallbackException>(() => schema.Member("\udfff", value => value.Score));
            schema.Member(replacementCharacter, value => value.Name);
        });

        var definition = Assert.IsType<RmlDataVariableDefinition>(row.GetDefinition());
        Assert.Equal(replacementCharacter, Assert.Single(definition.MemberNames));
        Assert.True(row.Member(replacementCharacter).TryGetValue(out var value));
        Assert.Equal("Miles", value);
    }

    [Fact]
    public void NestedStructuresAndCollectionsUseNativeAddressesAndTrackChanges()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-tree", 320, 200);
        var first = new Player { Name = "Amy", Score = 3 };
        var second = new Player { Name = "Sonic", Score = 7 };
        var team = new Team();
        team.Groups.Add(new());
        team.Groups[0].Players.Add(first);
        team.Groups.Add(new());
        team.Groups[1].Players.Add(second);
        using var model = context.CreateDataModel("team").BindStructure("team_data", team, ConfigureTeam);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="team">
              <p id="captain">{{team_data.captain.name}}</p>
              <p id="count">{{team_data.groups[1].players.size}}</p>
              <p id="score">{{team_data.groups[1].players[0].scores[1]}}</p>
              <p id="score-count">{{team_data.groups[1].players[0].scores.size}}</p>
              <div id="rows"><div data-for="group : team_data.groups">
                <span data-for="player : group.players">{{player.name}}!</span>
              </div></div>
              <div data-alias-selected="team_data.groups[1].players[0]">
                <button id="edit" data-event-click="selected.name = 'Shadow'; selected.score = 99"/>
              </div>
              <div data-alias-entry="team_data.groups[1].players[0].scores[1]">
                <button id="edit-score" data-event-click="entry = 10"/>
              </div>
              <div data-alias-label="team_data.groups[1].players[0].labels[0]">
                <button id="edit-label" data-event-click="label = 'changed'"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("Miles", document["captain"].TextContent);
        Assert.Equal("1", document["count"].TextContent);
        Assert.Equal("4", document["score"].TextContent);
        Assert.Equal("Amy!Sonic!", document["rows"].TextContent);
        document["edit"].Click();
        document["edit-score"].Click();
        document["edit-label"].Click();
        context.Update();
        Assert.Equal("Shadow", second.Name);
        Assert.Equal(7, second.Score);
        Assert.Equal(10, second.Scores![1]);
        Assert.Equal("fixed", second.Labels[0]);
        Assert.Equal("10", document["score"].TextContent);
        Assert.Equal("Amy!Shadow!", document["rows"].TextContent);

        first.Name = "Knuckles";
        team.Groups[1].Players.Add(new() { Name = "Tails" });
        team.Captain = new() { Name = "New captain" };
        context.Update();
        Assert.Equal("New captain", document["captain"].TextContent);
        Assert.Equal("2", document["count"].TextContent);
        Assert.Equal("Knuckles!Shadow!Tails!", document["rows"].TextContent);
        team.Groups[0].Players.Clear();
        ((ObservableCollection<int>)second.Scores).Insert(0, 99);
        context.Update();
        Assert.Equal("2", document["score"].TextContent);
        Assert.Equal("Shadow!Tails!", document["rows"].TextContent);
        second.Scores = null;
        model.DirtyVariable("team_data");
        context.Update();
        Assert.Equal("0", document["score-count"].TextContent);
    }

    [Fact]
    public void ReplacingAndRemovingObjectsDetachesSubscriptionsIncludingRepeatedReferences()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-lifetime", 100, 100);
        var team = new Team();
        var original = team.Captain;
        team.Groups.Add(new());
        team.Groups[0].Players.Add(original);
        team.Groups[0].Players.Add(original);
        using var model = context.CreateDataModel("team").BindStructure("data", team, ConfigureTeam);
        Assert.True(original.Observed);
        team.Captain = new();
        team.Groups[0].Players.RemoveAt(0);
        model.IsDirty("data");
        Assert.True(original.Observed);
        team.Groups[0].Players.Clear();
        model.IsDirty("data");
        Assert.False(original.Observed);
        Assert.True(team.Captain.Observed);
        context.Dispose();
        Assert.False(team.Captain.Observed);
    }

    [Fact]
    public void FailedRefreshKeepsSubscriptionsAndCanBeRetried()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-retry", 100, 100);
        var team = new Team();
        var original = team.Captain;
        using var model = context.CreateDataModel("team").BindStructure("data", team, ConfigureTeam);
        team.Captain = null!;
        Assert.Throws<ArgumentException>(() => context.Update());
        Assert.True(original.Observed);
        team.Captain = new() { Name = "Recovered" };
        context.Update();
        Assert.False(original.Observed);
        Assert.True(team.Captain.Observed);
    }

    [Fact]
    public void InvalidSchemaOrDuplicateRootDoesNotPoisonExistingModel()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-invalid", 100, 100);
        var team = new Team();
        using var model = context.CreateDataModel("team");
        Assert.Throws<ArgumentException>(() => model.BindStructure("data", team, _ => { }));
        Assert.Throws<ArgumentException>(() => model.BindStructure("data", team,
            value => value.Member("name", _ => "a").Member("name", _ => "b")));
        Assert.Throws<NotSupportedException>(() => model.BindStructure("data", team,
            value => value.Member("bad", _ => DateTime.UnixEpoch)));
        Assert.False(team.Captain.Observed);
        model.BindStructure("data", team, ConfigureTeam);
        var other = new Team();
        Assert.Throws<RmlException>(() => model.BindStructure("data", other, ConfigureTeam));
        Assert.False(other.Captain.Observed);
        Assert.True(team.Captain.Observed);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body data-model='team'><p id='text'>{{data.captain.name}}</p></body></rml>").Show();
        context.Update();
        Assert.Equal("Miles", document["text"].TextContent);
    }

    [Fact]
    public void RootCollectionSupportsNestedArraysAndEmptyCollections()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-array-root", 100, 100);
        var players = new ObservableCollection<Player>();
        using var model = context.CreateDataModel("team").BindStructures("players", players, ConfigurePlayer);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="team"><p id="count">{{players.size}}</p>
              <p id="names"><span data-for="player : players">{{player.name}}:{{player.scores.size}};</span></p>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("0", document["count"].TextContent);
        Assert.Equal("", document["names"].TextContent);
        players.Add(new() { Name = "First", Scores = null });
        players.Add(new() { Name = "Second", Scores = new ObservableCollection<int> { 1 } });
        context.Update();
        Assert.Equal("2", document["count"].TextContent);
        Assert.Equal("First:0;Second:1;", document["names"].TextContent);
        players.Move(1, 0);
        ((ObservableCollection<int>)players[0].Scores!).Add(2);
        context.Update();
        Assert.Equal("Second:2;First:0;", document["names"].TextContent);
        players.Clear();
        context.Update();
        Assert.Equal("0", document["count"].TextContent);
        Assert.Equal("", document["names"].TextContent);
    }

    [Fact]
    public void BoundSchemaCannotBeChanged()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-sealed", 100, 100);
        var team = new Team();
        RmlStructure<Team>? schema = null;
        using var model = context.CreateDataModel("team").BindStructure("data", team, value =>
        {
            schema = value;
            ConfigureTeam(value);
        });
        Assert.Throws<InvalidOperationException>(() => schema!.Member("more", _ => 1));
    }
}
