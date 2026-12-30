using System.Collections.ObjectModel;
using System.Globalization;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class VariantCollectionTests
{
    [Fact]
    public void RootVariantListPreservesTypesAndRefreshesObservableMembership()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("root-variant-list", 200, 80);
        const ulong identifier = 9_007_199_254_740_993UL;
        var items = new ObservableCollection<object?>(["ready", identifier, null]);
        using var model = context.CreateDataModel("model").BindVariants("results", items)
            .RegisterTransform("format_result", FormatResult);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <div data-for="result : results"><p class="result">{{result | format_result}}</p></div>
            </body></rml>
            """).Show();
        context.Update();

        var results = model.Variable("results");
        Assert.Equal(RmlDataVariableKind.Array, results.GetDefinition()!.Kind);
        Assert.Equal(3, results.GetArraySize());
        Assert.Equal(["ready", "9007199254740993", "empty"], document.QueryAll(".result").Select(item => item.TextContent));
        Assert.True(results.At(1).TryGetValue(out var exact));
        Assert.Equal(identifier, Assert.IsType<ulong>(exact));
        Assert.True(results.At(2).TryGetValue(out var empty));
        Assert.Null(empty);
        Assert.False(results.At(3).TrySetValue("missing"));
        Assert.False(model.IsDirty("results"));

        Assert.True(results.At(0).TrySetValue(ulong.MaxValue));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(items[0]));
        Assert.True(model.IsDirty("results"));
        items.RemoveAt(1);
        context.Update();
        Assert.Equal(["18446744073709551615", "empty"], document.QueryAll(".result").Select(item => item.TextContent));
        Assert.False(results.At(2).TryGetValue(out _));

        items.Clear();
        context.Update();
        Assert.Equal(0, results.GetArraySize());
        Assert.Empty(document.QueryAll(".result"));
        document.Close();
        model.Dispose();
        items.Add("retired");
        Assert.Throws<ObjectDisposedException>(() => results.At(0).TryGetValue(out _));
    }

    [Fact]
    public void RootVariantListsHonorReadOnlyAndCovariantArrayRules()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("root-variant-list-writes", 200, 80);
        string?[] names = ["initial"];
        using var model = context.CreateDataModel("model")
            .BindVariants("readonly", Array.AsReadOnly<object?>(["original"]))
            .BindVariants("names", names);
        context.Update();

        var readOnly = model.Variable("readonly").At(0);
        Assert.False(readOnly.TrySetValue("changed"));
        Assert.True(readOnly.TryGetValue(out var original));
        Assert.Equal("original", original);
        Assert.False(model.IsDirty("readonly"));

        var first = model.Variable("names").At(0);
        Assert.False(first.TrySetValue(ulong.MaxValue));
        Assert.False(first.TrySetValue("\ud800"));
        Assert.Equal("initial", names[0]);
        Assert.False(model.IsDirty("names"));
        Assert.True(first.TrySetValue(null));
        Assert.Null(names[0]);
        Assert.True(model.IsDirty("names"));

        context.Update();
        names[0] = "external";
        model.DirtyVariable("names");
        Assert.True(model.IsDirty("names"));
        Assert.True(first.TryGetValue(out var current));
        Assert.Equal("external", current);
    }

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
            .RegisterTransform("format_result", FormatResult);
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

    private static string FormatResult(ReadOnlySpan<object?> values) => values[0] switch
    {
        ulong number => number.ToString(CultureInfo.InvariantCulture),
        string text => text,
        null => "empty",
        _ => "unexpected"
    };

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
