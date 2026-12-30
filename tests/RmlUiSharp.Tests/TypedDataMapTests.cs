using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TypedDataMapTests
{
    [Fact]
    public void MapMembersPreserveExactTypesAndUseCheckedNativeAssignments()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("typed-map", 200, 80);
        var color = new RmlColor(1, 2, 3, 4);
        using var model = context.CreateDataModel("model").BindMap("settings", new Dictionary<string, object?>
        {
            ["legacy"] = 3,
            ["count"] = uint.MaxValue,
            ["offset"] = long.MinValue,
            ["id"] = ulong.MaxValue,
            ["pair"] = new Vector2(1, 2),
            ["position"] = new Vector3(3, 4, 5),
            ["bounds"] = new Vector4(6, 7, 8, 9),
            ["tint"] = color,
            ["linear_tint"] = new RmlColorF(0, .25f, .5f, 1)
        });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="edit" data-event-click="settings.id = ev.replacement"/></body></rml>
            """).Show();
        context.Update();

        var root = model.Variable("settings");
        var id = root.Member("id");
        var count = root.Member("count");
        var offset = root.Member("offset");
        var position = root.Member("position");
        var tint = root.Member("tint");
        Assert.Equal(RmlDataVariableKind.Struct, root.GetDefinition()!.Kind);
        Assert.Equal(RmlDataVariableKind.Scalar, tint.GetDefinition()!.Kind);
        Assert.Equal(3d, Read<double>(root.Member("legacy")));
        Assert.Equal(uint.MaxValue, Read<uint>(count));
        Assert.Equal(long.MinValue, Read<long>(offset));
        Assert.Equal(ulong.MaxValue, Read<ulong>(id));
        Assert.Equal(new Vector2(1, 2), Read<Vector2>(root.Member("pair")));
        Assert.Equal(new Vector3(3, 4, 5), Read<Vector3>(position));
        Assert.Equal(new Vector4(6, 7, 8, 9), Read<Vector4>(root.Member("bounds")));
        Assert.Equal(color, Read<RmlColor>(tint));
        Assert.Equal(new RmlColorF(0, .25f, .5f, 1), Read<RmlColorF>(root.Member("linear_tint")));

        Assert.False(id.TrySetValue(-1L));
        Assert.False(id.TrySetValue("18446744073709551616"));
        Assert.False(id.TrySetValue(1.25));
        Assert.False(id.TrySetValue(null));
        Assert.False(count.TrySetValue(4_294_967_296UL));
        Assert.False(offset.TrySetValue("9223372036854775808"));
        Assert.False(position.TrySetValue(new Vector3(3, float.NaN, 5)));
        Assert.False(position.TrySetValue(new Vector2(3, 4)));
        Assert.False(tint.TrySetValue(new RmlColorF(0, 0, 0, 1)));
        Assert.False(model.IsDirty("settings"));
        Assert.Equal(ulong.MaxValue, Read<ulong>(id));
        Assert.Equal(uint.MaxValue, Read<uint>(count));
        Assert.Equal(long.MinValue, Read<long>(offset));
        Assert.Equal(new Vector3(3, 4, 5), Read<Vector3>(position));
        Assert.Equal(color, Read<RmlColor>(tint));

        const ulong replacement = 9_007_199_254_740_993UL;
        Assert.True(document["edit"].DispatchEvent("click", new Dictionary<string, object?> { ["replacement"] = replacement }));
        Assert.True(model.IsDirty("settings"));
        Assert.Equal(replacement, Read<ulong>(id));
        Assert.True(offset.TrySetValue("9223372036854775807"));
        Assert.Equal(long.MaxValue, Read<long>(offset));
        Assert.True(count.TrySetValue(2d));
        Assert.Equal(2u, Read<uint>(count));
        Assert.True(position.TrySetValue(new Vector3(0, 1, 2)));
        Assert.Equal(new Vector3(0, 1, 2), Read<Vector3>(position));
        Assert.True(root.Member("legacy").TrySetValue("3.5suffix"));
        Assert.Equal(3.5d, Read<double>(root.Member("legacy")));
    }

    [Fact]
    public void TypedMapReplacementRejectsInvalidBatchesAndRetainsReadOnlyPolicy()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("typed-map-replacement", 200, 80);
        using var model = context.CreateDataModel("model")
            .BindMap("settings", new Dictionary<string, object?> { ["id"] = ulong.MaxValue }, writable: false)
            .BindMapRows("rows",
            [
                new Dictionary<string, object?> { ["position"] = Vector2.One },
                new Dictionary<string, object?> { ["id"] = long.MinValue }
            ]);
        context.Update();

        var id = model.Variable("settings").Member("id");
        var rows = model.Variable("rows");
        var position = rows.At(0).Member("position");
        var rowId = rows.At(1).Member("id");
        Assert.Throws<RmlException>(() => model.ReplaceMap("settings", new Dictionary<string, object?>
        {
            ["id"] = 2L,
            ["empty"] = null
        }));
        Assert.Throws<RmlException>(() => model.ReplaceMapRows("rows",
        [
            new Dictionary<string, object?> { ["position"] = Vector2.Zero },
            new Dictionary<string, object?> { ["tint"] = new RmlColorF(0, float.PositiveInfinity, 0, 1) }
        ]));
        Assert.False(model.IsDirty("settings"));
        Assert.False(model.IsDirty("rows"));
        Assert.Equal(ulong.MaxValue, Read<ulong>(id));
        Assert.Equal(Vector2.One, Read<Vector2>(position));
        Assert.Equal(long.MinValue, Read<long>(rowId));

        model.ReplaceMap("settings", new Dictionary<string, object?> { ["id"] = long.MaxValue });
        model.ReplaceMapRows("rows",
        [
            new Dictionary<string, object?> { ["position"] = new Vector2(2, 3) }
        ]);
        Assert.True(model.IsDirty("settings"));
        Assert.True(model.IsDirty("rows"));
        context.Update();
        Assert.False(id.TrySetValue(0L));
        Assert.False(model.IsDirty("settings"));
        Assert.Equal(long.MaxValue, Read<long>(id));
        Assert.False(rowId.TryGetValue(out _));
        Assert.True(position.TrySetValue(Vector2.Zero));
        Assert.Equal(Vector2.Zero, Read<Vector2>(position));
        Assert.True(model.IsDirty("rows"));
    }

    private static T Read<T>(RmlDataVariable variable)
    {
        Assert.True(variable.TryGetValue(out var value));
        return Assert.IsType<T>(value);
    }
}
