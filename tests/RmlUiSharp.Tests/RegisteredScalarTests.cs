namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RegisteredScalarTests
{
    private readonly record struct Quantity(int Value);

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
