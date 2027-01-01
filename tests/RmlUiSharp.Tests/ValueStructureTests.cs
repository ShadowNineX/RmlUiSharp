using System.Collections.ObjectModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ValueStructureTests
{
    private readonly record struct Quantity(ulong Value);
    private readonly record struct FlightPlan(int Altitude, string CallSign, Quantity Sequence);
    private readonly record struct Flight(FlightPlan Plan, string Departure);
    private readonly record struct AltitudePlan(IReadOnlyList<int>? Altitudes);
    private sealed record AltitudeRow(AltitudePlan Plan);
    private sealed class AltitudeBoard(AltitudeRow row)
    {
        public AltitudeRow Row { get; set; } = row;
        public List<AltitudeRow> Rows { get; } = [row];
    }

    private sealed class EditableRow(int initial)
    {
        public int Mileage { get; set; } = initial;
        public object? Variant { get; set; } = initial;
        public Quantity Registered { get; set; } = new((ulong)initial);
        public ObservableCollection<int> Altitudes { get; } = [initial];
        public List<Quantity> RegisteredList { get; } = [new((ulong)initial)];
        public List<object?> Variants { get; } = [initial];
    }

    private sealed class FlightBoard
    {
        public Flight Selected { get; set; } = new(new(80, "Scout", new(1)), "North");
    }

    [Fact]
    public void NestedValueStructuresResolveNativeMembersAndReplaceTheLatestParentValues()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-value-structure", 240, 100);
        var board = new FlightBoard();
        using var model = context.CreateDataModel("flight")
            .RegisterScalar<Quantity, ulong>(value => value.Value, TryDecode)
            .BindStructure("board", board, schema => schema.ValueStructure("selected", value => value.Selected,
                selected => selected.ValueStructure("plan", value => value.Plan, plan => plan
                    .Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude })
                    .MemberScalar("sequence", value => value.Sequence, (value, sequence) => value with { Sequence = sequence }),
                    update: (value, plan) => value with { Plan = plan }),
                replace: (value, selected) => value.Selected = selected));

        var planAddress = model.Variable("board").Member("selected").Member("plan");
        var definition = Assert.IsType<RmlDataVariableDefinition>(planAddress.GetDefinition());
        Assert.Equal(RmlDataVariableKind.Struct, definition.Kind);
        Assert.Equal(new[] { "altitude", "sequence" }, definition.MemberNames.Order(StringComparer.Ordinal));

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight">
              <p id="output">{{board.selected.plan.altitude}}</p>
              <button id="write" data-event-click="board.selected.plan.altitude = 120"/>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("80", document["output"].TextContent);

        board.Selected = new(new(90, "Delta", new(2)), "South");
        document["write"].Click();
        context.Update();
        Assert.Equal(new Flight(new(120, "Delta", new(2)), "South"), board.Selected);
        Assert.Equal("120", document["output"].TextContent);

        var sequence = planAddress.Member("sequence");
        const ulong exact = (1UL << 53) + 1;
        Assert.False(sequence.TrySetValue(-1));
        Assert.False(model.IsDirty("board"));
        Assert.True(sequence.TrySetValue(exact));
        Assert.True(model.IsDirty("board"));
        Assert.True(sequence.TryGetValue(out var current));
        Assert.Equal(exact, Assert.IsType<ulong>(current));
        Assert.Equal(new Flight(new(120, "Delta", new(exact)), "South"), board.Selected);
    }

    [Fact]
    public void NestedValueStructuresRequireCopyBackAlongTheFullPathForWrites()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-value-structure-read-only", 240, 100);
        var board = new FlightBoard();
        using var model = context.CreateDataModel("flight");

        Assert.Throws<ArgumentException>("update", () => model.BindStructure("board", board,
            schema => schema.ValueStructure("selected", value => value.Selected,
                selected => selected.ValueStructure("plan", value => value.Plan,
                    plan => plan.Member("altitude", value => value.Altitude),
                    update: (value, plan) => value with { Plan = plan }))));
        Assert.Throws<ArgumentException>("update", () => model.BindValueStructure("selected", () => board.Selected,
            selected => selected.ValueStructure("plan", value => value.Plan, plan => plan
                .Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude })),
            replace: selected => board.Selected = selected));
        Assert.Empty(model.GetVariableKinds());

        model.BindStructure("board", board, schema => schema.ValueStructure("selected", value => value.Selected,
            selected => selected.ValueStructure("plan", value => value.Plan,
                plan => plan.Member("altitude", value => value.Altitude))));
        var altitude = model.Variable("board").Member("selected").Member("plan").Member("altitude");
        Assert.True(altitude.TryGetValue(out var current));
        Assert.Equal(80d, Assert.IsType<double>(current));
        Assert.False(altitude.TrySetValue(120));
        Assert.Equal(80, board.Selected.Plan.Altitude);
    }

    [Fact]
    public void NestedValueStructureWriteRejectsReplacementAfterAChangedArrayTarget()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-value-structure-array", 240, 100);
        var first = new Flight(new(80, "Scout", new(1)), "North");
        var second = new Flight(new(90, "Delta", new(2)), "South");
        var flights = new List<Flight> { first, second };
        var reorder = true;
        using var model = context.CreateDataModel("flight").BindValueStructures("flights", flights,
            schema => schema.ValueStructure("plan", value => value.Plan, plan => plan
                .Member("altitude", value => value.Altitude, (value, altitude) =>
                {
                    if (reorder) flights.Reverse();
                    return value with { Altitude = altitude };
                }), update: (value, plan) => value with { Plan = plan }));

        var altitude = model.Variable("flights").At(0).Member("plan").Member("altitude");
        Assert.False(altitude.TrySetValue(120));
        Assert.Equal(new[] { second, first }, flights);
        Assert.False(model.IsDirty("flights"));

        reorder = false;
        Assert.True(altitude.TrySetValue(120));
        Assert.Equal(new Flight(new(120, "Delta", new(2)), "South"), flights[0]);
        Assert.Equal(first, flights[1]);
        Assert.True(model.IsDirty("flights"));
    }

    [Fact]
    public void ValueStructureWritesReplaceTheLatestRecordAndPreserveOtherMembers()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure", 240, 100);
        const ulong exact = (1UL << 53) + 1;
        var plan = new FlightPlan(80, "Scout", new(exact));
        int replacements = 0;
        using var model = context.CreateDataModel("flight")
            .RegisterScalar<Quantity, ulong>(value => value.Value, TryDecode)
            .BindValueStructure("plan", () => plan, schema => schema
                .Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude })
                .Member("call_sign", value => value.CallSign)
                .MemberScalar("sequence", value => value.Sequence, (value, sequence) => value with { Sequence = sequence }),
                replace: value => { plan = value; replacements++; });

        var root = model.Variable("plan");
        var definition = Assert.IsType<RmlDataVariableDefinition>(root.GetDefinition());
        Assert.Equal(RmlDataVariableKind.Struct, definition.Kind);
        Assert.Equal(new[] { "altitude", "call_sign", "sequence" }, definition.MemberNames.Order(StringComparer.Ordinal));
        var sequence = root.Member("sequence");
        Assert.True(sequence.TryGetValue(out var original));
        Assert.Equal(exact, Assert.IsType<ulong>(original));
        Assert.False(sequence.TrySetValue(-1));
        Assert.False(root.Member("call_sign").TrySetValue("Blocked"));
        Assert.Equal(0, replacements);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight">
              <p id="output">{{plan.altitude}}/{{plan.call_sign}}</p>
              <div data-alias-current="plan">
                <button id="write" data-event-click="current.altitude = 120; current.sequence = '41'"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("80/Scout", document["output"].TextContent);

        plan = plan with { CallSign = "Delta" };
        document["write"].Click();
        context.Update();
        Assert.Equal(new FlightPlan(120, "Delta", new(41)), plan);
        Assert.Equal(2, replacements);
        Assert.Equal("120/Delta", document["output"].TextContent);

        Assert.True(sequence.TrySetValue(exact + 2));
        Assert.Equal(new FlightPlan(120, "Delta", new(exact + 2)), plan);
        Assert.Equal(3, replacements);
    }

    [Fact]
    public void ValueStructureRejectsMissingReplacementAndGuardsCallbackLifetime()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure-lifetime", 240, 100);
        using var model = context.CreateDataModel("flight");
        var plan = new FlightPlan(80, "Scout", new(1));
        Assert.Throws<ArgumentException>("update", () => model.BindValueStructure("plan", () => plan,
            schema => schema.Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude })));
        Assert.Empty(model.GetVariableKinds());

        int reads = 0;
        var failure = new FormatException("Replacement failed.");
        bool rejectReplacement = true;
        RmlValueStructure<FlightPlan>? retainedSchema = null;
        model.BindValueStructure("plan", () =>
        {
            reads++;
            return plan;
        }, schema =>
        {
            retainedSchema = schema;
            schema.Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude });
        }, replace: value =>
        {
            if (rejectReplacement) throw failure;
            plan = value;
        });
        Assert.Throws<InvalidOperationException>(() => retainedSchema!.Member("later", value => value.CallSign));
        var altitude = model.Variable("plan").Member("altitude");
        Assert.Same(failure, Assert.Throws<FormatException>(() => altitude.TrySetValue(100)));
        Assert.Equal(80, plan.Altitude);
        rejectReplacement = false;
        Assert.True(altitude.TrySetValue(100));
        Assert.Equal(100, plan.Altitude);

        model.BindValueStructure("read_only", () => plan, schema => schema.Member("altitude", value => value.Altitude));
        Assert.False(model.Variable("read_only").Member("altitude").TrySetValue(105));
        Assert.Equal(100, plan.Altitude);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight"><p>{{plan.altitude}}</p></body></rml>
            """).Show();
        context.Update();
        model.Dispose();
        var before = reads;
        context.Update();
        Assert.Throws<ObjectDisposedException>(() => altitude.TryGetValue(out _));
        Assert.Throws<ObjectDisposedException>(() => altitude.TrySetValue(105));
        Assert.Equal(before, reads);
    }

    [Fact]
    public void ValueStructureScalarCollectionUsesTheCurrentMutableList()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure-scalar-array", 240, 100);
        var original = new List<int> { 80, 90 };
        var plan = new AltitudePlan(original);
        using var model = context.CreateDataModel("flight")
            .BindValueStructure("plan", () => plan, schema => schema.Collection("altitudes", item => item.Altitudes));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight">
              <p id="count">{{plan.altitudes.size}}</p>
              <div data-for="altitude : plan.altitudes"><p class="altitude">{{altitude}}</p></div>
              <div data-alias-first="plan.altitudes[0]">
                <button id="write" data-event-click="first = 100"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();

        var altitudes = model.Variable("plan").Member("altitudes");
        var first = altitudes.At(0);
        Assert.Equal(RmlDataVariableKind.Array, altitudes.GetDefinition()?.Kind);
        Assert.Equal(2, altitudes.GetArraySize());
        Assert.Equal("2", document["count"].TextContent);
        Assert.Equal(["80", "90"], document.QueryAll(".altitude").Select(element => element.TextContent));

        document["write"].Click();
        Assert.Equal([100, 90], original);
        Assert.True(model.IsDirty("plan"));
        context.Update();
        Assert.Equal(["100", "90"], document.QueryAll(".altitude").Select(element => element.TextContent));

        var replacement = new List<int> { 110 };
        plan = new(replacement);
        Assert.False(first.TrySetValue(120));
        Assert.Equal([100, 90], original);
        Assert.Equal([110], replacement);
        Assert.False(model.IsDirty("plan"));

        model.DirtyVariable("plan");
        context.Update();
        Assert.Equal(1, altitudes.GetArraySize());
        Assert.True(first.TrySetValue(120));
        Assert.Equal([120], replacement);

        plan = new(replacement.AsReadOnly());
        model.DirtyVariable("plan");
        context.Update();
        Assert.False(first.TrySetValue(130));
        Assert.Equal([120], replacement);
        Assert.False(model.IsDirty("plan"));

        plan = new(null);
        model.DirtyVariable("plan");
        context.Update();
        Assert.Equal(0, altitudes.GetArraySize());
        Assert.Equal("0", document["count"].TextContent);
        Assert.Empty(document.QueryAll(".altitude"));
    }

    [Fact]
    public void ValueStructureScalarCollectionRejectsWritesAfterItsParentIsRemoved()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("removed-value-structure", 240, 100);
        var altitudes = new List<int> { 80 };
        var plans = new List<AltitudePlan> { new(altitudes) };
        using var model = context.CreateDataModel("flight")
            .BindValueStructures("plans", plans, schema => schema.Collection("altitudes", item => item.Altitudes));
        context.Update();

        var first = model.Variable("plans").At(0).Member("altitudes").At(0);
        Assert.True(first.TryGetValue(out var altitude));
        Assert.Equal(80d, Assert.IsType<double>(altitude));
        plans.Clear();

        Assert.False(first.TrySetValue(90));
        Assert.Equal([80], altitudes);
        Assert.False(model.IsDirty("plans"));
    }

    [Fact]
    public void ValueStructureScalarCollectionCannotWriteThroughAnOldReferenceRowAlias()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("stale-reference-row", 240, 100);
        var original = new List<int> { 80 };
        var replacement = new List<int> { 120 };
        var rows = new ObservableCollection<AltitudeRow> { new(new(original)) };
        using var model = context.CreateDataModel("flight").BindStructures("rows", rows,
            row => row.ValueStructure("plan", value => value.Plan, plan => plan.Collection("altitudes", value => value.Altitudes)));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight">
              <div data-alias-first="rows[0].plan.altitudes[0]">
                <button id="write" data-event-click="first = 105"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();

        rows[0] = new(new(replacement));
        document["write"].Click();
        Assert.Equal([80], original);
        Assert.Equal([120], replacement);

        context.Update();
        document["write"].Click();
        Assert.Equal([105], replacement);

        replacement[0] = 112;
        rows.Clear();
        document["write"].Click();
        Assert.Equal([112], replacement);
    }

    [Theory]
    [InlineData("board.row")]
    [InlineData("board.rows[0]")]
    public void ValueStructureScalarCollectionChecksNestedReferenceOwners(string rowPath)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("stale-nested-reference", 240, 100);
        var original = new List<int> { 80 };
        var replacement = new List<int> { 120 };
        var board = new AltitudeBoard(new(new(original)));
        using var model = context.CreateDataModel("flight").BindStructure("board", board, schema => schema
            .Structure("row", value => value.Row, Configure)
            .Collection("rows", value => value.Rows, Configure));
        using var document = context.LoadDocumentFromMemory($"""
            <rml><body data-model="flight">
              <div data-alias-first="{rowPath}.plan.altitudes[0]">
                <button id="write" data-event-click="first = 105"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();

        board.Row = new(new(replacement));
        board.Rows[0] = board.Row;
        document["write"].Click();
        Assert.Equal([80], original);
        Assert.Equal([120], replacement);

        model.DirtyVariable("board");
        context.Update();
        document["write"].Click();
        Assert.Equal([105], replacement);

        static void Configure(RmlStructure<AltitudeRow> row) =>
            row.ValueStructure("plan", value => value.Plan, plan => plan.Collection("altitudes", value => value.Altitudes));
    }

    [Fact]
    public void ReferenceRowAliasesRejectWritesAfterReplacementAcrossScalarKinds()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("stale-reference-members", 240, 100);
        var old = new EditableRow(80);
        var next = new EditableRow(120);
        var rows = new ObservableCollection<EditableRow> { old };
        using var model = context.CreateDataModel("flight")
            .RegisterScalar<Quantity, ulong>(quantity => quantity.Value, (ulong value, out Quantity nextValue) =>
            {
                nextValue = new(value);
                return true;
            })
            .BindStructures("rows", rows, row => row
                .Member("mileage", item => item.Mileage, (item, value) => item.Mileage = value)
                .MemberVariant("variant", item => item.Variant, (item, value) => item.Variant = value)
                .MemberScalar("registered", item => item.Registered, (item, value) => item.Registered = value)
                .Collection("altitudes", item => item.Altitudes)
                .CollectionOfScalars("registered_list", item => item.RegisteredList)
                .CollectionOfVariants("variants", item => item.Variants));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight">
              <div data-alias-edit="rows[0].mileage"><button class="write" data-event-click="edit = 105"/></div>
              <div data-alias-edit="rows[0].variant"><button class="write" data-event-click="edit = 105"/></div>
              <div data-alias-edit="rows[0].registered"><button class="write" data-event-click="edit = 105"/></div>
              <div data-alias-edit="rows[0].altitudes[0]"><button id="write-altitude" class="write" data-event-click="edit = 105"/></div>
              <div data-alias-edit="rows[0].registered_list[0]"><button class="write" data-event-click="edit = 105"/></div>
              <div data-alias-edit="rows[0].variants[0]"><button class="write" data-event-click="edit = 105"/></div>
            </body></rml>
            """).Show();
        context.Update();

        rows[0] = next;
        foreach (var button in document.QueryAll(".write")) button.Click();
        AssertValues(80, old);
        AssertValues(120, next);

        context.Update();
        foreach (var button in document.QueryAll(".write")) button.Click();
        AssertValues(80, old);
        AssertValues(105, next);

        next.Altitudes.Clear();
        document["write-altitude"].Click();
        Assert.Empty(next.Altitudes);

        static void AssertValues(int expected, EditableRow row)
        {
            Assert.Equal(expected, row.Mileage);
            Assert.Equal(expected, Convert.ToInt32(row.Variant));
            Assert.Equal((ulong)expected, row.Registered.Value);
            Assert.Equal(expected, Assert.Single(row.Altitudes));
            Assert.Equal((ulong)expected, Assert.Single(row.RegisteredList).Value);
            Assert.Equal(expected, Convert.ToInt32(Assert.Single(row.Variants)));
        }
    }

    [Fact]
    public void ReadModifyWriteOverClearedListAndValueRowAliasesDoesNotThrow()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("stale-alias-reads", 240, 100);
        var row = new EditableRow(80);
        var plain = new ObservableCollection<int> { 80 };
        var inner = new ObservableCollection<int> { 80 };
        var plans = new ObservableCollection<FlightPlan> { new(80, "Scout", default) };
        using var model = context.CreateDataModel("flight")
            .RegisterScalar<Quantity, ulong>(quantity => quantity.Value, (ulong value, out Quantity nextValue) =>
            {
                nextValue = new(value);
                return true;
            })
            .Bind("plain", plain)
            .BindLists<int>("lists", new[] { inner })
            .BindStructure("row", row, schema => schema.Collection("altitudes", item => item.Altitudes)
                .CollectionOfVariants("variants", item => item.Variants)
                .CollectionOfScalars("registered", item => item.RegisteredList))
            .BindValueStructures("plans", plans,
                schema => schema.Member("altitude", plan => plan.Altitude, (plan, altitude) => plan with { Altitude = altitude }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight">
              <div data-alias-edit="plain[0]"><button class="write" data-event-click="edit = edit + 1"/></div>
              <div data-alias-edit="lists[0][0]"><button class="write" data-event-click="edit = edit + 1"/></div>
              <div data-alias-edit="row.altitudes[0]"><button class="write" data-event-click="edit = edit + 1"/></div>
              <div data-alias-edit="row.variants[0]"><button class="write" data-event-click="edit = edit + 1"/></div>
              <div data-alias-edit="row.registered[0]"><button class="write" data-event-click="edit = edit + 1"/></div>
              <div data-alias-edit="plans[0].altitude"><button class="write" data-event-click="edit = edit + 1"/></div>
            </body></rml>
            """).Show();
        context.Update();
        foreach (var button in document.QueryAll(".write")) button.Click();
        Assert.Equal(81, Assert.Single(plain));
        Assert.Equal(81, Assert.Single(inner));
        Assert.Equal(81, Assert.Single(row.Altitudes));
        Assert.Equal(81, Convert.ToInt32(Assert.Single(row.Variants)));
        Assert.Equal(81UL, Assert.Single(row.RegisteredList).Value);
        Assert.Equal(81, Assert.Single(plans).Altitude);

        plain.Clear();
        inner.Clear();
        row.Altitudes.Clear();
        row.Variants.Clear();
        row.RegisteredList.Clear();
        plans.Clear();
        foreach (var button in document.QueryAll(".write")) button.Click();
        Assert.Empty(plain);
        Assert.Empty(inner);
        Assert.Empty(row.Altitudes);
        Assert.Empty(row.Variants);
        Assert.Empty(row.RegisteredList);
        Assert.Empty(plans);
    }

    [Fact]
    public void ValueStructureCollectionResolvesCurrentRowsAndReplacesTheWholeItem()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure-collection", 240, 100);
        const ulong exact = (1UL << 53) + 1;
        var plans = new System.Collections.ObjectModel.ObservableCollection<FlightPlan>
        {
            new(80, "Scout", new(1)),
            new(90, "Delta", new(2))
        };
        using var model = context.CreateDataModel("flight")
            .RegisterScalar<Quantity, ulong>(value => value.Value, TryDecode)
            .BindValueStructures("plans", plans, schema => schema
                .Member("altitude", value => value.Altitude, (value, altitude) => value with { Altitude = altitude })
                .Member("call_sign", value => value.CallSign)
                .MemberScalar("sequence", value => value.Sequence, (value, sequence) => value with { Sequence = sequence }));

        var root = model.Variable("plans");
        Assert.Equal(2, root.GetArraySize());
        var first = root.At(0);
        Assert.Equal(RmlDataVariableKind.Struct, first.GetDefinition()?.Kind);
        var altitude = first.Member("altitude");
        var sequence = first.Member("sequence");

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="flight">
              <p id="output">{{plans[0].altitude}}/{{plans[0].call_sign}}</p>
              <div data-alias-selected="plans[0]">
                <button id="write" data-event-click="selected.altitude = 120"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("80/Scout", document["output"].TextContent);

        plans.Move(1, 0);
        context.Update();
        Assert.Equal("90/Delta", document["output"].TextContent);
        Assert.True(sequence.TrySetValue(exact));
        Assert.False(sequence.TrySetValue(-1));
        document["write"].Click();
        context.Update();
        Assert.Equal("120/Delta", document["output"].TextContent);
        Assert.Equal(new FlightPlan(120, "Delta", new(exact)), plans[0]);
        Assert.Equal(new FlightPlan(80, "Scout", new(1)), plans[1]);

        plans.Clear();
        Assert.Equal(0, root.GetArraySize());
        Assert.False(altitude.TrySetValue(121));
    }

    [Fact]
    public void ValueStructureCollectionSupportsArraysAndRejectsReadOnlyListWrites()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure-list-modes", 240, 100);
        int updates = 0;
        int decodes = 0;
        bool Decode(ulong value, out Quantity quantity)
        {
            decodes++;
            return TryDecode(value, out quantity);
        }

        void Configure(RmlValueStructure<FlightPlan> schema) => schema
            .Member("altitude", value => value.Altitude, (value, altitude) =>
            {
                updates++;
                return value with { Altitude = altitude };
            })
            .MemberScalar("sequence", value => value.Sequence, (value, sequence) =>
            {
                updates++;
                return value with { Sequence = sequence };
            });

        var plans = new FlightPlan[] { new(80, "Scout", new(1)) };
        var readOnly = Array.AsReadOnly(plans);
        using var model = context.CreateDataModel("flight")
            .RegisterScalar<Quantity, ulong>(value => value.Value, Decode)
            .BindValueStructures("writable", plans, Configure)
            .BindValueStructures("read_only", readOnly, Configure);
        var writable = model.Variable("writable").At(0);
        var view = model.Variable("read_only").At(0);

        plans[0] = plans[0] with { CallSign = "Delta" };
        Assert.True(writable.Member("altitude").TrySetValue(100));
        Assert.Equal(new FlightPlan(100, "Delta", new(1)), plans[0]);
        Assert.True(view.Member("altitude").TryGetValue(out var current));
        Assert.Equal(100d, Assert.IsType<double>(current));
        Assert.False(view.Member("altitude").TrySetValue(110));
        Assert.False(view.Member("sequence").TrySetValue(2UL));
        Assert.Equal(1, updates);
        Assert.Equal(0, decodes);
        Assert.Equal(new FlightPlan(100, "Delta", new(1)), plans[0]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ValueStructureCollectionRejectsReplacementAfterAChangedTarget(bool observable)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure-edited-topology", 240, 100);
        var original = new FlightPlan(80, "Scout", new(1));
        var other = observable ? original : new FlightPlan(90, "Delta", new(2));
        IList<FlightPlan> plans = observable
            ? new System.Collections.ObjectModel.ObservableCollection<FlightPlan> { original, other }
            : new List<FlightPlan> { original, other };

        using var model = context.CreateDataModel("flight")
            .BindValueStructures("plans", (IReadOnlyList<FlightPlan>)plans, schema => schema
                .Member("altitude", value => value.Altitude, (value, altitude) =>
                {
                    if (plans is System.Collections.ObjectModel.ObservableCollection<FlightPlan> collection)
                        collection.Move(0, 1);
                    else
                        ((List<FlightPlan>)plans).Reverse();
                    return value with { Altitude = altitude };
                }));

        Assert.False(model.Variable("plans").At(0).Member("altitude").TrySetValue(120));
        Assert.Equal(other, plans[0]);
        Assert.Equal(original, plans[1]);
    }

    [Fact]
    public void ValueStructureVariantMemberPreservesExactWritesAndSiblingFields()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure-variants", 200, 80);
        const ulong exact = (1UL << 53) + 1;
        var rows = new List<VariantRow> { new("Scout", "ready"), new("Delta", "second") };
        int updates = 0;
        void Configure(RmlValueStructure<VariantRow> schema) => schema
            .MemberVariant("selection", row => row.Selection, (row, value) =>
            {
                updates++;
                if (value is "reorder") rows.Reverse();
                return row with { Selection = value };
            });

        using var model = context.CreateDataModel("model")
            .BindValueStructures("rows", rows, Configure)
            .BindValueStructures("readonly_rows", rows.AsReadOnly(), Configure)
            .RegisterTransform("format_selection", static values => values[0] switch
            {
                ulong number => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                string text => text,
                _ => "empty"
            });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <p id="output">{{rows[0].selection | format_selection}}</p>
              <div data-alias-selected="rows[0]">
                <button id="write" data-event-click="selected.selection = ev.value"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();

        var selection = model.Variable("rows").At(0).Member("selection");
        Assert.Equal("ready", document["output"].TextContent);
        Assert.False(selection.TrySetValue("\ud800"));
        Assert.False(selection.TrySetValue(double.NaN));
        Assert.False(model.Variable("readonly_rows").At(0).Member("selection").TrySetValue("rejected"));
        Assert.Equal(0, updates);
        Assert.False(model.IsDirty("rows"));
        Assert.False(model.IsDirty("readonly_rows"));

        Assert.True(document["write"].DispatchEvent("click", new Dictionary<string, object?> { ["value"] = exact }));
        Assert.Equal(new VariantRow("Scout", exact), rows[0]);
        Assert.Equal(new VariantRow("Delta", "second"), rows[1]);
        Assert.True(model.IsDirty("rows"));
        context.Update();
        Assert.Equal("9007199254740993", document["output"].TextContent);

        Assert.True(selection.TrySetValue(null));
        Assert.Equal(new VariantRow("Scout", null), rows[0]);
        Assert.True(selection.TryGetValue(out var empty));
        Assert.Null(empty);
        context.Update();
        Assert.Equal("empty", document["output"].TextContent);

        Assert.False(selection.TrySetValue("reorder"));
        Assert.Equal(new VariantRow("Delta", "second"), rows[0]);
        Assert.Equal(new VariantRow("Scout", null), rows[1]);
        Assert.Equal(3, updates);
        Assert.False(model.IsDirty("rows"));
    }

    private readonly record struct VariantRow(string Name, object? Selection);

    private static bool TryDecode(ulong value, out Quantity quantity)
    {
        quantity = new(value);
        return true;
    }

    [Fact]
    public void SchemaCannotBindIntoAReplacementSession()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("original", 120, 80);
        using var model = context.CreateDataModel("model");
        RmlUi? replacement = null;
        RmlDataModel? replacementModel = null;
        try
        {
            Assert.Throws<ObjectDisposedException>(() => model.BindValueStructure("stale",
                () => new FlightPlan(80, "Scout", new(1)), schema =>
                {
                    schema.Member("altitude", value => value.Altitude);
                    ui.Dispose();
                    replacement = RmlUi.Create();
                    replacementModel = replacement.CreateContext("replacement", 120, 80).CreateDataModel("model")
                        .BindValueStructure("current", () => new FlightPlan(120, "Delta", new(2)),
                            current => current.Member("altitude", value => value.Altitude));
                }));

            var live = Assert.IsType<RmlDataModel>(replacementModel);
            Assert.DoesNotContain("stale", live.GetVariableKinds().Keys);
            Assert.True(live.Variable("current").Member("altitude").TryGetValue(out var altitude));
            Assert.Equal(120d, Assert.IsType<double>(altitude));
        }
        finally
        {
            replacement?.Dispose();
        }
    }

    [Fact]
    public void FailedRegisteredMemberWriteDiscardsDeferredEventsFromThatDispatch()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure-events", 120, 80);
        var plan = new FlightPlan(80, "Scout", new(1));
        var failure = new FormatException("Replacement failed.");
        var reject = true;
        using var model = context.CreateDataModel("model").RegisterScalar<Quantity, ulong>(value => value.Value, TryDecode)
            .BindValueStructure("plan", () => plan,
                schema => schema.MemberScalar("sequence", value => value.Sequence, (value, sequence) => value with { Sequence = sequence }),
                replace: value =>
                {
                    if (reject) throw failure;
                    plan = value;
                });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><div data-alias-current="plan">
            <button id="write" data-event-click="current.sequence = '41'"/>
            </div></body></rml>
            """).Show();
        context.Update();
        var clicks = 0;
        using var subscription = context.Subscribe("click", _ => clicks++, capture: true);
        var button = document["write"];

        Assert.Same(failure, Assert.Throws<FormatException>(() => button.Click()));
        ui.DispatchEvents();
        Assert.Equal(0, clicks);
        Assert.Equal(new Quantity(1), plan.Sequence);

        reject = false;
        button.Click();
        Assert.Equal(1, clicks);
        Assert.Equal(new Quantity(41), plan.Sequence);
    }
}
