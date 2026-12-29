using System.Collections.ObjectModel;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class JaggedRegisteredScalarTests
{
    private readonly record struct Quantity(ulong Value);

    [Fact]
    public void JaggedRegisteredCellsPreserveExactVariantsAndWriteTheSelectedRow()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("registered-jagged", 240, 100);
        const ulong exact = (1UL << 53) + 1;
        int decoded = 0;
        using (var registrar = context.CreateDataModel("registrar"))
            registrar.RegisterScalar<Quantity, ulong>(value => value.Value, (ulong value, out Quantity quantity) =>
            {
                decoded++;
                quantity = new(value);
                return value != 13;
            });

        var editable = new ObservableCollection<Quantity> { new(exact) };
        var locked = Array.AsReadOnly(new[] { new Quantity(18) });
        var lists = new ObservableCollection<IReadOnlyList<Quantity>?> { locked, editable, null };
        using var model = context.CreateDataModel("registered_jagged").BindScalarLists("scores", lists);
        var root = model.Variable("scores");
        var editableCell = root.At(1).At(0);
        Assert.True(editableCell.TryGetValue(out var value));
        Assert.Equal(exact, Assert.IsType<ulong>(value));
        Assert.Equal(0, root.At(2).GetArraySize());
        Assert.False(root.At(0).At(0).TrySetValue(7UL));
        Assert.False(editableCell.TrySetValue(-1));
        Assert.Equal(0, decoded);
        Assert.False(editableCell.TrySetValue(13UL));
        Assert.Equal(new Quantity(exact), editable[0]);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="registered_jagged">
              <p id="sizes">{{scores[0].size}}/{{scores[1].size}}</p>
              <div data-alias-edit="scores[1][0]"><button id="write" data-event-click="edit = '27'"/></div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("1/1", document["sizes"].TextContent);
        document["write"].Click();
        Assert.Equal(new Quantity(27), editable[0]);
        Assert.Equal(new Quantity(18), locked[0]);

        editable.Add(new(31));
        lists.Move(1, 0);
        context.Update();
        Assert.Equal("2/1", document["sizes"].TextContent);
        Assert.True(editableCell.TryGetValue(out var moved));
        Assert.Equal(18UL, Assert.IsType<ulong>(moved));
        Assert.False(editableCell.TrySetValue(99UL));
        Assert.Equal(2, decoded);
    }

    [Fact]
    public void JaggedRegisteredCellsRequireAContextCodecAndHonorReadOnlyRegistration()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreateContext("registered-jagged-first", 240, 100);
        using var second = ui.CreateContext("registered-jagged-second", 240, 100);
        using var registrar = first.CreateDataModel("registrar").RegisterScalar<Quantity, ulong>(value => value.Value);
        using var model = second.CreateDataModel("isolated");
        Quantity[] editable = [new(5)];
        IReadOnlyList<Quantity>?[] lists = [editable];

        Assert.Throws<InvalidOperationException>(() => model.BindScalarLists("scores", lists));
        Assert.Empty(model.GetVariableKinds());
        model.RegisterScalar<Quantity, ulong>(value => value.Value).BindScalarLists("scores", lists);
        var cell = model.Variable("scores").At(0).At(0);
        Assert.True(cell.TryGetValue(out var value));
        Assert.Equal(5UL, Assert.IsType<ulong>(value));
        Assert.False(cell.TrySetValue(6UL));
        Assert.Equal(new Quantity(5), editable[0]);
        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => cell.TryGetValue(out _));
    }
}
