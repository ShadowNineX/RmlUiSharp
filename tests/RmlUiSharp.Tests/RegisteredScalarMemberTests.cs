namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RegisteredScalarMemberTests
{
    private readonly record struct Quantity(ulong Value);

    private sealed class Row(ulong value)
    {
        public Quantity Amount { get; set; } = new(value);
    }

    [Fact]
    public void RegisteredMembersUseExactVariantsAndWriteTheCorrectNestedRow()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("indexed-scalar", 160, 80);
        using (var registrar = context.CreateDataModel("registrar"))
            registrar.RegisterScalar<Quantity, ulong>(quantity => quantity.Value, TryDecode);

        const ulong exact = (1UL << 53) + 1;
        var first = new Row(4);
        var second = new Row(exact);
        using var model = context.CreateDataModel("indexed_scalar").BindStructures("rows", new[] { first, second },
            schema => schema.MemberScalar("amount", row => row.Amount, (row, value) => row.Amount = value)
                .MemberScalar("read_only", row => row.Amount));
        var amount = model.Variable("rows").At(1).Member("amount");
        Assert.True(amount.TryGetValue(out var before));
        Assert.Equal(exact, Assert.IsType<ulong>(before));
        Assert.Equal(RmlDataVariableKind.Scalar, amount.GetDefinition()?.Kind);

        Assert.False(amount.TrySetValue(-1));
        Assert.False(amount.TrySetValue(2.5));
        Assert.False(amount.TrySetValue(13UL));
        Assert.False(model.Variable("rows").At(1).Member("read_only").TrySetValue(8UL));
        Assert.Equal(new Quantity(exact), second.Amount);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="indexed_scalar">
              <div data-alias-selected="rows[1]">
                <p id="result">{{selected.amount}}</p>
                <button id="write" data-event-click="selected.amount = '27'"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        document["write"].Click();
        context.Update();
        Assert.Equal("27", document["result"].TextContent);
        Assert.Equal(new Quantity(4), first.Amount);
        Assert.Equal(new Quantity(27), second.Amount);
    }

    [Fact]
    public void RegisteredMemberValidationAndCallbackFailuresLeaveTheBindingUsable()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("scalar-member", 160, 80);
        using var other = ui.CreateContext("scalar-member-other", 160, 80);
        using var model = context.CreateDataModel("primary");
        using var isolated = other.CreateDataModel("isolated");
        var row = new Row(7);
        var failure = new FormatException("Scalar member callback failed.");
        bool failRead = true;
        bool failWrite = true;
        model.RegisterScalar<Quantity, ulong>(
            value => failRead ? throw failure : value.Value,
            (ulong value, out Quantity quantity) =>
            {
                if (failWrite) throw failure;
                return TryDecode(value, out quantity);
            });
        Assert.Throws<InvalidOperationException>(() => isolated.BindStructure("row", row,
            schema => schema.MemberScalar("amount", item => item.Amount)));
        Assert.Empty(isolated.GetVariableKinds());
        isolated.RegisterScalar<Quantity, ulong>(value => value.Value);
        Assert.Throws<ArgumentException>(() => isolated.BindStructure("row", row,
            schema => schema.MemberScalar("amount", item => item.Amount, (item, value) => item.Amount = value)));
        Assert.Empty(isolated.GetVariableKinds());
        isolated.BindStructure("row", row, schema => schema.MemberScalar("amount", item => item.Amount));

        model.BindStructure("row", row, schema => schema.MemberScalar("amount", item => item.Amount,
            (item, value) => item.Amount = value));
        var address = model.Variable("row").Member("amount");
        Assert.Same(failure, Assert.Throws<FormatException>(() => address.TryGetValue(out _)));
        failRead = false;
        Assert.True(address.TryGetValue(out var initial));
        Assert.Equal(7UL, Assert.IsType<ulong>(initial));
        Assert.Same(failure, Assert.Throws<FormatException>(() => address.TrySetValue(21UL)));
        Assert.Equal(new Quantity(7), row.Amount);
        failWrite = false;
        Assert.True(address.TrySetValue(21UL));
        Assert.Equal(new Quantity(21), row.Amount);

        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => address.TryGetValue(out _));
        Assert.True(isolated.Variable("row").Member("amount").TryGetValue(out var remaining));
        Assert.Equal(21UL, Assert.IsType<ulong>(remaining));
    }

    private static bool TryDecode(ulong value, out Quantity quantity)
    {
        quantity = new(value);
        return value != 13;
    }
}
