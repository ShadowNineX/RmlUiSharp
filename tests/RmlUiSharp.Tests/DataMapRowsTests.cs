namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataMapRowsTests
{
    [Fact]
    public void RuntimeMapRowsReplaceShapesAndRefreshExistingDataForViews()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-map-rows", 260, 100);
        var firstInput = new Dictionary<string, object?> { ["title"] = "First", ["private_key"] = true };
        using var model = context.CreateDataModel("model", allowMissingVariables: true)
            .Bind("sibling", "Unaffected")
            .BindMapRows("rows", [firstInput, new Dictionary<string, object?> { ["title"] = "Second", ["score"] = 2 }]);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model='model'>
                <div data-for='row : rows'><p class='item'>{{row.title}}|{{row.score}}</p></div>
                <div data-alias-selected='rows[0]'>
                    <button id='assign' data-event-click='selected.score = 17'/>
                </div>
            </body></rml>
            """).Show();
        context.Update();

        var rows = model.Variable("rows");
        var first = rows.At(0);
        var firstScore = first.Member("score");
        var namedScore = context.GetWritableDataModelVariable("model", "rows").At(0).Member("score");
        var third = rows.At(2);
        var firstDefinition = Assert.IsType<RmlDataVariableDefinition>(first.GetDefinition());
        Assert.Equal(RmlDataVariableKind.Array, rows.GetDefinition()?.Kind);
        Assert.Equal(2, rows.GetArraySize());
        Assert.True(rows.Member("size").TryGetValue(out var size));
        Assert.Equal(2, Assert.IsType<int>(size));
        Assert.Equal(["private_key", "title"], firstDefinition.MemberNames);
        Assert.Equal(["score", "title"], rows.At(1).GetDefinition()?.MemberNames);
        Assert.False(firstScore.TryGetValue(out _));
        Assert.Null(third.GetDefinition());
        Assert.Equal(["First|", "Second|2"], document.QueryAll(".item").Select(item => item.TextContent));
        firstInput["title"] = "Changed externally";
        Assert.True(first.Member("title").TryGetValue(out var copied));
        Assert.Equal("First", copied);

        model.ReplaceMapRows("rows",
        [
            new Dictionary<string, object?> { ["title"] = "Replaced first", ["score"] = 3.5 },
            new Dictionary<string, object?> { ["title"] = "Replaced second" }
        ]);
        Assert.True(model.IsDirty("rows"));
        Assert.False(model.IsDirty("sibling"));
        Assert.True(firstScore.TryGetValue(out var justAdded));
        Assert.Equal(3.5d, Assert.IsType<double>(justAdded));
        Assert.Equal(["private_key", "title"], firstDefinition.MemberNames);
        Assert.Equal(["score", "title"], first.GetDefinition()?.MemberNames);
        context.Update();
        Assert.Equal(["Replaced first|3.5", "Replaced second|"], document.QueryAll(".item").Select(item => item.TextContent));

        document["assign"].Click();
        Assert.True(firstScore.TryGetValue(out var nativeAssignment));
        Assert.Equal(17d, Assert.IsType<double>(nativeAssignment));
        Assert.True(namedScore.TrySetValue(18));
        Assert.False(model.IsDirty("sibling"));
        context.Update();
        Assert.Equal(["Replaced first|18", "Replaced second|"], document.QueryAll(".item").Select(item => item.TextContent));

        model.ReplaceMapRows("rows",
        [
            new Dictionary<string, object?> { ["title"] = "Shifted" },
            new Dictionary<string, object?>(),
            new Dictionary<string, object?> { ["title"] = "New last", ["score"] = 5 }
        ]);
        context.Update();
        Assert.Equal(3, rows.GetArraySize());
        Assert.Equal(RmlDataVariableKind.Struct, third.GetDefinition()?.Kind);
        Assert.Empty(rows.At(1).GetDefinition()!.MemberNames);
        Assert.False(firstScore.TryGetValue(out _));
        Assert.Equal(["Shifted|", "|", "New last|5"], document.QueryAll(".item").Select(item => item.TextContent));

        model.ReplaceMapRows("rows", [new Dictionary<string, object?> { ["title"] = "Only row" }]);
        context.Update();
        Assert.Equal(1, rows.GetArraySize());
        Assert.Null(third.GetDefinition());
        Assert.Equal(["Only row|"], document.QueryAll(".item").Select(item => item.TextContent));
    }

    [Fact]
    public void RejectedBatchPreservesRowsAndReadOnlyPolicySurvivesReplacement()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("map-rows-rollback", 100, 50);
        using var model = context.CreateDataModel("model").BindMapRows("rows",
        [
            new Dictionary<string, object?> { ["title"] = "Original" },
            new Dictionary<string, object?> { ["score"] = 9 }
        ], writable: false);
        context.Update();

        var root = context.GetWritableDataModelVariable("model", "rows");
        var title = root.At(0).Member("title");
        var owning = model.Variable("rows").At(0).Member("title");
        Assert.Throws<RmlException>(() => model.ReplaceMapRows("rows",
        [
            new Dictionary<string, object?> { ["title"] = "Would be changed" },
            new Dictionary<string, object?> { ["score"] = double.NaN }
        ]));
        Assert.Throws<ArgumentNullException>(() => model.ReplaceMapRows("rows",
            [new Dictionary<string, object?>(), null!]));
        Assert.Throws<RmlException>(() => model.BindMapRows("rows", []));
        Assert.False(model.IsDirty("rows"));
        Assert.Equal(2, root.GetArraySize());
        Assert.True(title.TryGetValue(out var original));
        Assert.Equal("Original", original);
        Assert.False(title.TrySetValue("Read only"));

        model.ReplaceMapRows("rows", [new Dictionary<string, object?> { ["title"] = "Replacement" }]);
        context.Update();
        Assert.False(owning.TrySetValue("Still read only"));
        Assert.False(model.IsDirty("rows"));
        Assert.True(title.TryGetValue(out var replacement));
        Assert.Equal("Replacement", replacement);

        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => owning.TryGetValue(out _));
        Assert.False(title.TryGetValue(out _));
        using var next = context.CreateDataModel("model")
            .BindMapRows("rows", [new Dictionary<string, object?> { ["title"] = "New model" }]);
        Assert.True(title.TryGetValue(out var current));
        Assert.Equal("New model", current);
        Assert.True(title.TrySetValue("Writable"));
    }
}
