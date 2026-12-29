namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ValueStructureTests
{
    private readonly record struct Quantity(ulong Value);
    private readonly record struct FlightPlan(int Altitude, string CallSign, Quantity Sequence);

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
