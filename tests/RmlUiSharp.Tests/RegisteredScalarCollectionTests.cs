using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RegisteredScalarCollectionTests
{
    private readonly record struct Quantity(ulong Value);
    private sealed record Settings(IReadOnlyList<Quantity>? Nested, IReadOnlyList<Quantity> Locked);

    [Fact]
    public void RegisteredRootAndNestedCollectionsPreserveExactValuesAndObserveMembership()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("registered-arrays", 200, 80);
        const ulong exact = (1UL << 53) + 1;
        var root = new ObservedList { new(exact) };
        var nested = new ObservedList { new(exact + 2) };
        var locked = Array.AsReadOnly(new[] { new Quantity(17) });
        var settings = new Settings(nested, locked);
        int reads = 0;
        int writes = 0;

        using var model = context.CreateDataModel("registered_arrays")
            .RegisterScalar<Quantity, ulong>(value =>
            {
                reads++;
                return value.Value;
            }, (ulong value, out Quantity quantity) =>
            {
                writes++;
                quantity = new(value);
                return value != 13;
            })
            .BindScalars("values", root)
            .BindStructure("settings", settings, schema => schema.CollectionOfScalars("nested", value => value.Nested)
                .CollectionOfScalars("locked", value => value.Locked))
            .BindStructure("empty_settings", new Settings(null, locked),
                schema => schema.CollectionOfScalars("nested", value => value.Nested));

        var rootArray = model.Variable("values");
        var nestedArray = model.Variable("settings").Member("nested");
        var rootItem = rootArray.At(0);
        var nestedItem = nestedArray.At(0);
        Assert.True(rootItem.TryGetValue(out var rootValue));
        Assert.Equal(exact, Assert.IsType<ulong>(rootValue));
        Assert.True(nestedItem.TryGetValue(out var nestedValue));
        Assert.Equal(exact + 2, Assert.IsType<ulong>(nestedValue));
        Assert.Equal(0, model.Variable("empty_settings").Member("nested").GetArraySize());
        Assert.False(model.Variable("settings").Member("locked").At(0).TrySetValue(8UL));
        Assert.Equal(new Quantity(17), locked[0]);
        Assert.Equal(0, writes);
        Assert.False(rootItem.TrySetValue(-1));
        Assert.False(nestedItem.TrySetValue(13UL));
        Assert.Equal(new Quantity(exact), root[0]);
        Assert.Equal(new Quantity(exact + 2), nested[0]);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="registered_arrays">
              <p id="sizes">{{values.size}}/{{settings.nested.size}}</p>
              <p>{{values[0]}}/{{settings.nested[0]}}</p>
              <div data-alias-edit="values[0]"><button id="write" data-event-click="edit = '27'"/></div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("1/1", document["sizes"].TextContent);
        document["write"].Click();
        Assert.Equal(new Quantity(27), root[0]);
        Assert.True(nestedItem.TrySetValue(36UL));
        Assert.Equal(new Quantity(36), nested[0]);

        root.Add(new(31));
        nested.Add(new(41));
        nested.Add(new(42));
        context.Update();
        Assert.Equal("2/3", document["sizes"].TextContent);
        Assert.Equal(2, rootArray.GetArraySize());
        Assert.Equal(3, nestedArray.GetArraySize());

        Assert.True(root.IsObserved);
        Assert.True(nested.IsObserved);
        model.Dispose();
        Assert.False(root.IsObserved);
        Assert.False(nested.IsObserved);
        var before = (reads, writes);
        root.Add(new(32));
        nested.Add(new(43));
        context.Update();
        Assert.Throws<ObjectDisposedException>(() => rootItem.TryGetValue(out _));
        Assert.Throws<ObjectDisposedException>(() => nestedItem.TrySetValue(1UL));
        Assert.Equal(before, (reads, writes));
    }

    [Fact]
    public void RegisteredCollectionWithoutDecoderReadsButRejectsItemWrites()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("read-only-scalars", 160, 80);
        using var model = context.CreateDataModel("read_only_scalars");
        Quantity[] items = [new(5)];
        Assert.Throws<InvalidOperationException>(() => model.BindScalars("values", items));
        Assert.Empty(model.GetVariableKinds());
        model.RegisterScalar<Quantity, ulong>(value => value.Value).BindScalars("values", items);

        var item = model.Variable("values").At(0);
        Assert.True(item.TryGetValue(out var value));
        Assert.Equal(5UL, Assert.IsType<ulong>(value));
        Assert.False(item.TrySetValue(6UL));
        Assert.Equal(new Quantity(5), items[0]);
    }

    [Fact]
    public void ThrowingNotificationUnsubscribeDoesNotSkipOtherScalarBindings()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dispose-scalar-collections", 160, 80);
        var failure = new InvalidOperationException("The listener was removed before the notification source threw.");
        var faulty = new ObservedList(failure) { new(7) };
        var sameTree = new ObservedList { new(8) };
        var separateTree = new ObservedList { new(9) };
        using var model = context.CreateDataModel("dispose_scalars").RegisterScalar<Quantity, ulong>(value => value.Value)
            .BindStructure("settings", new Settings(faulty, sameTree), schema => schema
                .CollectionOfScalars("faulty", settings => settings.Nested)
                .CollectionOfScalars("healthy", settings => settings.Locked))
            .BindScalars("separate", separateTree);
        Assert.True(faulty.IsObserved);
        Assert.True(sameTree.IsObserved);
        Assert.True(separateTree.IsObserved);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(model.Dispose));
        Assert.False(faulty.IsObserved);
        Assert.False(sameTree.IsObserved);
        Assert.False(separateTree.IsObserved);
        Assert.Null(context.GetDataModel("dispose_scalars"));
        using var replacement = context.CreateDataModel("dispose_scalars").BindScalars("values", new[] { new Quantity(10) });
        Assert.True(replacement.Variable("values").At(0).TryGetValue(out var value));
        Assert.Equal(10UL, Assert.IsType<ulong>(value));
    }

    private sealed class ObservedList(Exception? unsubscribeFailure = null) : ObservableCollection<Quantity>
    {
        private int _subscriptions;
        public bool IsObserved => _subscriptions != 0;

        public override event NotifyCollectionChangedEventHandler? CollectionChanged
        {
            add { base.CollectionChanged += value; _subscriptions++; }
            remove
            {
                base.CollectionChanged -= value;
                _subscriptions--;
                if (unsubscribeFailure is not null) throw unsubscribeFailure;
            }
        }
    }
}
