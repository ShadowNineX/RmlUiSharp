namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataListMapTests
{
    [Fact]
    public void ContextDefinitionSurvivesItsRegistrarAndSharesShapeWithoutSharingSamples()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-list-map", 200, 80);
        using (var registrar = context.CreateDataModel("registrar"))
        {
            registrar.RegisterListMapDefinition("channels", ["west", "east"]);
            Assert.Throws<RmlException>(() => registrar.RegisterListMapDefinition("channels", ["other"]));
        }

        var source = new double[] { 1, 2 };
        using var first = context.CreateDataModel("first")
            .Bind("sibling", true)
            .BindListMap("samples", "channels", new Dictionary<string, double[]> { ["east"] = source, ["west"] = [8] });
        using var second = context.CreateDataModel("second")
            .BindListMap("samples", "channels", new Dictionary<string, List<double>> { ["east"] = [7], ["west"] = [9, 10] });
        var root = first.Variable("samples");
        var firstEast = root.Member("east");
        var namedEast = context.GetWritableDataModelVariable("first", "samples").Member("east");
        var third = firstEast.At(2);
        var originalWest = root.Member("west").At(0);
        Assert.Equal(RmlDataVariableKind.Struct, root.GetDefinition()?.Kind);
        Assert.Equal(["east", "west"], root.GetDefinition()?.MemberNames);
        Assert.Equal(["east", "west"], second.Variable("samples").GetDefinition()?.MemberNames);
        Assert.Equal(RmlDataVariableKind.Array, firstEast.GetDefinition()?.Kind);
        Assert.Equal(2, namedEast.GetArraySize());
        Assert.True(namedEast.Member("size").TryGetValue(out var size));
        Assert.Equal(2, Assert.IsType<int>(size));
        Assert.Null(third.GetDefinition());
        source[0] = 50;

        const string markup = """
            <rml><body data-model="MODEL">
              <div data-for="sample : samples.east"><span class="sample">{{sample}}</span></div>
              <div data-alias-east="samples.east[0]"><button id="write" data-event-click="east = 50"/></div>
            </body></rml>
            """;
        using var a = context.LoadDocumentFromMemory(markup.Replace("MODEL", "first", StringComparison.Ordinal)).Show();
        using var b = context.LoadDocumentFromMemory(markup.Replace("MODEL", "second", StringComparison.Ordinal)).Show();
        context.Update();
        Assert.Equal(["1", "2"], Samples(a));
        Assert.Equal(["7"], Samples(b));

        Assert.False(firstEast.At(0).TrySetValue(50));
        Assert.False(namedEast.At(0).TrySetValue(50));
        a["write"].Click();
        Assert.False(first.IsDirty("samples"));
        context.Update();
        Assert.Equal(["1", "2"], Samples(a));

        Assert.Throws<RmlException>(() => first.ReplaceListMap("samples",
            new Dictionary<string, double[]> { ["east"] = [3], ["west"] = [double.NaN] }));
        Assert.Throws<RmlException>(() => first.ReplaceListMap("samples",
            new Dictionary<string, IReadOnlyList<double>> { ["east"] = [3], ["other"] = [4] }));
        Assert.False(first.IsDirty("samples"));
        Assert.Equal(["1", "2"], Samples(a));
        Assert.True(originalWest.TryGetValue(out var unchanged));
        Assert.Equal(8d, Assert.IsType<double>(unchanged));

        first.ReplaceListMap("samples", new Dictionary<string, List<double>> { ["east"] = [3, 4, 5], ["west"] = [] });
        Assert.True(first.IsDirty("samples"));
        Assert.False(first.IsDirty("sibling"));
        Assert.False(second.IsDirty("samples"));
        Assert.Equal(3, namedEast.GetArraySize());
        Assert.True(third.TryGetValue(out var sample));
        Assert.Equal(5d, Assert.IsType<double>(sample));
        Assert.False(originalWest.TryGetValue(out _));
        context.Update();
        Assert.Equal(["3", "4", "5"], Samples(a));
        Assert.Equal(["7"], Samples(b));

        Assert.True(context.RemoveNativeDataModel("first"));
        Assert.Null(namedEast.GetDefinition());
        Assert.Throws<ObjectDisposedException>(() => third.TryGetValue(out _));
        Assert.Equal(["7"], Samples(b));
    }

    [Fact]
    public void DefinitionNamesAreExactAndScopedToTheLiveContext()
    {
        using var ui = RmlUi.Create();
        using (var context = ui.CreateContext("list-map-scope", 200, 80))
        {
            using var model = context.CreateDataModel("model");
            model.RegisterListMapDefinition("channels", ["east", "west"]);
            model.RegisterListMapDefinition("Channels", ["other"]);
            Assert.Throws<RmlException>(() => model.BindListMap("first", "Channels", Channels([], [])));
            Assert.Empty(model.GetVariableKinds());
            model.BindListMap("first", "channels", Channels([], []));

            using var another = ui.CreateContext("another-context", 200, 80);
            using var isolated = another.CreateDataModel("model");
            Assert.Throws<RmlException>(() => isolated.BindListMap("first", "channels", Channels([], [])));
        }

        using var reopened = ui.CreateContext("list-map-scope", 200, 80);
        using var next = reopened.CreateDataModel("model");
        Assert.Throws<RmlException>(() => next.BindListMap("first", "channels", Channels([], [])));
        next.RegisterListMapDefinition("channels", ["east", "west"]).BindListMap("first", "channels", Channels([], []));
    }

    private static Dictionary<string, IReadOnlyList<double>> Channels(IReadOnlyList<double> east, IReadOnlyList<double> west) =>
        new() { ["east"] = east, ["west"] = west };

    private static IEnumerable<string> Samples(RmlDocument document) =>
        document.QueryAll(".sample").Select(item => item.TextContent);
}
