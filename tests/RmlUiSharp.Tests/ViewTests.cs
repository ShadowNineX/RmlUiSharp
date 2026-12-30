using System.ComponentModel;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed partial class ViewTests
{
    private const string Markup = """
        <rml><body data-model="player"><p id="output">{{name}} {{score}}</p>
        <input id="input" type="text" data-value="name"/>
        <button id="add">Add</button></body></rml>
        """;

    [RmlModel("player")]
    private sealed partial class Player
    {
        [RmlBind("name")] public partial string PlayerName { get; set; } = "Miles";
        [RmlBind] public partial int Score { get; private set; }
        [RmlBind] public partial bool Ready { get; set; }
        [RmlBind] public partial float Speed { get; set; } = 1.25f;
        [RmlBind] public partial double Fuel { get; init; }
        [RmlBind] public partial string? Alias { get; set; }
        [RmlOn("click", "#add")] public void Add() => Score++;
    }

    [Theory]
    [InlineData("path")]
    [InlineData("file")]
    [InlineData("stream")]
    [InlineData("string")]
    [InlineData("bytes")]
    [InlineData("memory")]
    [InlineData("span")]
    public void OneViewOwnsLivePropertiesEventsAndDocument(string source)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(Markup);
        var opened = 0;
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            if (!path.EndsWith("menu.rml", StringComparison.Ordinal)) return null;
            opened++;
            return new MemoryStream(bytes);
        }).Build();
        using var context = ui.CreateContext("game", 320, 240);
        using var stream = new MemoryStream(bytes);
        var player = new Player { Fuel = 42 };
        var changes = new List<string?>();
        ((INotifyPropertyChanged)player).PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        using var view = source switch
        {
            "path" => context.LoadView("menu.rml", player),
            "file" => context.LoadView(new FileInfo("menu.rml"), player),
            "stream" => context.LoadView(stream, player, "menu.rml"),
            "string" => context.LoadViewFromMemory(Markup, player),
            "bytes" => context.LoadViewFromMemory(bytes, player),
            "memory" => context.LoadViewFromMemory(bytes.AsMemory(), player),
            "span" => context.LoadViewFromMemory(bytes.AsSpan(), player),
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };
        Assert.Same(player, view.ViewModel);
        Assert.Same(view, view.Show());
        context.Update();
        Assert.Equal("Miles 0", view.Document["output"].TextContent);
        Assert.Equal(source is "path" or "file" ? 1 : 0, opened);
        Assert.True(stream.CanRead);
        player.PlayerName = "Miles";
        Assert.Empty(changes);
        player.PlayerName = "Pip";
        view.Document["add"].Click();
        context.Update();
        Assert.Equal("Pip 1", view.Document["output"].TextContent);
        Assert.Equal([nameof(Player.PlayerName), nameof(Player.Score)], changes);
        view.Document["input"].Focus();
        context.TextInput("z");
        Assert.Contains('z', player.PlayerName);
        Assert.Same(view, view.Hide());
        Assert.False(view.Document.IsVisible);
        view.Dispose();
        Assert.True(view.Document.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => view.Show());
        using var again = context.LoadViewFromMemory(Markup, player).Show();
        Assert.Equal(1, context.DocumentCount);
    }

    [Fact]
    public void ShowFlagsControlModalStateAndFocusWhileTheViewStaysBound()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("game", 320, 240);
        using var previous = context.LoadDocumentFromMemory("<rml><body><input id='prior'/></body></rml>").Show();
        using var view = context.LoadViewFromMemory(Markup, new Player());
        context.Update();
        previous["prior"].Focus();

        Assert.Same(view, view.Show(RmlModalFlag.None, RmlFocusFlag.None, RmlScrollFlag.None));
        Assert.True(view.Document.IsVisible);
        Assert.Equal("prior", context.FocusElement?.ElementId);

        Assert.Same(view, view.Show(RmlModalFlag.Modal, RmlFocusFlag.Document));
        Assert.True(view.Document.IsModal);
        Assert.Same(view.Document, context.FocusElement?.OwnerDocument);
        view.Document["add"].Click();
        context.Update();
        Assert.Equal(1, view.ViewModel.Score);
        Assert.Equal("Miles 1", view.Document["output"].TextContent);

        Assert.Same(view, view.Show(default));
        Assert.False(view.Document.IsModal);
    }

    [Fact]
    public void FailedLoadAndBindingFreeModelNamesAndDocuments()
    {
        using var ui = RmlUi.CreateBuilder().WithFileInterface(_ => null).Build();
        using var context = ui.CreateContext("game", 320, 240);
        var player = new Player();
        Assert.Throws<RmlException>(() => context.LoadView("missing.rml", player));
        Assert.Throws<InvalidOperationException>(() => context.LoadViewFromMemory("<rml><body/></rml>", player));
        Assert.Equal(0, context.DocumentCount);
        using var view = context.LoadViewFromMemory(Markup, player);
        Assert.Throws<RmlException>(() => context.LoadViewFromMemory(Markup, player));
        context.Dispose();
        view.Dispose();
        Assert.True(view.Document.IsDisposed);
    }

    [RmlModel("generic")]
    private sealed partial class Generic<T> : RmlObservableObject where T : class
    {
        [RmlBind] public partial int @event { get; set; }
        [RmlBind] public int Manual { get; set => SetProperty(ref field, value); }
    }

    [Fact]
    public void GeneratedPropertiesCoexistWithCustomSettersAndExplicitBaseTypes()
    {
        var model = new Generic<string>();
        var changes = new List<string?>();
        model.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        model.@event = 9;
        model.Manual = 1;
        model.Manual = 1;
        Assert.Equal(["event", "Manual"], changes);
    }
}
