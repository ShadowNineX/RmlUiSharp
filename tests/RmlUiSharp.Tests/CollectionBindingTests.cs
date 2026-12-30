using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed partial class CollectionBindingTests
{
    [Fact]
    public void NamedRootRefreshAlsoRefreshesManagedCollectionStorage()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("named-dirty", 240, 100);
        var names = new List<string> { "Alpha" };
        using var model = context.CreateDataModel("menu").Bind("names", names);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model='menu'><p id='count'>{{names.size}}</p></body></rml>
            """).Show();
        context.Update();
        Assert.Equal("1", document["count"].TextContent);

        names.Add("Beta");
        Assert.True(context.DirtyDataModelVariable("menu", "names"));
        Assert.True(model.IsDirty("names"));
        Assert.True(context.IsDataModelVariableDirty("menu", "names"));
        context.Update();
        Assert.Equal("2", document["count"].TextContent);
        Assert.False(context.IsDataModelVariableDirty("menu", "names"));
    }

    [RmlModel("menu")]
    private sealed partial class Menu
    {
        [RmlBind("items")] public partial ObservableCollection<string>? Options { get; set; } = ["Fly", "Land"];
        [RmlBind] public ObservableCollection<int> Scores { get; } = [2, 4];
        [RmlBind] public partial bool[] Flags { get; set; } = [false];
        [RmlBind] public IReadOnlyList<float> Fuel { get; } = new List<float> { 1.5f };
        [RmlBind] public List<double> Prices { get; } = [5.5];
    }

    [Fact]
    public void DataForTracksReplacementInsertionRemovalAndItemChanges()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 320, 200);
        var menu = new Menu();
        using var model = context.CreateDataModel(menu);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="menu">
              <p id="count">{{items.size}}</p>
              <p id="options"><span data-for="choice : items">{{choice}}!</span></p>
            </body></rml>
            """).Show();
        void Check(string expected, int count)
        {
            context.Update();
            Assert.Equal(count.ToString(), document["count"].TextContent);
            Assert.Equal(expected, document["options"].TextContent);
            Assert.False(model.IsDirty("items"));
        }
        Check("Fly!Land!", 2);
        var original = menu.Options!;
        original.Insert(1, "Turn");
        Assert.True(model.IsDirty("items"));
        Check("Fly!Turn!Land!", 3);
        original.RemoveAt(0);
        original[1] = "Climb";
        Check("Turn!Climb!", 2);
        menu.Options = ["Test"];
        Check("Test!", 1);
        original.Clear();
        Assert.False(model.IsDirty("items"));
        menu.Options.Clear();
        Check("", 0);
        menu.Options.Add("Míles");
        Check("Míles!", 1);
        menu.Options = null;
        Check("", 0);
    }

    [Fact]
    public void IndexAssignmentsReachWritableCollectionsWithTheDeclaredElementType()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 320, 200);
        var menu = new Menu();
        using var view = context.LoadViewFromMemory("""
            <rml><body data-model="menu">
              <p id="values">{{scores[1]}} {{items[0]}}</p>
              <div data-alias-score="scores[1]" data-alias-choice="items[0]" data-alias-ready="flags[0]"
                   data-alias-level="fuel[0]" data-alias-price="prices[0]">
                <button id="set" data-event-click="score = 9; choice = 'Taxi'; ready = true; level = 2.5; price = 8.25"/>
                <button id="fraction" data-event-click="score = 0.1"/>
              </div>
            </body></rml>
            """, menu).Show();
        context.Update();
        Assert.Equal("4 Fly", view.Document["values"].TextContent);
        view.Document["set"].Click();
        context.Update();
        Assert.Equal("9 Taxi", view.Document["values"].TextContent);
        Assert.Equal(9, menu.Scores[1]);
        Assert.Equal("Taxi", menu.Options![0]);
        Assert.True(menu.Flags[0]);
        Assert.Equal(2.5f, menu.Fuel[0]);
        Assert.Equal(8.25, menu.Prices[0]);
        Assert.Throws<OverflowException>(() => view.Document["fraction"].Click());
        Assert.Equal(9, menu.Scores[1]);
    }

    private sealed class TrackedList : List<int>, INotifyCollectionChanged
    {
        public event NotifyCollectionChangedEventHandler? CollectionChanged;
        public bool IsObserved => CollectionChanged is not null;
    }

    private sealed class ThrowingMenu
    {
        public bool Fail { get; set; }
        public TrackedList Items { get; } = [1];
        [RmlBind] public TrackedList Numbers => Fail ? throw new FormatException("list getter") : Items;
    }

    [Fact]
    public void FailedRegistrationAndRemovalReleaseCollectionSubscriptions()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 320, 200);
        var menu = new ThrowingMenu { Fail = true };
        Assert.Throws<FormatException>(() => context.CreateDataModel("menu", menu));
        menu.Fail = false;
        using var model = context.CreateDataModel("menu", menu);
        Assert.True(menu.Items.IsObserved);
        menu.Fail = true;
        Assert.Throws<FormatException>(() => model.DirtyAll());
        menu.Fail = false;
        model.DirtyAll();
        var duplicate = new TrackedList();
        Assert.Throws<RmlException>(() => model.Bind("numbers", duplicate));
        Assert.False(duplicate.IsObserved);
        model.Dispose();
        Assert.False(menu.Items.IsObserved);
        using var another = context.CreateDataModel("menu").Bind("numbers", menu.Items);
        Assert.True(menu.Items.IsObserved);
        context.Dispose();
        Assert.False(menu.Items.IsObserved);
    }

    [Fact]
    public void FluentCollectionsSupportPlainListsArraysAndReadOnlyValues()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 320, 200);
        var names = new List<string> { "Alpha" };
        var fixedList = new[] { "One" };
        var values = new ObservableCollection<int> { 41 };
        using var model = context.CreateDataModel("menu")
            .Bind("names", names).Bind("values", values).Bind("fixed_list", fixedList)
            .Bind("read_only", Array.AsReadOnly(new[] { "original" })).Bind("scalar", "ok");
        Assert.Throws<RmlException>(() => model.Bind("names", "other"));
        Assert.Throws<RmlException>(() => model.Bind("names", values));
        Assert.Throws<RmlException>(() => model.Bind("scalar", values));
        Assert.Throws<ArgumentNullException>(() => model.Bind<int>("none", null!));
        Assert.Throws<NotSupportedException>(() => model.Bind("unsupported", new decimal[] { 1 }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="menu">
              <p id="output">{{names.size}} {{fixed_list[0]}} {{values[0]}} {{read_only[0]}}</p>
              <div data-alias-first="fixed_list[0]" data-alias-locked="read_only[0]">
                <button id="edit" data-event-click="first = 'Two'; locked = 'changed'"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("1 One 41 original", document["output"].TextContent);
        values[0]++;
        names.Add("Beta");
        model.DirtyVariable("names");
        context.Update();
        Assert.Equal("2 One 42 original", document["output"].TextContent);
        document["edit"].Click();
        names.Clear();
        model.DirtyAll();
        context.Update();
        Assert.Equal("0 Two 42 original", document["output"].TextContent);
        Assert.Equal("Two", fixedList[0]);
        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => model.Bind("again", values));
        using var another = context.CreateDataModel("menu").Bind("names", names);
    }
}
