using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class SharedDataModelRegistryTests
{
    [Fact]
    public void AttributedModelsShareTransformsAndKeepGeneratedBindingsAcrossContexts()
    {
        using var ui = RmlUi.Create();
        var registry = ui.CreateDataModelRegistry();
        using var first = ui.CreateContext("attributed-registrar", 200, 80);
        using var second = ui.CreateContext("attributed-peer", 200, 80);
        var firstSource = new SharedRegistryGeneratedModel();
        var secondSource = new SharedRegistryGeneratedModel();
        using var registrar = first.CreateDataModelWithRegistry(firstSource, registry)
            .RegisterTransform("shared_label", static arguments => $"Shared {arguments[0]}");
        using var peer = second.CreateDataModelWithRegistry("peer", secondSource, registry, allowMissingVariables: true);
        using var ordinary = second.CreateDataModel("ordinary", new SharedRegistryGeneratedModel());

        Assert.Equal("attributed_shared", registrar.Name);
        Assert.Same(peer, second.GetDataModel("peer"));
        Assert.False(ordinary.TryInvokeTransform("shared_label", ["Miles"], out _));
        using var document = second.LoadDocumentFromMemory("""
            <rml><body data-model="peer">
              <p id="output">{{party.captain.display_name | shared_label}}</p>
              <p id="late">{{late_value}}</p>
              <button id="rename" data-event-click="rename()"/>
            </body></rml>
            """).Show();
        second.Update();
        Assert.Equal("Shared Miles", document["output"].TextContent);
        Assert.Equal("", document["late"].TextContent);

        first.Dispose();
        peer.Bind("late_value", "ready").DirtyVariable("late_value");
        document["rename"].Click();
        second.Update();
        Assert.Equal("Shared Tails", document["output"].TextContent);
        Assert.Equal("ready", document["late"].TextContent);
        Assert.Equal("Tails", secondSource.Party.Captain.Name);
        Assert.Equal("Miles", firstSource.Party.Captain.Name);
    }

    [Fact]
    public void FailedAttributedModelRegistrationReleasesTheNativeName()
    {
        using var ui = RmlUi.Create();
        var registry = ui.CreateDataModelRegistry();
        using var context = ui.CreateContext("attributed-rollback", 200, 80);

        Assert.Throws<RmlException>(() => context.CreateDataModelWithRegistry("same", new InvalidCommandModel(), registry));
        Assert.Null(context.GetDataModel("same"));
        Assert.Empty(context.GetDataModelNames());
        using var recovered = context.CreateDataModelWithRegistry("same", new SharedRegistryGeneratedModel(), registry);
        Assert.Same(recovered, context.GetDataModel("same"));
        Assert.Equal("same", Assert.Single(context.GetDataModelNames()));
        Assert.True(recovered.Variable("party").Member("captain").Member("display_name").TryGetValue(out var value));
        Assert.Equal("Miles", value);
    }

    private sealed class InvalidCommandModel
    {
        [RmlBind] public int Count => 1;

        [RmlCommand("invalid command")]
        public void Invalid() { }
    }

    [Fact]
    public void SharedRegistryKeepsTypesAndTransformsAliveAfterRegistrarContextCloses()
    {
        using var ui = RmlUi.Create();
        var registry = ui.CreateDataModelRegistry();
        using var registrarContext = ui.CreateContext("registrar", 200, 80);
        using var peerContext = ui.CreateContext("peer", 200, 80);
        using var registrar = registrarContext.CreateDataModelWithRegistry("same", registry);
        using var peer = peerContext.CreateDataModelWithRegistry("same", registry, allowMissingVariables: true);
        using var ordinary = peerContext.CreateDataModel("ordinary");
        var peerQuantity = new Quantity(7);
        var row = new Row { Quantity = new(8) };

        Assert.Null(registry.GetRegisteredScalarDefinition<Quantity>());
        Assert.Throws<InvalidOperationException>(() => peer.BindScalar("quantity", () => peerQuantity));
        registrar.RegisterScalar<Quantity, int>(static value => value.Value,
                static (int input, out Quantity value) => { value = new(input); return true; })
            .RegisterListMapDefinition("channels", ["west"])
            .BindListMap("samples", "channels", new Dictionary<string, double[]> { ["west"] = [91] })
            .RegisterTransform("decorate", static values =>
                values[0] is null ? "pending" : $"#{Assert.IsType<int>(values[0])}");

        Assert.Equal(new(typeof(Quantity), typeof(int), true), registry.GetRegisteredScalarDefinition<Quantity>());
        Assert.Null(peerContext.GetRegisteredScalarDefinition<Quantity>());
        Assert.Throws<InvalidOperationException>(() => ordinary.BindScalar("quantity", () => peerQuantity));
        Assert.Throws<RmlException>(() => ordinary.BindListMap("samples", "channels", new Dictionary<string, double[]> { ["west"] = [3] }));
        Assert.False(ordinary.TryInvokeTransform("decorate", [7], out _));
        Assert.Throws<InvalidOperationException>(() => peer.RegisterScalar<Quantity, int>(static value => value.Value));
        Assert.Throws<RmlException>(() => peer.RegisterListMapDefinition("channels", ["east"]));
        Assert.Throws<ArgumentException>(() => peer.RegisterTransform("decorate", _ => "conflict"));

        ordinary.RegisterScalar<Quantity, string>(static _ => "ordinary")
            .BindScalar("quantity", () => peerQuantity)
            .RegisterListMapDefinition("channels", ["east"])
            .BindListMap("samples", "channels", new Dictionary<string, double[]> { ["east"] = [67] })
            .RegisterTransform("decorate", static _ => "default");
        Assert.Equal(new(typeof(Quantity), typeof(string), false), peerContext.GetRegisteredScalarDefinition<Quantity>());

        using var document = peerContext.LoadDocumentFromMemory("""
            <rml><body data-model="same"><p id="output">{{quantity | decorate}} / {{row.amount}} / {{samples.west[0]}}</p></body></rml>
            """).Show();
        Assert.Contains("pending", document["output"].TextContent, StringComparison.Ordinal);
        peer.BindScalar("quantity", () => peerQuantity, value => peerQuantity = value)
            .BindStructure("row", row, schema => schema.MemberScalar("amount", item => item.Quantity, (item, value) => item.Quantity = value))
            .BindListMap("samples", "channels", new Dictionary<string, double[]> { ["west"] = [2] });
        peer.DirtyAll();
        peerContext.Update();
        Assert.Equal("#7 / 8 / 2", document["output"].TextContent);
        Assert.True(registrar.Variable("samples").Member("west").At(0).TryGetValue(out var original));
        Assert.Equal(91d, original);

        registrarContext.Dispose();
        Assert.True(registrar.IsDisposed);
        Assert.False(peer.IsDisposed);
        Assert.True(peer.Variable("quantity").TrySetValue(30));
        Assert.True(peer.Variable("row").Member("amount").TrySetValue(40));
        Assert.Equal(new Quantity(30), peerQuantity);
        Assert.Equal(new Quantity(40), row.Quantity);
        peerContext.Update();
        Assert.Equal("#30 / 40 / 2", document["output"].TextContent);
        Assert.True(ordinary.TryInvokeTransform("decorate", [9], out var ordinaryTransform));
        Assert.Equal("default", ordinaryTransform);
        Assert.True(ordinary.Variable("quantity").TryGetValue(out var ordinaryValue));
        Assert.Equal("ordinary", ordinaryValue);
        Assert.True(ordinary.Variable("samples").Member("east").At(0).TryGetValue(out var ordinarySample));
        Assert.Equal(67d, ordinarySample);

        using var later = peerContext.CreateDataModelWithRegistry("later", registry)
            .BindScalars("quantities", new[] { new Quantity(99) })
            .BindListMap("samples", "channels", new Dictionary<string, double[]> { ["west"] = [4] });
        Assert.True(later.Variable("quantities").At(0).TryGetValue(out var laterValue));
        Assert.Equal(99, Assert.IsType<int>(laterValue));
        Assert.True(later.Variable("samples").Member("west").At(0).TryGetValue(out var laterSample));
        Assert.Equal(4d, laterSample);
        Assert.True(later.TryInvokeTransform("decorate", [5], out var laterTransform));
        Assert.Equal("#5", laterTransform);
    }

    [Fact]
    public void RegistryRejectsANewSessionAfterItsOwnerIsDisposed()
    {
        using var previous = RmlUi.Create();
        var registry = previous.CreateDataModelRegistry();
        previous.Dispose();
        using var current = RmlUi.Create();
        using var context = current.CreateContext("replacement", 200, 80);
        Assert.Throws<ObjectDisposedException>(() => registry.GetRegisteredScalarDefinition<Quantity>());
        Assert.Throws<ArgumentNullException>(() => context.CreateDataModelWithRegistry("model", null!));
        Assert.Throws<ArgumentException>(() => context.CreateDataModelWithRegistry("model", registry));
        Assert.Empty(context.GetDataModelNames());
    }

    [Fact]
    public void TransformNamesRejectMalformedTextWithoutAliasingARealReplacementCharacter()
    {
        using var ui = RmlUi.Create();
        var registry = ui.CreateDataModelRegistry();
        using var first = ui.CreateContext("name-first", 200, 80);
        using var second = ui.CreateContext("name-second", 200, 80);
        using var registrar = first.CreateDataModelWithRegistry("same", registry);
        using var peer = second.CreateDataModelWithRegistry("same", registry);
        using var defaultPeer = second.CreateDataModel("ordinary");
        const string malformed = "\ud800";
        const string replacementCharacter = "\ufffd";

        Assert.Throws<EncoderFallbackException>(() => registrar.RegisterTransform(malformed, static _ => "invalid"));
        Assert.Throws<EncoderFallbackException>(() => defaultPeer.RegisterTransform(malformed, static _ => "invalid"));
        Assert.False(peer.TryInvokeTransform(replacementCharacter, [], out _));
        Assert.False(defaultPeer.TryInvokeTransform(replacementCharacter, [], out _));

        int calls = 0;
        registrar.RegisterTransform(replacementCharacter, _ => { calls++; return "shared"; });
        defaultPeer.RegisterTransform(replacementCharacter, static _ => "default");
        Assert.Throws<EncoderFallbackException>(() => peer.RegisterTransform(malformed, static _ => "invalid"));
        Assert.Throws<EncoderFallbackException>(() => peer.TryInvokeTransform(malformed, [new object()], out _));
        Assert.Throws<EncoderFallbackException>(() => defaultPeer.TryInvokeTransform(malformed, [], out _));
        Assert.Equal(0, calls);
        Assert.True(peer.TryInvokeTransform(replacementCharacter, [], out var sharedResult));
        Assert.Equal("shared", sharedResult);
        Assert.Equal(1, calls);
        Assert.True(defaultPeer.TryInvokeTransform(replacementCharacter, [], out var defaultResult));
        Assert.Equal("default", defaultResult);
    }

    private readonly record struct Quantity(int Value);
    private sealed class Row
    {
        public Quantity Quantity { get; set; }
    }
}

[RmlModel("attributed_shared")]
internal sealed partial class SharedRegistryGeneratedModel
{
    [RmlBind] public partial GeneratedNestedParty Party { get; set; } = new();

    [RmlCommand]
    public void Rename() => Party.Captain.Name = "Tails";
}
