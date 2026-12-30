using System.Globalization;
using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StructureVariantTests
{
    [Fact]
    public void StructuredVariantsRenderExactTypesAndAcceptNativeWritesPerRow()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-variants", 200, 80);
        const ulong identifier = 9_007_199_254_740_993UL;
        var first = new Row("ready");
        var second = new Row("other");
        using var model = context.CreateDataModel("model")
            .BindStructure("workspace", new Workspace([first, second]), schema => schema
                .Collection("rows", value => value.Rows, row => row
                    .MemberVariant("selection", value => value.Selection, (value, selection) => value.Selection = selection)
                    .MemberVariant("readonly_selection", value => value.Selection)))
            .RegisterTransform("format_selection", static values => values[0] switch
            {
                ulong number => number.ToString(CultureInfo.InvariantCulture),
                string text => text,
                null => "empty",
                _ => "unexpected"
            });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <p id="first">{{workspace.rows[0].selection | format_selection}}</p>
              <div data-alias-row="workspace.rows[0]">
                <button id="edit" data-event-click="row.selection = ev.replacement"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();

        var firstRow = model.Variable("workspace").Member("rows").At(0);
        var selection = firstRow.Member("selection");
        Assert.Equal("ready", document["first"].TextContent);
        Assert.Equal(RmlDataVariableKind.Scalar, selection.GetDefinition()!.Kind);
        Assert.False(firstRow.Member("readonly_selection").TrySetValue("rejected"));
        Assert.False(model.IsDirty("workspace"));

        Assert.True(document["edit"].DispatchEvent("click", new Dictionary<string, object?> { ["replacement"] = identifier }));
        Assert.Equal(identifier, Assert.IsType<ulong>(first.Selection));
        Assert.Equal("other", second.Selection);
        Assert.True(model.IsDirty("workspace"));
        context.Update();
        Assert.Equal("9007199254740993", document["first"].TextContent);
        Assert.True(selection.TryGetValue(out var exact));
        Assert.Equal(identifier, Assert.IsType<ulong>(exact));

        Assert.True(selection.TrySetValue(null));
        Assert.True(model.IsDirty("workspace"));
        context.Update();
        Assert.Equal("empty", document["first"].TextContent);
        Assert.True(selection.TryGetValue(out var empty));
        Assert.Null(empty);
        Assert.False(firstRow.Member("missing").TryGetValue(out _));
    }

    [Fact]
    public void StructuredVariantWritesRejectMalformedTextWithoutReplacingIt()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-variant-text", 200, 80);
        var row = new Row("original");
        int writes = 0;
        using var model = context.CreateDataModel("model").BindStructure("row", row, schema => schema
            .MemberVariant("selection\ufffd", row => row.Selection, (row, value) =>
            {
                row.Selection = value;
                writes++;
            }));
        context.Update();
        var root = model.Variable("row");
        var selection = root.Member("selection\ufffd");

        Assert.False(selection.TrySetValue("\ud800"));
        Assert.False(root.Member("selection\ud800").TrySetValue("rejected"));
        Assert.Equal("original", row.Selection);
        Assert.Equal(0, writes);
        Assert.False(model.IsDirty("row"));

        Assert.True(selection.TrySetValue("\ufffd"));
        Assert.Equal("\ufffd", row.Selection);
        Assert.Equal(1, writes);
        Assert.True(model.IsDirty("row"));
    }

    [Fact]
    public void NamedManagedVariantWritesRejectMalformedValuesWithoutDirtying()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("named-structure-variant-text", 200, 80);
        var row = new Row("original");
        int writes = 0;
        using var model = context.CreateDataModel("model").BindStructure("row", row, schema => schema
            .MemberVariant("selection", row => row.Selection, (row, value) =>
            {
                row.Selection = value;
                writes++;
            }));
        context.Update();
        var selection = context.GetWritableDataModelVariable("model", "row").Member("selection");

        Assert.False(selection.TrySetValue("\ud800"));
        Assert.Equal("original", row.Selection);
        Assert.Equal(0, writes);
        Assert.False(model.IsDirty("row"));

        Assert.True(selection.TrySetValue("\ufffd"));
        Assert.Equal("\ufffd", row.Selection);
        Assert.Equal(1, writes);
        Assert.True(model.IsDirty("row"));
    }

    [Fact]
    public void StructuredVariantReadsDoNotResolveMalformedPathsToReplacementCharacters()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-variant-read-path", 200, 80);
        int reads = 0;
        using var model = context.CreateDataModel("model").BindStructure("row", new Row("exact"), schema => schema
            .Structure("outer\ufffd", row => row, inner => inner.MemberVariant("selection\ufffd", row =>
            {
                reads++;
                return row.Selection;
            }))
            .Member("legacy\ufffd", _ => "legacy"));
        var root = model.Variable("row");
        var invalidLeaf = root.Member("outer\ufffd").Member("selection\ud800");
        var invalidParent = root.Member("outer\ud800").Member("selection\ufffd");
        Assert.False(invalidLeaf.TryGetValue(out _));
        Assert.Null(invalidLeaf.GetDefinition());
        Assert.False(invalidParent.TryGetValue(out _));
        Assert.Null(invalidParent.GetDefinition());
        Assert.Equal(0, reads);

        var genuine = root.Member("outer\ufffd").Member("selection\ufffd");
        Assert.Equal(RmlDataVariableKind.Scalar, genuine.GetDefinition()!.Kind);
        Assert.Equal(0, reads);
        Assert.True(genuine.TryGetValue(out var value));
        Assert.Equal("exact", value);
        Assert.Equal(1, reads);
        Assert.True(root.Member("legacy\ud800").TryGetValue(out var legacy));
        Assert.Equal("legacy", legacy);
    }

    [Fact]
    public void StructuredVariantRecipeSurvivesFailedRefreshAndAnotherModelsDisposal()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("structure-variant-recipe", 200, 80);
        var setterFailure = new FormatException("Rejected selection");
        context.RegisterDataStructure<Row>(schema => schema.MemberVariant("selection", row => row.Selection, (row, value) =>
        {
            if (value is false) throw setterFailure;
            row.Selection = value;
        }));
        var previous = new Row("previous");
        var current = previous;
        using var first = context.CreateDataModel("first")
            .BindStructureFunc("row", () => current, schema => schema.UseRegisteredSchema());
        var survivor = new Row(true);
        using var second = context.CreateDataModel("second").BindStructure("row", survivor);
        var selection = first.Variable("row").Member("selection");
        var survivingSelection = second.Variable("row").Member("selection");
        context.Update();

        current = null!;
        Assert.Throws<ArgumentException>(() => first.DirtyVariable("row"));
        Assert.False(selection.TrySetValue(new Vector2(1, float.NaN)));
        Assert.Same(setterFailure, Assert.Throws<FormatException>(() => selection.TrySetValue(false)));
        Assert.False(first.IsDirty("row"));
        Assert.True(selection.TryGetValue(out var retained));
        Assert.Equal("previous", retained);

        previous.Selection = "\ud800";
        Assert.Throws<EncoderFallbackException>(() => selection.TryGetValue(out _));
        previous.Selection = double.NaN;
        Assert.False(selection.TryGetValue(out _));
        previous.Selection = "previous";

        current = new Row(ulong.MaxValue);
        first.DirtyVariable("row");
        context.Update();
        Assert.True(selection.TryGetValue(out var replacement));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(replacement));
        Assert.Equal("previous", previous.Selection);

        Assert.True(context.UnregisterDataStructure<Row>());
        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => selection.TryGetValue(out _));
        Assert.True(survivingSelection.TrySetValue("still live"));
        Assert.Equal("still live", survivor.Selection);
        Assert.True(second.IsDirty("row"));
    }

    private sealed class Row(object? selection)
    {
        public object? Selection { get; set; } = selection;
    }

    private sealed record Workspace(IReadOnlyList<Row> Rows);
}
