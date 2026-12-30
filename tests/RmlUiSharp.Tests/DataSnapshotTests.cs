using System.Globalization;
using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataSnapshotTests
{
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
