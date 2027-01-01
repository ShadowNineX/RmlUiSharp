using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StandaloneDataModelRegistryTests
{
    [Fact]
    public void StandaloneTransformsWorkBeforeAnyContextAndRecoverAfterExceptions()
    {
        using var ui = RmlUi.Create();
        var registry = ui.CreateDataModelRegistry();
        var failure = new FormatException("Transform failed.");
        Assert.Same(registry, registry.RegisterTransform("echo", static arguments => arguments[0])
            .RegisterTransform("empty", static _ => null)
            .RegisterTransform("throw", _ => throw failure));
        Assert.True(registry.TryInvokeTransform("to_upper", ["ready"], out var upper));
        Assert.Equal("READY", upper);
        Assert.True(registry.TryInvokeTransform("echo", [ulong.MaxValue], out var exact));
        Assert.Equal(ulong.MaxValue, Assert.IsType<ulong>(exact));
        Assert.True(registry.TryInvokeTransform("empty", [], out var empty));
        Assert.Null(empty);
        Assert.False(registry.TryInvokeTransform("missing", [], out var missing));
        Assert.Null(missing);
        Assert.Throws<ArgumentException>(() => registry.RegisterTransform("echo", static _ => "duplicate"));
        Assert.Throws<ArgumentException>(() => registry.RegisterTransform("to_upper", static _ => "built-in"));
        Assert.Throws<EncoderFallbackException>(() => registry.RegisterTransform("\ud800", static _ => "invalid"));
        registry.RegisterTransform("\ufffd", static _ => "genuine");
        Assert.Throws<EncoderFallbackException>(() => registry.TryInvokeTransform("\ud800", [], out _));
        Assert.True(registry.TryInvokeTransform("\ufffd", [], out var genuine));
        Assert.Equal("genuine", genuine);
        Assert.Same(failure, Assert.Throws<FormatException>(() => registry.TryInvokeTransform("throw", [], out _)));
        Assert.True(registry.TryInvokeTransform("echo", [17], out var recovered));
        Assert.Equal(17, Assert.IsType<int>(recovered));
        Assert.Equal(0, ui.ContextCount);

        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => registry.RegisterTransform("later", static _ => null));
        Assert.Throws<ObjectDisposedException>(() => registry.TryInvokeTransform("echo", [1], out _));
    }

    [Fact]
    public void ModelAndStandaloneRegistrationsShareOnlyTheSelectedRegistry()
    {
        using var ui = RmlUi.Create();
        var registry = ui.CreateDataModelRegistry()
            .RegisterTransform("highlight", static arguments => $"[{arguments[0]}]");
        using var first = ui.CreateContext("standalone-registrar", 200, 80);
        using var second = ui.CreateContext("standalone-peer", 200, 80);
        using var registrar = first.CreateDataModelWithRegistry("model", registry)
            .RegisterTransform("legacy", static arguments => arguments[0]);
        using var peer = second.CreateDataModelWithRegistry("model", registry).Bind("caption", "Miles");
        using var ordinary = second.CreateDataModel("ordinary");
        Assert.Throws<ArgumentException>(() => registrar.RegisterTransform("highlight", static _ => null));
        Assert.Throws<ArgumentException>(() => registry.RegisterTransform("legacy", static _ => null));
        Assert.False(ordinary.TryInvokeTransform("highlight", ["Tails"], out _));
        Assert.True(registry.TryInvokeTransform("legacy", ["through registry"], out var fromModel));
        Assert.Equal("through registry", fromModel);
        Assert.True(peer.TryInvokeTransform("highlight", ["through model"], out var fromRegistry));
        Assert.Equal("[through model]", fromRegistry);

        first.Dispose();
        using var document = second.LoadDocumentFromMemory("""
            <rml><body data-model="model"><p id="output">{{caption | highlight | legacy}}</p></body></rml>
            """).Show();
        second.Update();
        Assert.Equal("[Miles]", document["output"].TextContent);
        peer.Set("caption", "Tails");
        second.Update();
        Assert.Equal("[Tails]", document["output"].TextContent);
    }
}
