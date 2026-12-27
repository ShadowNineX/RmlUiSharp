using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed partial class RowBindingTests
{
    [RmlModel("team")]
    private sealed partial class Team
    {
        [RmlBind("players")] public partial ObservableCollection<Player>? Players { get; set; } = [];
        [RmlBind, RmlRowType<Player>] public IReadOnlyList<Player> Reserves { get; } = [new() { Name = "Reserve" }];
    }

    private sealed partial class Player
    {
        [RmlBind("name")] public partial string Name { get; set; } = "";
        [RmlBind] public partial int Score { get; set; }
        [RmlBind] public partial double Fuel { get; set; }
        [RmlBind] public partial float Speed { get; set; }
        [RmlBind] public partial bool Ready { get; set; }
        [RmlBind] public partial int Locked { get; private set; }
        [RmlBind] public partial string Code { get; init; } = "fixed";
    }

    [Fact]
    public void RowsTrackItemAndCollectionChangesIncludingRepeatedObjects()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("rows-list", 320, 200);
        var first = new Player { Name = "Tails" };
        var second = new Player { Name = "Sonic" };
        var team = new Team { Players = [first, second, first] };
        using var model = context.CreateDataModel(team);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="team">
              <p id="count">{{players.size}}</p>
              <p id="first">{{players[0].name}}</p>
              <p id="rows"><span data-for="player : players">{{player.name}}!</span></p>
              <p id="reserve">{{reserves[0].name}}</p>
            </body></rml>
            """).Show();
        void Check(string names, string firstName, int count)
        {
            context.Update();
            Assert.Equal(names, document["rows"].TextContent);
            Assert.Equal(firstName, document["first"].TextContent);
            Assert.Equal(count.ToString(), document["count"].TextContent);
            Assert.Equal("Reserve", document["reserve"].TextContent);
        }
        Check("Tails!Sonic!Tails!", "Tails", 3);
        first.Name = "Miles";
        Assert.True(model.IsDirty("players"));
        Check("Miles!Sonic!Miles!", "Miles", 3);
        team.Players!.Move(1, 0);
        Check("Sonic!Miles!Miles!", "Sonic", 3);
        team.Players.RemoveAt(1);
        first.Name = "Fox";
        Check("Sonic!Fox!", "Sonic", 2);
        team.Players[0] = new Player { Name = "Amy" };
        Check("Amy!Fox!", "Amy", 2);
        var old = team.Players;
        team.Players = [new() { Name = "Knuckles" }];
        Check("Knuckles!", "Knuckles", 1);
        old.Clear();
        first.Name = "Unused";
        Assert.False(model.IsDirty("players"));
        team.Players.Clear();
        context.Update();
        Assert.Equal("", document["rows"].TextContent);
        Assert.Equal("0", document["count"].TextContent);
        team.Players = null;
        context.Update();
        Assert.Equal("", document["rows"].TextContent);
        Assert.Equal("0", document["count"].TextContent);
    }

    [Fact]
    public void RowAliasesWriteSupportedScalarTypesButRespectReadOnlyProperties()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("rows-write", 320, 200);
        var player = new Player { Name = "Tails", Score = 2, Fuel = 1.5, Speed = 1.25f, Code = "fixed" };
        using var model = context.CreateDataModel("team").BindRows("players", new List<Player> { player });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="team">
              <p id="name">{{players[0].name}}</p>
              <div data-alias-player="players[0]">
                <button id="edit" data-event-click="player.name = 'Miles'; player.score = 9; player.fuel = 3.25; player.speed = 2.5; player.ready = true"/>
                <button id="readonly" data-event-click="player.locked = 7; player.code = 'changed'"/>
                <button id="fraction" data-event-click="player.score = 1.5"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("Tails", document["name"].TextContent);
        document["edit"].Click();
        context.Update();
        Assert.Equal("Miles", document["name"].TextContent);
        Assert.Equal("Miles", player.Name);
        Assert.Equal(9, player.Score);
        Assert.Equal(3.25, player.Fuel);
        Assert.Equal(2.5f, player.Speed);
        Assert.True(player.Ready);
        document["readonly"].Click();
        Assert.Equal(0, player.Locked);
        Assert.Equal("fixed", player.Code);
        Assert.Throws<OverflowException>(() => document["fraction"].Click());
        Assert.Equal(9, player.Score);
    }

    private sealed class TrackedRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        [RmlBind] public string Name { get; set; } = "row";
        public bool IsObserved => PropertyChanged is not null;
        public void Notify() => PropertyChanged?.Invoke(this, new(nameof(Name)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RowSubscriptionsFollowMembershipAndOwnerLifetime(bool disposeContext)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("rows-lifetime", 320, 200);
        var first = new TrackedRow();
        var second = new TrackedRow();
        var rows = new ObservableCollection<TrackedRow> { first, first, second };
        using var model = context.CreateDataModel("team").BindRows("players", rows);
        Assert.True(first.IsObserved);
        Assert.True(second.IsObserved);
        rows.RemoveAt(0);
        model.IsDirty("players");
        Assert.True(first.IsObserved);
        rows.Remove(first);
        model.IsDirty("players");
        Assert.False(first.IsObserved);
        Assert.True(second.IsObserved);
        if (disposeContext) context.Dispose(); else model.Dispose();
        Assert.False(second.IsObserved);
        first.Notify();
        second.Notify();
    }

    private sealed class ObservedList(Player player) : IReadOnlyList<Player>, INotifyCollectionChanged
    {
        public int Reads { get; private set; }
        public Player this[int index]
        {
            get
            {
                if (index != 0) throw new ArgumentOutOfRangeException(nameof(index));
                Reads++;
                return player;
            }
        }
        public int Count => 1;
        public IEnumerator<Player> GetEnumerator() { yield return player; }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        public event NotifyCollectionChangedEventHandler? CollectionChanged;
        public void Reset() => CollectionChanged?.Invoke(this, new(NotifyCollectionChangedAction.Reset));
    }

    [Fact]
    public void AnObservedRowChangeDoesNotRescanTheCollectionForSubscriptions()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("rows-observable", 100, 100);
        var player = new Player();
        var rows = new ObservedList(player);
        using var model = context.CreateDataModel("team").BindRows("players", rows);
        Assert.Equal(1, rows.Reads);
        player.Score++;
        Assert.True(model.IsDirty("players"));
        Assert.Equal(1, rows.Reads);
        rows.Reset();
        Assert.True(model.IsDirty("players"));
        Assert.Equal(2, rows.Reads);
    }

    [Fact]
    public void InvalidReplacementCanBeCorrectedBeforeRetryingTheUpdate()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("rows-recover", 100, 100);
        var team = new Team { Players = [new() { Name = "First" }] };
        using var view = context.LoadViewFromMemory("<rml><body data-model='team'><p id='text'>{{players[0].name}}</p></body></rml>", team).Show();
        context.Update();
        Assert.Equal("First", view.Document["text"].TextContent);
        team.Players = [null!];
        Assert.Throws<ArgumentException>(() => context.Update());
        team.Players[0] = new() { Name = "Fixed" };
        context.Update();
        Assert.Equal("Fixed", view.Document["text"].TextContent);
        team.Players[0].Name = "Live";
        context.Update();
        Assert.Equal("Live", view.Document["text"].TextContent);
    }

    private sealed class WrongRowType
    {
        [RmlBind, RmlRowType<Player>] public string[] Names { get; } = [];
    }

    [Fact]
    public void ExplicitMetadataMustMatchTheDeclaredPropertyType()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("rows-bad-type", 100, 100);
        Assert.Throws<ArgumentException>(() => context.CreateDataModel("team", new WrongRowType()));
        Assert.Null(context.GetDataModel("team"));
    }

    private sealed class EmptyRow { public string Name => "unused"; }
    private sealed class DuplicateRow { [RmlBind("same")] public int A => 1; [RmlBind("same")] public int B => 2; }
    private sealed class NestedRow { [RmlBind] public List<int> Values { get; } = [1]; }

    [Fact]
    public void InvalidRowsAndDuplicateVariablesDoNotPoisonTheModel()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("rows-invalid", 320, 200);
        using var model = context.CreateDataModel("team").Bind("taken", "scalar");
        Assert.Throws<ArgumentException>(() => model.BindRows("empty_schema", new List<EmptyRow>()));
        Assert.Throws<ArgumentException>(() => model.BindRows("duplicate_schema", new List<DuplicateRow>()));
        Assert.Throws<NotSupportedException>(() => model.BindRows("nested", new List<NestedRow>()));
        Assert.Throws<ArgumentException>(() => model.BindRows("null_row", new List<Player> { null! }));
        Assert.Throws<RmlException>(() => model.BindRows("taken", new List<Player>()));
        var rows = new ObservableCollection<Player>();
        Assert.Same(model, model.BindRows("valid", rows));
        using var document = context.LoadDocumentFromMemory("<rml><body data-model='team'><p id='count'>{{valid.size}}</p></body></rml>").Show();
        context.Update();
        Assert.Equal("0", document["count"].TextContent);
        rows.Add(new Player { Name = "ok" });
        context.Update();
        Assert.Equal("1", document["count"].TextContent);
    }
}
