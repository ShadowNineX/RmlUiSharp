using System.Globalization;
using System.Runtime.CompilerServices;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LiveDataTreeTests
{
    [Fact]
    public void LiveLeavesReadCallerStateAndApplyRmlAndDirectWrites()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("live-data-tree", 240, 100);
        const ulong identifier = 9_007_199_254_740_993UL;
        object? current = "initial";
        int reads = 0;
        int writes = 0;
        var live = new RmlDataTreeLeaf(() => { reads++; return current; }, input =>
        {
            writes++;
            if (input is "denied") return false;
            current = input;
            return true;
        });
        using var model = context.CreateDataModel("model")
            .BindLiveDataTree("snapshot", new object?[]
            {
                new Dictionary<string, object?> { ["value"] = live, ["label"] = "copied" },
                new Dictionary<string, object?> { ["other"] = new RmlDataTreeLeaf(static () => "read only") }
            })
            .RegisterTransform("render_value", static values => values[0] switch
            {
                ulong number => number.ToString(CultureInfo.InvariantCulture),
                string text => text,
                null => "empty",
                _ => "unexpected"
            });
        var root = model.Variable("snapshot");
        var row = root.At(0);
        var value = row.Member("value");
        Assert.Equal(["label", "value"], row.GetDefinition()!.MemberNames);
        Assert.Equal(["other"], root.At(1).GetDefinition()!.MemberNames);
        Assert.Equal(RmlDataVariableKind.Scalar, value.GetDefinition()!.Kind);
        Assert.Equal(0, reads);

        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model">
              <p id="output">{{snapshot[0].value | render_value}}</p>
              <div data-alias-selected="snapshot[0]">
                <button id="write" data-event-click="selected.value = ev.value"/>
              </div>
            </body></rml>
            """).Show();
        context.Update();
        Assert.Equal("initial", document["output"].TextContent);

        current = "external";
        Assert.True(value.TryGetValue(out var external));
        Assert.Equal("external", external);
        Assert.Equal("initial", document["output"].TextContent);
        model.DirtyVariable("snapshot");
        context.Update();
        Assert.Equal("external", document["output"].TextContent);

        Assert.True(document["write"].DispatchEvent("click", new Dictionary<string, object?> { ["value"] = identifier }));
        Assert.Equal(identifier, Assert.IsType<ulong>(current));
        Assert.True(model.IsDirty("snapshot"));
        context.Update();
        Assert.Equal("9007199254740993", document["output"].TextContent);

        Assert.False(value.TrySetValue("denied"));
        Assert.False(value.TrySetValue("\ud800"));
        Assert.False(value.TrySetValue(double.NaN));
        Assert.False(row.Member("label").TrySetValue("change"));
        Assert.False(root.At(1).Member("other").TrySetValue("change"));
        Assert.Equal(2, writes);
        Assert.Equal(identifier, current);
        Assert.False(model.IsDirty("snapshot"));

        Assert.True(value.TrySetValue(null));
        Assert.Null(current);
        Assert.True(value.TryGetValue(out var empty));
        Assert.Null(empty);
        context.Update();
        Assert.Equal("empty", document["output"].TextContent);
    }

    [Fact]
    public void LiveLeafSetsFollowThePublishedGenerationAndRetireOldCallbacks()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("live-data-tree-generations", 240, 100);
        using var model = context.CreateDataModel("model");
        var old = PublishLeaf(model, "old", replace: false);
        var live = model.Variable("snapshot").At(0);
        context.Update();

        var rejected = PublishLeaf(model, "rejected", replace: true, reject: true);
        GC.Collect();
        Assert.False(rejected.TryGetTarget(out _));
        Assert.False(model.IsDirty("snapshot"));
        Assert.True(live.TryGetValue(out var before));
        Assert.Equal("old", before);
        Assert.True(live.TrySetValue("retained"));
        Assert.True(live.TryGetValue(out var retained));
        Assert.Equal("retained", retained);

        var active = PublishLeaf(model, "new", replace: true);
        GC.Collect();
        Assert.False(old.TryGetTarget(out _));
        Assert.True(live.TryGetValue(out var replacement));
        Assert.Equal("new", replacement);
        Assert.Equal(2, model.Variable("snapshot").GetArraySize());
        Assert.True(live.TrySetValue("active"));
        Assert.True(live.TryGetValue(out var updated));
        Assert.Equal("active", updated);
        model.Dispose();
        GC.Collect();
        Assert.False(active.TryGetTarget(out _));
        Assert.Throws<ObjectDisposedException>(() => live.TryGetValue(out _));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<RmlDataTreeLeaf> PublishLeaf(RmlDataModel model, object? value, bool replace, bool reject = false)
    {
        var leaf = new RmlDataTreeLeaf(() => value, input => { value = input; return true; });
        var reference = new WeakReference<RmlDataTreeLeaf>(leaf);
        if (reject)
            Assert.Throws<RmlException>(() => model.ReplaceDataTree("snapshot", new object?[] { leaf, double.NaN }));
        else if (replace)
            model.ReplaceDataTree("snapshot", new object?[] { leaf, "additional item" });
        else
            model.BindLiveDataTree("snapshot", new object?[] { leaf });
        return reference;
    }
}
