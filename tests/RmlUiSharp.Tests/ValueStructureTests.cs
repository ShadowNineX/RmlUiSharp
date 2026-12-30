namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ValueStructureTests
{
    private readonly record struct Quantity(ulong Value);
    private readonly record struct FlightPlan(int Altitude, string CallSign, Quantity Sequence);
    private readonly record struct Flight(FlightPlan Plan, string Departure);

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
