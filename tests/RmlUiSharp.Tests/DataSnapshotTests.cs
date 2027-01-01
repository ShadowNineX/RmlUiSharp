using System.Globalization;
using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataSnapshotTests
{
    [Fact]
    public void WritableTreeAppliesRmlAndManagedWritesToExistingVariantLeaves()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("data-tree-writes", 240, 100);
        const ulong identifier = 9_007_199_254_740_993UL;
        var input = new Dictionary<string, object?> { ["value"] = "initial", ["samples"] = new object?[] { null } };
        using var model = context.CreateDataModel("model")
            .BindWritableDataTree("snapshot", new object?[] { input })
            .RegisterTransform("render_value", static values => values[0] switch
            {
                ulong number => number.ToString(CultureInfo.InvariantCulture),
                string text => text,
                null => "empty",
                _ => "unexpected"
            });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <p id="output">{{snapshot[0].value | render_value}}</p>
              <div data-alias-selected="snapshot[0]">
                <button id="write" data-event-click="selected.value = ev.value"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();

        var row = model.Variable("snapshot").At(0);
        var value = row.Member("value");
        var samples = row.Member("samples");
        var namedValue = context.GetWritableDataModelVariable("model", "snapshot").At(0).Member("value");
        Assert.Equal("initial", document["output"].TextContent);
        Assert.True(document["write"].DispatchEvent("click", new Dictionary<string, object?> { ["value"] = identifier }));
        Assert.True(model.IsDirty("snapshot"));
        Assert.True(value.TryGetValue(out var exact));
        Assert.Equal(identifier, Assert.IsType<ulong>(exact));
        Assert.Equal("initial", input["value"]);
        context.Update();
        Assert.Equal("9007199254740993", document["output"].TextContent);

        Assert.True(document["write"].DispatchEvent("click", new Dictionary<string, object?> { ["value"] = double.PositiveInfinity }));
        Assert.False(model.IsDirty("snapshot"));
        Assert.True(value.TryGetValue(out var retained));
        Assert.Equal(identifier, retained);

        Assert.True(namedValue.TrySetValue(null));
        Assert.True(model.IsDirty("snapshot"));
        Assert.True(value.TryGetValue(out var empty));
        Assert.Null(empty);
        Assert.Equal(RmlDataVariableKind.Scalar, value.GetDefinition()!.Kind);
        context.Update();
        Assert.Equal("empty", document["output"].TextContent);

        var stops = new RmlColorStopList([new(new(.5f, RmlUnit.Rad), new(64, 0, 32, 128))]);
        Assert.True(samples.At(0).TrySetValue(stops));
        Assert.True(samples.At(0).TryGetValue(out var decoration));
        var copiedStops = Assert.IsType<RmlColorStopList>(decoration);
        Assert.NotSame(stops, copiedStops);
        Assert.Equal(Assert.Single(stops), Assert.Single(copiedStops));
        Assert.True(samples.At(0).TrySetValue(null));
        Assert.Equal(Assert.Single(stops), Assert.Single(copiedStops));
        Assert.Equal(["samples", "value"], row.GetDefinition()!.MemberNames);
        Assert.Equal(1, samples.GetArraySize());
    }

    [Fact]
    public void RejectedWritesAndReplacementsPreserveTheTreeAndItsWritePolicy()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("data-tree-write-rollback", 240, 100);
        using var model = context.CreateDataModel("model")
            .BindWritableDataTree("snapshot", new object?[] { "initial", null })
            .BindDataTree("fixed_tree", new object?[] { 1 });
        context.Update();

        var root = model.Variable("snapshot");
        var value = root.At(0);
        var removed = root.At(1);
        var namedValue = context.GetWritableDataModelVariable("model", "snapshot").At(0);
        Assert.False(root.TrySetValue("another shape"));
        Assert.False(root.Member("size").TrySetValue(3));
        Assert.False(root.At(2).TrySetValue("new index"));
        Assert.False(value.TrySetValue(double.NaN));
        Assert.False(value.TrySetValue("\ud800"));
        Assert.False(namedValue.TrySetValue("\ud800"));
        Assert.Throws<RmlException>(() => model.ReplaceDataTree("snapshot", new object?[] { "prepared", float.NaN }));
        Assert.Throws<RmlException>(() => model.ReplaceDataTree("snapshot", new Dictionary<string, object?>()));
        Assert.False(model.IsDirty("snapshot"));
        Assert.Equal(2, root.GetArraySize());
        Assert.True(value.TryGetValue(out var original));
        Assert.Equal("initial", original);

        model.ReplaceDataTree("snapshot", new object?[] { null });
        model.ReplaceDataTree("fixed_tree", new object?[] { 2 });
        context.Update();
        Assert.True(value.TryGetValue(out var replacement));
        Assert.Null(replacement);
        Assert.False(removed.TryGetValue(out _));
        Assert.False(removed.TrySetValue(5));
        Assert.False(model.Variable("fixed_tree").At(0).TrySetValue(3));
        Assert.False(model.IsDirty("snapshot"));
        Assert.False(model.IsDirty("fixed_tree"));
        Assert.True(value.TrySetValue("\ufffd"));
        Assert.True(namedValue.TryGetValue(out var actual));
        Assert.Equal("\ufffd", actual);
        Assert.True(model.IsDirty("snapshot"));
    }

    [Fact]
    public void RecursiveDataTreeRendersMixedRowsAndReplacesTheirShapesInPlace()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("data-tree-snapshot", 240, 100);
        const ulong identifier = 9_007_199_254_740_993UL;
        var stops = new RmlColorStopList([new(new(.5f, RmlUnit.Rad), new(64, 0, 32, 128))]);
        var firstInput = new Dictionary<string, object?>
        {
            ["title"] = "One", ["payload"] = identifier, ["samples"] = new object?[] { null, new Vector2(1, 2), stops }
        };
        var secondInput = new Dictionary<string, object?> { ["title"] = "Two", ["payload"] = null, ["flag"] = true };
        var inputRows = new List<object?> { firstInput, secondInput };
        using var model = context.CreateDataModel("model")
            .BindDataTree("snapshot", new Dictionary<string, object?> { ["rows"] = inputRows, ["label"] = "initial" })
            .RegisterTransform("show_payload", static values => values[0] switch
            {
                ulong number => number.ToString(CultureInfo.InvariantCulture),
                string text => text,
                null => "empty",
                _ => "unexpected"
            });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <div data-for="row : snapshot.rows"><p class="row">{{row.title}}|{{row.payload | show_payload}}</p></div>
            </body></rml>
            """).Show();
        context.Update();

        var root = model.Variable("snapshot");
        var rows = root.Member("rows");
        var first = rows.At(0);
        var second = rows.At(1);
        var firstValue = first.Member("payload");
        var samples = first.Member("samples");
        var oldDefinition = first.GetDefinition();
        Assert.Equal(["label", "rows"], root.GetDefinition()!.MemberNames);
        Assert.Equal(RmlDataVariableKind.Array, rows.GetDefinition()!.Kind);
        Assert.Empty(rows.GetDefinition()!.MemberNames);
        Assert.Equal(2, rows.GetArraySize());
        Assert.Equal(["payload", "samples", "title"], oldDefinition!.MemberNames);
        Assert.Equal(["flag", "payload", "title"], second.GetDefinition()!.MemberNames);
        Assert.Equal(["One|9007199254740993", "Two|empty"], document.QueryAll(".row").Select(node => node.TextContent));
        Assert.True(firstValue.TryGetValue(out var exact));
        Assert.Equal(identifier, Assert.IsType<ulong>(exact));
        Assert.True(samples.Member("size").TryGetValue(out var size));
        Assert.Equal(3, Assert.IsType<int>(size));
        Assert.True(samples.At(0).TryGetValue(out var empty));
        Assert.Null(empty);
        Assert.True(samples.At(1).TryGetValue(out var vector));
        Assert.Equal(new Vector2(1, 2), Assert.IsType<Vector2>(vector));
        Assert.True(samples.At(2).TryGetValue(out var decoration));
        var copiedStops = Assert.IsType<RmlColorStopList>(decoration);
        Assert.NotSame(stops, copiedStops);
        Assert.Equal(Assert.Single(stops), Assert.Single(copiedStops));
        Assert.False(samples.At(3).TryGetValue(out _));
        Assert.False(firstValue.TrySetValue("write"));
        Assert.False(rows.Member("size").TrySetValue(0));
        Assert.False(model.IsDirty("snapshot"));

        firstInput["payload"] = "mutated";
        inputRows.Clear();
        Assert.Equal(2, rows.GetArraySize());
        Assert.True(firstValue.TryGetValue(out var unchanged));
        Assert.Equal(identifier, unchanged);

        model.ReplaceDataTree("snapshot", new Dictionary<string, object?>
        {
            ["rows"] = new object?[] { new Dictionary<string, object?> { ["title"] = "New", ["payload"] = "text" } },
            ["revision"] = 2
        });
        Assert.True(model.IsDirty("snapshot"));
        context.Update();
        Assert.Equal("New|text", Assert.Single(document.QueryAll(".row")).TextContent);
        Assert.Equal(["revision", "rows"], root.GetDefinition()!.MemberNames);
        Assert.Equal(["payload", "title"], first.GetDefinition()!.MemberNames);
        Assert.Equal(["payload", "samples", "title"], oldDefinition.MemberNames);
        Assert.True(firstValue.TryGetValue(out var replacement));
        Assert.Equal("text", replacement);
        Assert.Null(second.GetDefinition());
        Assert.Null(samples.GetArraySize());
    }

    [Fact]
    public void InvalidDataTreeSnapshotsLeaveThePreviousRootAndDirtyStateIntact()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("data-tree-rollback", 200, 80);
        var shared = new Dictionary<string, object?> { ["name"] = "retained" };
        using var model = context.CreateDataModel("model").BindDataTree("tree", new object?[] { shared, shared });
        context.Update();
        var root = model.Variable("tree");
        var leaf = root.At(0).Member("name");
        var secondLeaf = root.At(1).Member("name");
        Assert.Equal(RmlDataVariableKind.Array, root.GetDefinition()!.Kind);

        var cycle = new List<object?>();
        cycle.Add(cycle);
        object nested = "leaf";
        for (int i = 0; i < 64; i++)
            nested = new object?[] { nested };
        object repeated = "shared leaf";
        for (int i = 0; i < 16; i++)
            repeated = new object?[] { repeated, repeated };

        Assert.Throws<ArgumentException>(() => model.ReplaceDataTree("tree", cycle));
        Assert.Throws<ArgumentException>(() => model.ReplaceDataTree("tree", nested));
        Assert.Contains("65536 nodes", Assert.Throws<ArgumentException>(() => model.ReplaceDataTree("tree", repeated)).Message);
        Assert.Throws<ArgumentException>(() => model.ReplaceDataTree("tree", new object?[] { new Dictionary<string, object?> { ["bad.key"] = true } }));
        Assert.Throws<EncoderFallbackException>(() => model.ReplaceDataTree("tree", new object?[] { "\ud800" }));
        Assert.Throws<NotSupportedException>(() => model.ReplaceDataTree("tree", new object?[] { new object() }));
        Assert.Throws<RmlException>(() => model.ReplaceDataTree("tree", new object?[] { "prepared", new Vector2(1, float.NaN) }));
        Assert.Throws<RmlException>(() => model.ReplaceDataTree("tree", new Dictionary<string, object?>()));
        Assert.Throws<RmlException>(() => model.BindDataTree("tree", new object?[] { "duplicate" }));
        Assert.False(model.IsDirty("tree"));
        Assert.Equal(2, root.GetArraySize());
        Assert.True(leaf.TryGetValue(out var original));
        Assert.Equal("retained", original);
        Assert.True(secondLeaf.TryGetValue(out var other));
        Assert.Equal("retained", other);

        model.ReplaceDataTree("tree", Array.Empty<object?>());
        Assert.True(model.IsDirty("tree"));
        Assert.Equal(0, root.GetArraySize());
        Assert.False(leaf.TryGetValue(out _));
        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => root.GetArraySize());
    }
}
