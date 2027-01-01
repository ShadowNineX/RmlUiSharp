namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RegisteredScalarTests
{
    private readonly record struct Quantity(int Value);
    private readonly record struct MeasuredQuantity(int Value, string Unit);
    private readonly record struct ValueStock(MeasuredQuantity Amount);

    private sealed class Stock(MeasuredQuantity amount)
    {
        public MeasuredQuantity Amount { get; set; } = amount;
    }

    [Fact]
    public void ScalarUpdateReceivesTheCurrentValueForEachBinding()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scalar-update", 160, 80);
        var amount = new MeasuredQuantity(7, "kg");
        MeasuredQuantity[] items = [new(4, "m"), new(5, "cm")];
        MeasuredQuantity[] nestedItems = [new(2, "hr")];
        var stock = new Stock(new(10, "L"));
        int attempts = 0;
        int getterCalls = 0;
        using var model = context.CreateDataModel("stock")
            .RegisterScalarUpdate<MeasuredQuantity, int>(static quantity => quantity.Value,
                (MeasuredQuantity current, int input, out MeasuredQuantity replacement) =>
                {
                    attempts++;
                    replacement = current with { Value = input };
                    return input >= 0;
                })
            .BindScalar("amount", () => { getterCalls++; return amount; }, value => amount = value)
            .BindScalars("items", items)
            .BindScalarLists<MeasuredQuantity>("groups", [nestedItems, Array.AsReadOnly(items)])
            .BindStructure("stock_data", stock, schema => schema.MemberScalar("amount", item => item.Amount,
                (item, value) => item.Amount = value));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="stock"><p id="status">{{amount}}/{{items[1]}}/{{stock_data.amount}}</p>
              <button id="write" data-event-click="amount = '27'; stock_data.amount = 8"/>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("7/5/10", document["status"].TextContent);

        document["write"].Click();
        Assert.True(model.Variable("items").At(1).TrySetValue(30));
        var groups = model.Variable("groups");
        Assert.True(groups.At(0).At(0).TrySetValue(3));
        Assert.False(groups.At(1).At(0).TrySetValue(70));
        Assert.Equal(new(27, "kg"), amount);
        Assert.Equal(new(8, "L"), stock.Amount);
        Assert.Equal<MeasuredQuantity>([new(4, "m"), new(30, "cm")], items);
        Assert.Equal(new(3, "hr"), Assert.Single(nestedItems));
        Assert.Equal(4, attempts);
        context.Update();
        Assert.Equal("27/30/8", document["status"].TextContent);

        int getterCallsBeforeRejection = getterCalls;
        var root = model.Variable("amount");
        Assert.False(root.TrySetValue("2147483648"));
        Assert.Equal(getterCallsBeforeRejection, getterCalls);
        Assert.False(root.TrySetValue(-3));
        Assert.Equal(getterCallsBeforeRejection + 1, getterCalls);
        Assert.False(model.Variable("items").At(1).TrySetValue(-1));
        Assert.Equal(6, attempts);
        Assert.Equal(new(27, "kg"), amount);
        Assert.Equal(new(30, "cm"), items[1]);
        Assert.False(model.IsDirty("amount"));
        Assert.False(model.IsDirty("items"));
    }

    [Fact]
    public void LegacyScalarDecodeDoesNotReadTheCurrentValueOnWrite()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scalar-replacement", 160, 80);
        Quantity amount = new(7);
        int getterCalls = 0;
        using var model = context.CreateDataModel("stock")
            .RegisterScalar<Quantity, int>(static quantity => quantity.Value, TryDecode)
            .BindScalar("amount", () => { getterCalls++; return amount; }, value => amount = value);

        var root = model.Variable("amount");
        Assert.True(root.TrySetValue(13));
        Assert.False(root.TrySetValue(-1));
        Assert.Equal(0, getterCalls);
        Assert.Equal(new(13), amount);
    }

    [Fact]
    public void ValueStructureCanReadAScalarUpdateRegistration()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scalar-value-structure", 160, 80);
        var stock = new ValueStock(new(3, "m"));
        using var model = context.CreateDataModel("stock")
            .RegisterScalarUpdate<MeasuredQuantity, int>(static quantity => quantity.Value,
                static (MeasuredQuantity current, int input, out MeasuredQuantity replacement) =>
                {
                    replacement = current with { Value = input };
                    return true;
                });

        Assert.Throws<NotSupportedException>(() => model.BindValueStructure("stock_data", () => stock,
            schema => schema.MemberScalar("amount", value => value.Amount, (value, amount) => value with { Amount = amount }),
            value => stock = value));
        model.BindValueStructure("stock_data", () => stock, schema => schema.MemberScalar("amount", value => value.Amount));
        var amount = model.Variable("stock_data").Member("amount");
        Assert.True(amount.TryGetValue(out var current));
        Assert.Equal(3, Assert.IsType<int>(current));
        Assert.False(amount.TrySetValue(5));
    }

    [Fact]
    public void RegisteredScalarUsesNativeVariantsAndRejectsUnsafeConversions()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scalar", 160, 80);
        using (var registrar = context.CreateDataModel("registrar"))
        {
            registrar.RegisterScalar<Quantity, int>(static quantity => quantity.Value, TryDecode);
            Assert.Throws<InvalidOperationException>(() => registrar.RegisterScalar<Quantity, int>(static quantity => quantity.Value));
        }

        var quantity = new Quantity(7);
        int acceptedWrites = 0;
        object? eventValue = null;
        using var model = context.CreateDataModel("custom_scalar")
            .BindScalar("quantity", () => quantity, value => { quantity = value; acceptedWrites++; })
            .BindScalar("snapshot", () => new Quantity(5))
            .BindEventCallback("inspect", e => eventValue = Assert.Single(e.Arguments));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="custom_scalar"><p id="status">{{quantity}}/{{snapshot}}</p>
              <button id="inspect" data-event-click="inspect(quantity)"/>
              <button id="write" data-event-click="quantity = '27'"/>
              <button id="reject" data-event-click="quantity = -1"/>
              <button id="fraction" data-event-click="quantity = 2.5"/>
              <button id="large" data-event-click="quantity = 4294967296"/>
              <button id="overflow" data-event-click="quantity = '2147483648'"/>
              <button id="readonly" data-event-click="snapshot = 3"/>
            </body></rml>
            """).Show();

        context.Update();
        Assert.Equal("7/5", document["status"].TextContent);
        document["inspect"].Click();
        Assert.Equal(7, Assert.IsType<int>(eventValue));
        document["write"].Click();
        context.Update();
        Assert.Equal(new Quantity(27), quantity);
        Assert.Equal("27/5", document["status"].TextContent);

        foreach (var target in new[] { "reject", "fraction", "large", "overflow", "readonly" }) document[target].Click();
        context.Update();
        Assert.Equal(new Quantity(27), quantity);
        Assert.Equal(1, acceptedWrites);
        Assert.Equal("27/5", document["status"].TextContent);
    }

    [Fact]
    public void RegistrationsAreIsolatedByContextAndReadOnlyDecodersAreExplicit()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("scalar-one", 160, 80);
        using var second = ui.CreateContext("scalar-two", 160, 80);
        using var a = first.CreateDataModel("custom_scalar");
        using var b = second.CreateDataModel("custom_scalar");
        Assert.Null(first.GetRegisteredScalarDefinition<Quantity>());
        Assert.Throws<InvalidOperationException>(() => b.BindScalar("value", static () => new Quantity(4)));
        Assert.Throws<NotSupportedException>(() => a.RegisterScalar<Quantity, decimal>(static quantity => quantity.Value));
        a.RegisterScalar<Quantity, int>(static quantity => quantity.Value).BindScalar("value", static () => new Quantity(4));
        Assert.Equal(new(typeof(Quantity), typeof(int), false), first.GetRegisteredScalarDefinition<Quantity>());
        Assert.Null(second.GetRegisteredScalarDefinition<Quantity>());
        b.RegisterScalar<Quantity, string>(static quantity => $"quantity-{quantity.Value}").BindScalar("value", static () => new Quantity(2));
        Assert.Equal(new(typeof(Quantity), typeof(string), false), second.GetRegisteredScalarDefinition<Quantity>());
        Assert.Throws<ArgumentException>(() => b.BindScalar("other", static () => new Quantity(9), static _ => { }));
        const string rml = "<rml><body data-model='custom_scalar'><p id='text'>{{value}}</p></body></rml>";
        using var firstDoc = first.LoadDocumentFromMemory(rml).Show();
        using var secondDoc = second.LoadDocumentFromMemory(rml).Show();
        first.Update(); second.Update();
        Assert.Equal("4", firstDoc["text"].TextContent);
        Assert.Equal("quantity-2", secondDoc["text"].TextContent);
    }

    private static bool TryDecode(int value, out Quantity quantity)
    {
        quantity = new(value);
        return value >= 0;
    }
}
