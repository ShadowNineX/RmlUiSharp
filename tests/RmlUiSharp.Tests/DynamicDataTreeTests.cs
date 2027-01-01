namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DynamicDataTreeTests
{
    [Fact]
    public void LiveArrayAndMemberLookupFollowTheCurrentGraphWithoutRepublishing()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dynamic-data-tree", 240, 100);
        object? first = "first";
        object? second = "second";
        var firstLeaf = new RmlDataTreeLeaf(() => first, value => { first = value; return true; });
        var secondLeaf = new RmlDataTreeLeaf(() => second, value => { second = value; return true; });
        var fields = new Dictionary<string, RmlDataTreeNode> { ["value"] = firstLeaf };
        var structure = new RmlDataTreeObject(() => [.. fields.Keys], key => fields.GetValueOrDefault(key));
        var rows = new List<RmlDataTreeNode> { structure };
        using var model = context.CreateDataModel("model")
            .BindDynamicDataTree("rows", new RmlDataTreeArray(() => rows.Count, index => rows[index]));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <div id="label" data-attr-title="rows[0].value"/>
              <div data-alias-selected="rows[0]">
                <button id="write" data-event-click="selected.value = 'from RML'"/>
              </div>
              <div data-for="row : rows"><p class="item"/></div>
            </body></rml>
            """).Show();
        context.Update();

        var root = model.Variable("rows");
        var row = root.At(0);
        var value = row.Member("value");
        Assert.Equal(1, root.GetArraySize());
        Assert.True(root.Member("size").TryGetValue(out var size));
        Assert.Equal(1, size);
        Assert.Equal(["value"], row.GetDefinition()!.MemberNames);
        Assert.Equal("first", document["label"].GetAttribute("title"));
        Assert.Single(document.QueryAll(".item"));

        fields["value"] = secondLeaf;
        fields["label"] = new RmlDataTreeLeaf(() => "read only");
        rows.Add(structure);
        Assert.Equal(2, root.GetArraySize());
        Assert.Equal(["value", "label"], row.GetDefinition()!.MemberNames);
        Assert.True(value.TryGetValue(out var updated));
        Assert.Equal("second", updated);
        Assert.False(row.Member("label").TrySetValue("cannot change"));
        Assert.False(value.TrySetValue("\ud800"));
        Assert.False(model.IsDirty("rows"));
        model.DirtyVariable("rows");
        context.Update();
        Assert.Equal("second", document["label"].GetAttribute("title"));
        Assert.Equal(2, document.QueryAll(".item").Count);

        Assert.True(document["write"].DispatchEvent("click"));
        Assert.Equal("first", first);
        Assert.Equal("from RML", second);
        var named = context.GetWritableDataModelVariable("model", "rows").At(0).Member("value");
        Assert.True(named.TrySetValue("from C#"));
        Assert.Equal("from C#", second);

        fields["value"] = new RmlDataTreeArray(() => 1, _ => firstLeaf);
        Assert.False(value.TrySetValue("wrong kind"));
        Assert.Equal(RmlDataVariableKind.Array, value.GetDefinition()!.Kind);
        Assert.Equal(1, value.GetArraySize());
        Assert.True(value.At(0).TryGetValue(out var nested));
        Assert.Equal("first", nested);
        rows.Clear();
        Assert.Null(value.GetDefinition());
        Assert.False(named.TrySetValue("missing"));
        Assert.Equal("from C#", second);
        model.DirtyVariable("rows");
        context.Update();
        Assert.Empty(document.QueryAll(".item"));
    }

    [Fact]
    public void MarkingTheRootDirtyRetriesAnArrayProviderAfterAViewUpdateFails()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dynamic-data-array-errors", 240, 100);
        var failure = new InvalidOperationException("Length provider failed.");
        bool fail = false;
        int count = 1;
        var item = new RmlDataTreeLeaf(() => 42);
        using var model = context.CreateDataModel("model")
            .BindDynamicDataTree("rows", new RmlDataTreeArray(() => fail ? throw failure : count, _ => item));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><div data-for="row : rows"><p class="item"/></div></body></rml>
            """).Show();
        context.Update();
        Assert.Single(document.QueryAll(".item"));

        fail = true;
        model.DirtyVariable("rows");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(context.Update));

        fail = false;
        count = 2;
        model.DirtyVariable("rows");
        context.Update();
        Assert.Equal(2, document.QueryAll(".item").Count);
    }

    [Fact]
    public void DynamicLookupsCaptureProviderErrorsAndLeaveTheBindingUsable()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dynamic-data-errors", 240, 100);
        using var model = context.CreateDataModel("model");
        var failure = new InvalidOperationException("Provider failed.");
        bool fail = false;
        bool reenter = false;
        string name = "value";
        var root = new RmlDataTreeObject(() => [name], _ =>
        {
            if (fail) throw failure;
            if (reenter) model.DirtyVariable("root");
            return new RmlDataTreeLeaf(() => 42);
        });
        model.BindDynamicDataTree("root", root);
        Assert.Throws<RmlException>(() => model.BindDynamicDataTree("root", root));
        var variable = model.Variable("root");
        var child = variable.Member("value");
        context.Update();
        fail = true;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => child.TryGetValue(out _)));
        fail = false;
        reenter = true;
        Assert.Throws<InvalidOperationException>(() => child.TryGetValue(out _));
        reenter = false;
        name = "invalid.name";
        Assert.Throws<InvalidOperationException>(() => variable.GetDefinition());
        name = "value";
        Assert.Equal(["value"], variable.GetDefinition()!.MemberNames);
        Assert.True(child.TryGetValue(out var value));
        Assert.Equal(42, value);
        Assert.False(model.IsDirty("root"));
        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => child.TryGetValue(out _));
    }
}
