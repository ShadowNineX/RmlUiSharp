namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RegisteredValueStructureTests
{
    private readonly record struct Plan(int Altitude, string CallSign);
    private readonly record struct Flight(Plan Plan);
    private sealed class Board(Flight flight)
    {
        public Flight Flight { get; set; } = flight;
    }

    [Fact]
    public void RegisteredRecipeWritesToIndependentSingleValuesAndCollections()
    {
        using var ui = RmlUi.Create();
        int configurations = 0;
        using var context = ui.CreateContext("registered-values", 240, 100)
            .RegisterDataValueStructure<Plan>(schema =>
            {
                configurations++;
                schema.Member("altitude", plan => plan.Altitude, (plan, altitude) => plan with { Altitude = altitude })
                    .Member("call_sign", plan => plan.CallSign);
            });
        Assert.Equal(0, configurations);

        var plan = new Plan(80, "Scout");
        Plan[] plans = [new(90, "Delta")];
        using var single = context.CreateDataModel("single").BindValueStructure("plan", () => plan,
            schema => schema.UseRegisteredSchema(), replace: value => plan = value);
        using var list = context.CreateDataModel("list")
            .BindValueStructures("plans", plans)
            .BindValueStructures("read_only", Array.AsReadOnly(plans));
        Assert.Equal(3, configurations);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="single">
              <p id="plan">{{plan.altitude}} / {{plan.call_sign}}</p>
              <button id="edit" data-event-click="plan.altitude = 120"/>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("80 / Scout", document["plan"].TextContent);

        document["edit"].Click();
        Assert.True(list.Variable("plans").At(0).Member("altitude").TrySetValue(150));
        Assert.False(list.Variable("read_only").At(0).Member("altitude").TrySetValue(200));
        context.Update();
        Assert.Equal(new Plan(120, "Scout"), plan);
        Assert.Equal(new Plan(150, "Delta"), plans[0]);
        Assert.Equal("120 / Scout", document["plan"].TextContent);
    }

    [Fact]
    public void RegisteredNestedRecipesUseTheContainingBindingAccessors()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("nested-values", 240, 100)
            .RegisterDataValueStructure<Plan>(schema => schema.Member("altitude", plan => plan.Altitude))
            .RegisterDataValueStructure<Flight>(schema => schema.ValueStructure("plan", flight => flight.Plan))
            .RegisterDataStructure<Board>(schema => schema.ValueStructure("flight", board => board.Flight));
        var flight = new Flight(new(80, "Scout"));
        var board = new Board(new(new(90, "Delta")));
        using var model = context.CreateDataModel("model")
            .BindValueStructure("flight", () => flight)
            .BindStructure("board", board);
        var rootAltitude = model.Variable("flight").Member("plan").Member("altitude");
        Assert.True(rootAltitude.TryGetValue(out var rootValue));
        Assert.Equal(80d, rootValue);
        Assert.False(rootAltitude.TrySetValue(100));

        Assert.True(context.UnregisterDataValueStructure<Plan>());
        context.RegisterDataValueStructure<Plan>(schema => schema.Member("altitude", plan => plan.Altitude,
            (plan, altitude) => plan with { Altitude = altitude }));
        model.BindStructure("editable", board, schema => schema.ValueStructure("flight", item => item.Flight,
            child => child.ValueStructure("plan", item => item.Plan, entry => entry.UseRegisteredSchema(),
                update: (item, plan) => item with { Plan = plan }),
            replace: (item, replacement) => item.Flight = replacement));
        var editable = model.Variable("editable").Member("flight").Member("plan").Member("altitude");
        Assert.True(editable.TrySetValue(130));
        Assert.Equal(new Flight(new(130, "Delta")), board.Flight);

        var existing = model.Variable("board").Member("flight").Member("plan").Member("altitude");
        Assert.True(existing.TryGetValue(out var boardValue));
        Assert.Equal(130d, boardValue);
        Assert.False(existing.TrySetValue(140));
    }

    [Fact]
    public void RegistrationsAreScopedAndInvalidRecipesLeaveTheBindingNameAvailable()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("registry-first", 240, 100);
        using var second = ui.CreateContext("registry-second", 240, 100);
        var plan = new Plan(80, "Scout");
        first.RegisterDataValueStructure<Plan>(schema => schema.Member("altitude", value => value.Altitude,
            (value, altitude) => value with { Altitude = altitude }));
        Assert.True(first.HasDataValueStructure<Plan>());
        Assert.False(second.HasDataValueStructure<Plan>());
        Assert.Throws<ArgumentNullException>("configure", () => second.RegisterDataValueStructure<Plan>(null!));
        Assert.Throws<InvalidOperationException>(() => first.RegisterDataValueStructure<Plan>(_ => { }));
        using var model = second.CreateDataModel("model");
        Assert.Throws<InvalidOperationException>(() => model.BindValueStructure("plan", () => plan));
        second.RegisterDataValueStructure<Plan>(schema => schema.UseRegisteredSchema());
        Assert.Throws<InvalidOperationException>(() => model.BindValueStructure("plan", () => plan));
        Assert.True(second.UnregisterDataValueStructure<Plan>());
        Assert.False(second.UnregisterDataValueStructure<Plan>());
        second.RegisterDataValueStructure<Plan>(schema => schema.Member("call_sign", value => value.CallSign));
        model.BindValueStructure("plan", () => plan);
        Assert.True(model.Variable("plan").Member("call_sign").TryGetValue(out var callSign));
        Assert.Equal("Scout", callSign);

        using var writable = first.CreateDataModel("model");
        Assert.Throws<ArgumentException>("update", () => writable.BindValueStructure("plan", () => plan));
        writable.BindValueStructure("plan", () => plan, schema => schema.UseRegisteredSchema(), value => plan = value);
        Assert.True(writable.Variable("plan").Member("altitude").TrySetValue(100));
        Assert.Equal(new Plan(100, "Scout"), plan);
    }
}
