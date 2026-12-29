using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class JaggedScalarListTests
{
    [Fact]
    public void JaggedListsExposeNativeSizesAndWriteOnlyMutableCells()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("jagged-cells", 240, 100);
        var editable = new[] { 4, 8 };
        var locked = Array.AsReadOnly(new[] { 12 });
        IReadOnlyList<int>?[] scores = [editable, locked, null];
        using var model = context.CreateDataModel("jagged_cells").BindLists("scores", scores);
        var root = model.Variable("scores");
        Assert.Equal(RmlDataVariableKind.Array, root.GetDefinition()?.Kind);
        Assert.Equal(RmlDataVariableKind.Array, root.At(0).GetDefinition()?.Kind);
        Assert.Equal(3, root.GetArraySize());
        Assert.Equal(2, root.At(0).GetArraySize());
        Assert.Equal(1, root.At(1).GetArraySize());
        Assert.Equal(0, root.At(2).GetArraySize());
        Assert.False(root.At(2).At(0).TryGetValue(out _));
        Assert.False(root.At(1).At(0).TrySetValue(25));
        Assert.Equal(12, locked[0]);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="jagged_cells">
              <p id="output">{{scores[0][1]}}/{{scores[1][0]}}/{{scores[2].size}}</p>
              <div id="cells"><div data-for="row : scores"><span data-for="cell : row">{{cell}}!</span></div></div>
              <div data-alias-edit="scores[0][1]">
                <button id="write" data-event-click="edit = 29"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("8/12/0", document["output"].TextContent);
        Assert.Equal("4!8!12!", document["cells"].TextContent);
        document["write"].Click();
        context.Update();
        Assert.Equal(29, editable[1]);
        Assert.Equal("29/12/0", document["output"].TextContent);
        Assert.Equal("4!29!12!", document["cells"].TextContent);
    }

    [Fact]
    public void JaggedListsRefreshBothObservableLevelsAndDetachRemovedRows()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("jagged-refresh", 240, 100);
        var first = new ObservedList<int> { 7 };
        var second = new ObservedList<int> { 15 };
        var lists = new ObservedList<IReadOnlyList<int>?> { first, second };
        using var model = context.CreateDataModel("jagged_refresh").BindLists("scores", lists);
        var address = model.Variable("scores").At(0).At(0);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="jagged_refresh">
              <p id="output">{{scores.size}}/{{scores[0].size}}/{{scores[0][0]}}</p>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("2/1/7", document["output"].TextContent);

        first.Add(8);
        context.Update();
        Assert.Equal("2/2/7", document["output"].TextContent);
        lists.Move(1, 0);
        lists.RemoveAt(1);
        context.Update();
        Assert.Equal("1/1/15", document["output"].TextContent);
        Assert.False(first.IsObserved);
        Assert.True(second.IsObserved);
        Assert.True(lists.IsObserved);
        Assert.True(address.TryGetValue(out var moved));
        Assert.Equal(15d, Assert.IsType<double>(moved));

        model.Dispose();
        Assert.False(second.IsObserved);
        Assert.False(lists.IsObserved);
        second.Add(16);
        lists.Add(first);
        context.Update();
        Assert.False(first.IsObserved);
        Assert.Throws<ObjectDisposedException>(() => address.TryGetValue(out _));
    }

    private sealed class ObservedList<T> : ObservableCollection<T>
    {
        private int _subscriptions;
        public bool IsObserved => _subscriptions != 0;

        public override event NotifyCollectionChangedEventHandler? CollectionChanged
        {
            add { base.CollectionChanged += value; _subscriptions++; }
            remove { base.CollectionChanged -= value; _subscriptions--; }
        }
    }
}
