using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class VariantFunctionTests
{
    [Fact]
    public void WriteOnlyVariantAcceptsNativeAssignmentsWithoutExposingAValue()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("write-only-variant", 160, 80);
        const ulong exact = 9_007_199_254_740_993UL;
        var writes = new List<object?>();
        var rejected = new FormatException("Selection rejected.");
        using var model = context.CreateDataModel("model").BindVariantSetter("selection", value =>
        {
            if (value is "rejected") throw rejected;
            writes.Add(value);
        });
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model"><button id="write" data-event-click="selection = ev.value"/></body></rml>
            """).Show();
        context.Update();

        var selection = model.Variable("selection");
        Assert.Equal(RmlDataVariableKind.Scalar, selection.GetDefinition()!.Kind);
        Assert.False(selection.TryGetValue(out var unavailable));
        Assert.Null(unavailable);
        Assert.False(context.GetDataModelVariable("model", "selection").TryGetValue(out _));
        Assert.False(selection.TrySetValue("\ud800"));
        Assert.False(selection.TrySetValue(double.NaN));
        Assert.Same(rejected, Assert.Throws<FormatException>(() => selection.TrySetValue("rejected")));
        Assert.Empty(writes);
        Assert.False(model.IsDirty("selection"));

        Assert.True(selection.TrySetValue(null));
        Assert.Null(Assert.Single(writes));
        Assert.True(model.IsDirty("selection"));
        context.Update();
        Assert.True(document["write"].DispatchEvent("click", new Dictionary<string, object?> { ["value"] = exact }));
        Assert.Equal(2, writes.Count);
        Assert.Equal(exact, Assert.IsType<ulong>(writes[1]));
        Assert.True(model.IsDirty("selection"));
        Assert.False(selection.TryGetValue(out _));
    }

    [Fact]
    public void ComputedVariantChangesTypeWithoutClaimingAContextRegistration()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variant-functions", 200, 80);
        object? current = "離陸";
        int reads = 0;
        using var model = context.CreateDataModel("model")
            .BindVariantFunc("status", () => { reads++; return current; });
        var status = model.Variable("status");
        Assert.Equal(RmlDataVariableKind.Scalar, status.GetDefinition()!.Kind);
        Assert.Equal(0, reads);
        Assert.True(status.TryGetValue(out var text));
        Assert.Equal("離陸", Assert.IsType<string>(text));
        current = ulong.MaxValue;
        Assert.True(status.TryGetValue(out var identifier));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(identifier));
        current = null;
        Assert.True(status.TryGetValue(out var empty));
        Assert.Null(empty);
        Assert.Equal(3, reads);
        Assert.False(status.TrySetValue("read-only"));
        Assert.Null(context.GetRegisteredScalarDefinition<object>());
        Assert.Null(context.GetRegisteredScalarDefinition<ulong>());

        model.RegisterScalar<ulong, string>(static _ => "encoded").BindScalar("custom", static () => ulong.MaxValue);
        Assert.True(model.Variable("custom").TryGetValue(out var encoded));
        Assert.Equal("encoded", encoded);
        Assert.Throws<RmlException>(() => model.BindVariantFunc("status", static () => "duplicate"));
        model.Dispose();
        Assert.Throws<ObjectDisposedException>(() => status.TryGetValue(out _));
        using var replacement = context.CreateDataModel("model").BindVariantFunc("status", static () => 37);
        Assert.True(replacement.Variable("status").TryGetValue(out var fresh));
        Assert.Equal(37, Assert.IsType<int>(fresh));
        Assert.Equal(3, reads);
    }

    [Fact]
    public void VariantAssignmentsPreserveExactTypesAndOwnedListContents()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variant-values", 200, 80);
        object? current = null;
        using var model = context.CreateDataModel("model")
            .BindVariantFunc("status", () => current, value => current = value);
        var status = model.Variable("status");
        object?[] values =
        [
            "飛行", true, (byte)255, (sbyte)-128, int.MinValue, uint.MaxValue, long.MinValue, ulong.MaxValue, 1.25f, 4.5d,
            new Vector2(1, 2), new Vector3(3, 4, 5), new Vector4(6, 7, 8, 9), new RmlColor(1, 2, 3), new RmlColorF(.5f, 0, 1),
            new RmlColorStopList([new(new(.5f, RmlUnit.Rad), new(64, 0, 32, 128))]),
            new RmlBoxShadowList([new(new(0, 128, 0, 128), new(2, RmlUnit.Dp), new(-3, RmlUnit.Px), default, default, true)]),
            null
        ];
        foreach (var value in values)
        {
            context.Update();
            Assert.False(model.IsDirty("status"));
            Assert.True(status.TrySetValue(value));
            Assert.True(model.IsDirty("status"));
            Assert.True(RmlVariant.ContentEquals(value, current));
            Assert.True(status.TryGetValue(out var copy));
            Assert.True(RmlVariant.ContentEquals(value, copy));
            if (value is RmlBoxShadowList or RmlColorStopList)
            {
                Assert.NotSame(value, current);
                Assert.NotSame(current, copy);
            }
        }
    }

    [Fact]
    public void InvalidVariantsAndSetterFailuresLeaveTheBindingClean()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variant-errors", 200, 80);
        int calls = 0;
        object? current = double.NaN;
        using var model = context.CreateDataModel("model").BindVariantFunc("status", () => current, value =>
        {
            calls++;
            if (value is false) throw new FormatException("rejected");
            current = value;
        });
        var status = model.Variable("status");
        context.Update();
        Assert.False(status.TryGetValue(out _));
        current = new object();
        Assert.Throws<NotSupportedException>(() => status.TryGetValue(out _));
        current = "\ud800";
        Assert.Throws<System.Text.EncoderFallbackException>(() => status.TryGetValue(out _));
        Assert.False(status.TrySetValue(double.PositiveInfinity));
        Assert.False(status.TrySetValue(new Vector2(1, float.NaN)));
        Assert.False(status.TrySetValue(new RmlColorF(float.NegativeInfinity, 0, 0)));
        Assert.False(status.TrySetValue("\ud800"));
        Assert.Throws<ArgumentException>(() => status.TrySetValue("a\0b"));
        Assert.Throws<NotSupportedException>(() => status.TrySetValue(new object()));
        Assert.Equal(0, calls);
        Assert.Throws<FormatException>(() => status.TrySetValue(false));
        Assert.False(model.IsDirty("status"));
        Assert.True(status.TrySetValue(true));
        Assert.Equal(2, calls);
        Assert.True(Assert.IsType<bool>(current));
    }

    [Fact]
    public void RmlEventAssignmentsDistinguishEnginePointersFromEmptyVariants()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variant-events", 160, 100);
        var writes = new List<object?>();
        using var model = context.CreateDataModel("model").BindVariantFunc("payload", static () => null, writes.Add);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body data-model="model" style="margin:0;width:160px;height:100px">
                <div id="source" style="position:absolute;left:8px;top:8px;width:36px;height:36px;drag:drag-drop"/>
                <div id="drop" style="position:absolute;left:84px;top:8px;width:36px;height:36px"
                     data-event-dragdrop="payload = ev.drag_element"/>
            </body></rml>
            """).Show();
        var drop = document["drop"];
        var events = new List<RmlEvent>();
        using var subscription = drop.Subscribe("dragdrop", events.Add);
        context.Update();
        context.MouseMove(18, 18);
        context.MouseDown();
        context.MouseMove(94, 18);
        context.MouseUp();
        Assert.NotNull(Assert.Single(events).DragSource);
        Assert.Empty(writes);
        Assert.False(model.IsDirty("payload"));

        drop.DispatchEvent("dragdrop", new Dictionary<string, object?> { ["drag_element"] = "source" });
        Assert.Equal("source", Assert.Single(writes));
        Assert.True(model.IsDirty("payload"));
        context.Update();
        drop.DispatchEvent("dragdrop", new Dictionary<string, object?>());
        Assert.Equal(2, writes.Count);
        Assert.Null(writes[1]);
        Assert.True(model.IsDirty("payload"));
    }
}
