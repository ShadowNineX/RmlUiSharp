using System.ComponentModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class AttributedDataModelTests
{
    [RmlModel("player")]
    private sealed class Player : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        [RmlBind("name")] public string Text { get; set; } = "Pilot";
        [RmlBind] public bool Ready { get; set; }
        [RmlBind] public float Fuel { get; set; } = 1.5f;
        [RmlBind] public double Speed { get; set; }
        [RmlBind] public string DisplayName => $"Pilot {Text}";
        [RmlBind] public string Identifier { get; init; } = "abc";
        public string Secret { get; set; } = "local";
        [RmlBind] public int Score
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(Score)));
            }
        }
        public void Refresh() => PropertyChanged?.Invoke(this, new(null));
        public bool IsObserved => PropertyChanged is not null;
    }

    [Fact]
    public void LivePropertiesUseNativeGettersSettersAndNotifications()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("main", 320, 240);
        var player = new Player { Score = 2 };
        using var model = context.CreateDataModel(player).Bind("extra", "fluent");
        Assert.True(player.IsObserved);
        Assert.Equal("player", model.Name);
        Assert.Equal("Pilot Pilot", model.GetString("display_name"));
        Assert.Throws<RmlException>(() => model.GetString("secret"));
        Assert.Throws<RmlException>(() => model.Set("display_name", "no"));
        Assert.Throws<RmlException>(() => model.Set("identifier", "no"));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="player"><p id="out">{{name}} {{score}} {{extra}}</p>
              <input id="field" type="text" data-value="name"/>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Contains("Pilot 2 fluent", document["out"].InnerRml);
        player.Score = 45;
        Assert.True(model.IsDirty("score"));
        context.Update();
        Assert.False(model.IsDirty("score"));
        Assert.Contains("45", document["out"].InnerRml);
        player.Text = "New";
        Assert.Equal("New", model.GetString("name"));
        Assert.Same(model, model.DirtyVariable("name"));
        context.Update();
        Assert.Contains("New", document["out"].InnerRml);
        document["field"].Focus();
        context.TextInput("z");
        Assert.Contains('z', player.Text);
        Assert.Equal(player.Text, model.GetString("name"));
        model.Set("name", "Míles").Set("score", 42).Set("ready", true).Set("fuel", 2.5).Set("speed", 3.125);
        Assert.Equal("Míles", player.Text);
        Assert.Equal(42, player.Score);
        Assert.True(player.Ready);
        Assert.Equal(2.5f, player.Fuel);
        Assert.Equal(3.125, player.Speed);
        Assert.True(model.GetBoolean("ready"));
        Assert.Equal(2.5, model.GetNumber("fuel"));
        Assert.Equal(3.125, model.GetNumber("speed"));
        Assert.Throws<OverflowException>(() => model.Set("score", 3.5));
        Assert.Throws<OverflowException>(() => model.Set("fuel", double.MaxValue));
        Assert.Equal(42, model.GetNumber("score"));
        Assert.Throws<RmlException>(() => model.DirtyVariable("missing"));
        player.Refresh();
        Assert.True(model.IsDirty("display_name"));
        model.Dispose();
        Assert.False(player.IsObserved);
        Assert.Throws<ObjectDisposedException>(() => model.DirtyVariable("score"));
    }

    private sealed class Duplicate
    {
        [RmlBind("same")] public string A => "";
        [RmlBind("same")] public string B => "";
    }

    private sealed class Unsupported { [RmlBind] public DateTime Time => default; }
    private sealed class BadName { [RmlBind("invalid name")] public string Value => ""; }
    private sealed class Broken
    {
        [RmlBind] public string Text
        {
            get => throw new FormatException("getter");
            set => throw new FormatException("setter");
        }
    }

    [Fact]
    public void ValidationAndCallbackFailuresLeaveTheContextUsable()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("main", 320, 240);
        Assert.Throws<ArgumentException>(() => context.CreateDataModel(new Broken()));
        Assert.Throws<ArgumentException>(() => context.CreateDataModel("model", new object()));
        Assert.Throws<ArgumentException>(() => context.CreateDataModel("model", new Duplicate()));
        Assert.Throws<NotSupportedException>(() => context.CreateDataModel("model", new Unsupported()));
        Assert.Throws<RmlException>(() => context.CreateDataModel("model", new BadName()));
        using var model = context.CreateDataModel("model", new Broken());
        Assert.Equal("getter", Assert.Throws<FormatException>(() => model.GetString("text")).Message);
        Assert.Equal("setter", Assert.Throws<FormatException>(() => model.Set("text", "value")).Message);
        Assert.Equal("works", model.Bind("ok", "works").GetString("ok"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RemovingOwnerUnsubscribesFromViewModel(bool removeContext)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("main", 320, 240);
        var player = new Player();
        using var model = context.CreateDataModel("instance", player);
        Assert.Equal("instance", model.Name);
        if (removeContext) context.Dispose();
        else ui.Dispose();
        Assert.True(model.IsDisposed);
        Assert.False(player.IsObserved);
        player.Refresh();
    }
}
