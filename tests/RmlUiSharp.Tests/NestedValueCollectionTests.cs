using System.Collections.ObjectModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class NestedValueCollectionTests
{
    [Fact]
    public void MarkupAndDirectAddressesWriteTheCurrentItemWithinTheCorrectParent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-value-array", 240, 100);
        var sibling = new[] { new FlightPlan(70, "Lead") };
        var plans = new ObservableCollection<FlightPlan> { new(80, "Scout"), new(90, "Delta") };
        Group[] groups = [new() { Rows = sibling }, new() { Rows = plans }];
        using var model = context.CreateDataModel("flight").BindStructures("groups", groups,
            schema => schema.CollectionOfValueStructures("rows", group => group.Rows, ConfigurePlan));

        var rows = model.Variable("groups").At(1).Member("rows");
        var first = rows.At(0);
        var altitude = first.Member("altitude");
        Assert.Equal(RmlDataVariableKind.Struct, first.GetDefinition()?.Kind);
        Assert.Equal(2, rows.GetArraySize());
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight">
                <p id="output">{{groups[1].rows[0].altitude}}/{{groups[1].rows[0].call_sign}}</p>
                <div data-alias-selected="groups[1].rows[0]">
                    <button id="write" data-event-click="selected.altitude = 120"/>
                </div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("80/Scout", document["output"].TextContent);

        plans.Move(1, 0);
        context.Update();
        Assert.Equal("90/Delta", document["output"].TextContent);
        document["write"].Click();
        Assert.Equal(new FlightPlan(120, "Delta"), plans[0]);

        plans[0] = plans[0] with { CallSign = "Rescue" };
        Assert.True(altitude.TrySetValue(125));
        Assert.True(model.IsDirty("groups"));
        Assert.Equal(new FlightPlan(125, "Rescue"), plans[0]);
        Assert.Equal(new FlightPlan(80, "Scout"), plans[1]);
        Assert.Equal(new FlightPlan(70, "Lead"), sibling[0]);
        context.Update();
        Assert.Equal("125/Rescue", document["output"].TextContent);
    }

    [Fact]
    public void RejectsWritesToAnAbandonedOrReadOnlyListAndRefreshesAReplacedList()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-value-array-replacement", 240, 100);
        var original = new[] { new FlightPlan(80, "Scout") };
        var replacement = new[] { new FlightPlan(90, "Delta") };
        var group = new Group { Rows = original };
        int updates = 0;
        using var model = context.CreateDataModel("flight").BindStructure("group", group,
            schema => schema.CollectionOfValueStructures("rows", parent => parent.Rows,
                row => row.Member("altitude", value => value.Altitude, (value, altitude) =>
                {
                    if (updates++ == 0) group.Rows = replacement;
                    return value with { Altitude = altitude };
                })));

        var rows = model.Variable("group").Member("rows");
        var altitude = rows.At(0).Member("altitude");
        Assert.False(altitude.TrySetValue(120));
        Assert.False(altitude.TrySetValue(121));
        Assert.Equal(1, updates);
        Assert.False(model.IsDirty("group"));
        Assert.Equal(new FlightPlan(80, "Scout"), original[0]);
        Assert.Equal(new FlightPlan(90, "Delta"), replacement[0]);

        model.DirtyVariable("group");
        Assert.True(altitude.TryGetValue(out var current));
        Assert.Equal(90d, Assert.IsType<double>(current));
        Assert.True(altitude.TrySetValue(122));
        Assert.Equal(new FlightPlan(122, "Delta"), replacement[0]);

        group.Rows = Array.AsReadOnly(replacement);
        model.DirtyVariable("group");
        Assert.False(altitude.TrySetValue(123));
        Assert.Equal(2, updates);
        Assert.Equal(new FlightPlan(122, "Delta"), replacement[0]);

        group.Rows = null;
        model.DirtyVariable("group");
        Assert.Equal(0, rows.GetArraySize());
        Assert.False(altitude.TryGetValue(out _));
        Assert.False(altitude.TrySetValue(124));
    }

    [Fact]
    public void RejectsNestedWriteWhenAReadOnlyValueAncestorsListIsReplaced()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-array-ancestor", 240, 100);
        var oldPlans = new[] { new FlightPlan(80, "Scout") };
        var newPlans = new[] { new FlightPlan(90, "Delta") };
        var original = Array.AsReadOnly(new[] { new Batch(new ValueGroup(oldPlans)) });
        var replacement = Array.AsReadOnly(new[] { new Batch(new ValueGroup(newPlans)) });
        var board = new Board { Batches = original };
        bool switchList = true;
        using var model = context.CreateDataModel("flight").BindStructure("board", board,
            schema => schema.CollectionOfValueStructures("batches", value => value.Batches,
                batch => batch.ValueStructure("group", value => value.Group,
                    group => group.CollectionOfValueStructures("rows", value => value.Rows,
                        row => row.Member("altitude", value => value.Altitude, (value, altitude) =>
                        {
                            if (switchList)
                            {
                                switchList = false;
                                board.Batches = replacement;
                            }
                            return value with { Altitude = altitude };
                        })))));

        var altitude = model.Variable("board").Member("batches").At(0)
            .Member("group").Member("rows").At(0).Member("altitude");
        Assert.False(altitude.TrySetValue(120));
        Assert.False(model.IsDirty("board"));
        Assert.Equal(new FlightPlan(80, "Scout"), oldPlans[0]);
        Assert.Equal(new FlightPlan(90, "Delta"), newPlans[0]);

        model.DirtyVariable("board");
        Assert.True(altitude.TrySetValue(125));
        Assert.Equal(new FlightPlan(80, "Scout"), oldPlans[0]);
        Assert.Equal(new FlightPlan(125, "Delta"), newPlans[0]);
    }

    [Fact]
    public void RejectsNestedWriteWhenTheRootArrayLosesItsParentRow()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-array-removed-row", 240, 100);
        var plans = new[] { new FlightPlan(80, "Scout") };
        var groups = new List<ValueGroup> { new(plans) };
        using var model = context.CreateDataModel("flight").BindValueStructures("groups", groups,
            group => group.CollectionOfValueStructures("rows", value => value.Rows,
                row => row.Member("altitude", value => value.Altitude, (value, altitude) =>
                {
                    groups.Clear();
                    return value with { Altitude = altitude };
                })));

        var root = model.Variable("groups");
        var altitude = root.At(0).Member("rows").At(0).Member("altitude");
        Assert.False(altitude.TrySetValue(120));
        Assert.Empty(groups);
        Assert.Equal(new FlightPlan(80, "Scout"), plans[0]);
        Assert.False(model.IsDirty("groups"));
        model.DirtyVariable("groups");
        Assert.Equal(0, root.GetArraySize());
    }

    [Fact]
    public void RegisteredItemSchemaWritesIntoAListHeldByAReadOnlyValueParent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-array-value-parent", 240, 100);
        var plans = new[] { new FlightPlan(80, "Scout") };
        var board = new ValueGroup(plans);
        context.RegisterDataValueStructure<FlightPlan>(ConfigurePlan);
        using var model = context.CreateDataModel("flight").BindValueStructure("board", () => board,
            schema => schema.CollectionOfValueStructures("rows", value => value.Rows));

        var altitude = model.Variable("board").Member("rows").At(0).Member("altitude");
        Assert.True(altitude.TrySetValue(125));
        Assert.Equal(new FlightPlan(125, "Scout"), plans[0]);
    }

    private static void ConfigurePlan(RmlValueStructure<FlightPlan> schema) => schema
        .Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude })
        .Member("call_sign", value => value.CallSign);

    private sealed class Group
    {
        public IReadOnlyList<FlightPlan>? Rows { get; set; }
    }

    private sealed class Board
    {
        public IReadOnlyList<Batch>? Batches { get; set; }
    }

    private readonly record struct Batch(ValueGroup Group);
    private readonly record struct ValueGroup(IReadOnlyList<FlightPlan> Rows);
    private readonly record struct FlightPlan(int Altitude, string CallSign);
}
