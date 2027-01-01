namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StructureEnumTests
{
    [Fact]
    public void ReferenceMembersUseCheckedEnumConversionsAndDoNotRegisterACodec()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-enum", 200, 80);
        var first = new Row();
        var second = new Row();
        using var model = context.CreateDataModel("model")
            .BindStructures("rows", new[] { first, second }, schema => schema
                .MemberEnum("mode", row => row.Mode, (row, value) => row.Mode = value));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><p id="output">{{rows[0].mode}}</p>
            <div data-alias-selected="rows[0]"><button id="write" data-event-click="selected.mode = 255"/></div>
            </body></rml>
            """).Show();
        context.Update();

        var mode = model.Variable("rows").At(0).Member("mode");
        Assert.Equal("1", document["output"].TextContent);
        Assert.Null(context.GetRegisteredScalarDefinition<Mode>());
        Assert.False(mode.TrySetValue(-1L));
        Assert.False(mode.TrySetValue(256));
        Assert.False(mode.TrySetValue(1.5d));
        Assert.False(mode.TrySetValue("2trailing"));
        Assert.False(mode.TrySetValue(null));
        Assert.Equal(Mode.Initial, first.Mode);
        Assert.False(model.IsDirty("rows"));

        document["write"].Click();
        Assert.Equal((Mode)255, first.Mode);
        Assert.Equal(Mode.Initial, second.Mode);
        Assert.True(mode.TryGetValue(out var exact));
        Assert.Equal(255L, Assert.IsType<long>(exact));
        Assert.True(model.IsDirty("rows"));
        context.Update();
        Assert.Equal("255", document["output"].TextContent);
    }

    [Fact]
    public void ValueMembersKeepFullUnsignedWidthAndReplaceOnlyWritableRows()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("value-structure-enum", 200, 80);
        var rows = new[] { new ValueRow("original", Wide.Maximum) };
        void Configure(RmlValueStructure<ValueRow> schema) => schema
            .MemberEnum("mode", row => row.Mode, (row, value) => row with { Mode = value });
        using var model = context.CreateDataModel("model")
            .BindValueStructures("rows", rows, Configure)
            .BindValueStructures("readonly_rows", Array.AsReadOnly(rows), Configure);
        context.Update();

        var mode = model.Variable("rows").At(0).Member("mode");
        Assert.True(mode.TryGetValue(out var original));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(original));
        Assert.False(model.Variable("readonly_rows").At(0).Member("mode").TrySetValue(0));
        Assert.False(mode.TrySetValue("18446744073709551616"));
        Assert.False(mode.TrySetValue(double.PositiveInfinity));
        Assert.False(model.IsDirty("rows"));
        Assert.False(model.IsDirty("readonly_rows"));
        Assert.Equal(new ValueRow("original", Wide.Maximum), rows[0]);

        const ulong exact = 9_223_372_036_854_775_809UL;
        Assert.True(mode.TrySetValue("9223372036854775809"));
        Assert.Equal(new ValueRow("original", (Wide)exact), rows[0]);
        Assert.True(mode.TryGetValue(out var replacement));
        Assert.Equal(exact, Assert.IsType<ulong>(replacement));
        Assert.True(model.IsDirty("rows"));
    }

    private enum Mode : byte { Initial = 1 }
    private enum Wide : ulong { Maximum = ulong.MaxValue }
    private sealed class Row { public Mode Mode { get; set; } = Mode.Initial; }
    private readonly record struct ValueRow(string Label, Wide Mode);
}
