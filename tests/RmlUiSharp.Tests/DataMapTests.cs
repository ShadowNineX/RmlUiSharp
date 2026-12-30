namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DataMapTests
{
    [Fact]
    public void ReplacingMapMembersRefreshesExistingRmlAndVariableAddresses()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-map", 240, 100);
        var initial = new Dictionary<string, object?> { ["enabled"] = true, ["title"] = "Ready" };
        using var model = context.CreateDataModel("model", allowMissingVariables: true)
            .Bind("sibling", "Untouched").BindMap("settings", initial);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model='model'>
                <p id='output'>{{settings.later}}</p>
                <button id='assign' data-event-click='settings.later = 17'/>
            </body></rml>
            """).Show();
        context.Update();

        var root = model.Variable("settings");
        var before = Assert.IsType<RmlDataVariableDefinition>(root.GetDefinition());
        var owning = root.Member("later");
        var named = context.GetWritableDataModelVariable("model", "settings").Member("later");
        Assert.Equal(RmlDataVariableKind.Struct, before.Kind);
        Assert.Equal(["enabled", "title"], before.MemberNames);
        Assert.Null(root.GetArraySize());
        Assert.Equal("", document["output"].TextContent);
        Assert.False(owning.TryGetValue(out _));
        Assert.False(named.TrySetValue(1));
        Assert.False(model.IsDirty("settings"));
        initial["title"] = "External edit";
        Assert.True(root.Member("title").TryGetValue(out var title));
        Assert.Equal("Ready", title);

        model.ReplaceMap("settings", new Dictionary<string, object?> { ["later"] = 2.5f });
        Assert.True(model.IsDirty("settings"));
        Assert.False(model.IsDirty("sibling"));
        Assert.Equal(["later"], root.GetDefinition()?.MemberNames);
        Assert.Equal(["enabled", "title"], before.MemberNames);
        Assert.True(owning.TryGetValue(out var added));
        Assert.Equal(2.5d, Assert.IsType<double>(added));
        context.Update();
        Assert.Equal("2.5", document["output"].TextContent);

        document["assign"].Click();
        Assert.True(owning.TryGetValue(out var fromRml));
        Assert.Equal(17d, Assert.IsType<double>(fromRml));
        context.Update();
        Assert.Equal("17", document["output"].TextContent);
        Assert.True(named.TrySetValue(4));
        Assert.True(owning.TrySetValue(9));
        Assert.False(model.IsDirty("sibling"));
        context.Update();
        Assert.Equal("9", document["output"].TextContent);

        Assert.False(named.TrySetValue(double.NaN));
        Assert.False(model.IsDirty("settings"));
        Assert.True(owning.TryGetValue(out var retained));
        Assert.Equal(9d, Assert.IsType<double>(retained));
        model.ReplaceMap("settings", new Dictionary<string, object?>());
        context.Update();
        Assert.Equal("", document["output"].TextContent);
        Assert.False(owning.TryGetValue(out _));
        Assert.False(named.TrySetValue(1));
        Assert.Empty(root.GetDefinition()!.MemberNames);
    }

    [Fact]
    public void InvalidMapBatchesAndBindingsPreserveTheLiveMap()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-map-rollback", 100, 50);
        using var model = context.CreateDataModel("model").BindMap("settings",
            new Dictionary<string, object?> { ["title"] = "Before", ["enabled"] = true }, writable: false);
        context.Update();
        var address = context.GetWritableDataModelVariable("model", "settings");

        Assert.Throws<RmlException>(() => model.ReplaceMap("settings", new Dictionary<string, object?>
        {
            ["title"] = "Lost update",
            ["not.addressable"] = true
        }));
        Assert.Throws<RmlException>(() => model.ReplaceMap("settings", new Dictionary<string, object?>
        {
            ["title"] = "Lost update",
            ["not_finite"] = double.PositiveInfinity
        }));
        Assert.Throws<RmlException>(() => model.BindMap("settings", new Dictionary<string, object?>
        {
            ["title"] = "Duplicate root"
        }));
        Assert.Throws<RmlException>(() => model.ReplaceMap("missing", new Dictionary<string, object?>()));
        Assert.False(model.IsDirty("settings"));
        Assert.Equal(["enabled", "title"], address.GetDefinition()?.MemberNames);
        Assert.True(address.Member("title").TryGetValue(out var before));
        Assert.Equal("Before", before);
        Assert.False(address.Member("title").TrySetValue("Read only"));

        model.ReplaceMap("settings", new Dictionary<string, object?> { ["title"] = "After" });
        Assert.True(model.IsDirty("settings"));
        context.Update();
        Assert.False(model.Variable("settings").Member("title").TrySetValue("Still read only"));
        Assert.False(model.IsDirty("settings"));
        Assert.True(address.Member("title").TryGetValue(out var after));
        Assert.Equal("After", after);
    }

    [Fact]
    public void MapAddressesRespectModelAndContextLifetime()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-map-lifetime", 100, 50);
        using var model = context.CreateDataModel("model")
            .BindMap("settings", new Dictionary<string, object?> { ["title"] = "First" });
        var owning = model.Variable("settings").Member("title");
        var named = context.GetWritableDataModelVariable("model", "settings").Member("title");

        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => owning.TryGetValue(out _));
        Assert.False(named.TryGetValue(out _));
        using var replacement = context.CreateDataModel("model")
            .BindMap("settings", new Dictionary<string, object?> { ["title"] = "Second" });
        Assert.True(named.TryGetValue(out var current));
        Assert.Equal("Second", current);
        Assert.True(named.TrySetValue("Updated"));
        Assert.Throws<ObjectDisposedException>(() => owning.TrySetValue("Stale"));
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => named.TrySetValue("Disposed"));
    }
}
