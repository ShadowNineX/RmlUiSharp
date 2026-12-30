using System.Collections.ObjectModel;
using System.Globalization;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class VariantCollectionTests
{
    [Fact]
    public void VariantCollectionsRenderMixedItemsAndFollowObservableListReplacement()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variant-collection", 200, 80);
        const ulong identifier = 9_007_199_254_740_993UL;
        var original = new ObservableCollection<object?>(["ready", identifier, null]);
        var row = new ResultRow(original);
        context.RegisterDataStructure<ResultRow>(schema => schema.CollectionOfVariants("results", row => row.Results));
        using var model = context.CreateDataModel("model")
            .BindStructure("row", row)
            .RegisterTransform("format_result", static values => values[0] switch
            {
                ulong number => number.ToString(CultureInfo.InvariantCulture),
                string text => text,
                null => "empty",
                _ => "unexpected"
            });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <div data-for="result : row.results"><p class="result">{{result | format_result}}</p></div>
            </body></rml>
            """).Show();
        context.Update();

        var results = model.Variable("row").Member("results");
        var first = results.At(0);
        var second = results.At(1);
        Assert.Equal(3, results.GetArraySize());
        Assert.Equal(["ready", "9007199254740993", "empty"], document.QueryAll(".result").Select(item => item.TextContent));
        Assert.True(second.TryGetValue(out var exact));
        Assert.Equal(identifier, Assert.IsType<ulong>(exact));
        Assert.True(results.At(2).TryGetValue(out var empty));
        Assert.Null(empty);
        Assert.False(results.At(3).TryGetValue(out _));
        Assert.False(results.At(3).TrySetValue("out of range"));
        Assert.False(model.IsDirty("row"));

        Assert.True(first.TrySetValue(ulong.MaxValue));
        Assert.True(model.IsDirty("row"));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(original[0]));
        context.Update();
        Assert.Equal("18446744073709551615", document.QueryAll(".result")[0].TextContent);

        row.Results = Array.AsReadOnly<object?>(["replacement"]);
        Assert.True(model.IsDirty("row"));
        context.Update();
        Assert.Equal("replacement", Assert.Single(document.QueryAll(".result")).TextContent);
        Assert.True(first.TryGetValue(out var current));
        Assert.Equal("replacement", current);
        Assert.False(second.TryGetValue(out _));
        Assert.False(first.TrySetValue("read-only"));
        original.Add("detached");
        Assert.False(model.IsDirty("row"));

        row.Results = null;
        context.Update();
        Assert.Equal(0, results.GetArraySize());
        Assert.Empty(document.QueryAll(".result"));
    }

    [Fact]
    public void VariantCollectionsRejectIncompatibleAssignmentsToCovariantArrays()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variant-collection-array", 200, 80);
        string?[] values = ["ready"];
        using var model = context.CreateDataModel("model").BindStructure("row", new ResultRow(values),
            schema => schema.CollectionOfVariants("results", row => row.Results));
        context.Update();
        var first = model.Variable("row").Member("results").At(0);

        Assert.False(first.TrySetValue(ulong.MaxValue));
        Assert.False(first.TrySetValue("\ud800"));
        Assert.Equal("ready", values[0]);
        Assert.False(model.IsDirty("row"));

        Assert.True(first.TrySetValue("changed"));
        Assert.Equal("changed", values[0]);
        Assert.True(first.TrySetValue(null));
        Assert.Null(values[0]);
        Assert.True(model.IsDirty("row"));
    }

    private sealed class ResultRow(IReadOnlyList<object?>? results) : RmlObservableObject
    {
        private IReadOnlyList<object?>? _results = results;
        public IReadOnlyList<object?>? Results
        {
            get => _results;
            set => SetProperty(ref _results, value);
        }
    }
}
