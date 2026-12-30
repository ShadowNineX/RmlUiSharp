namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class SharedRegistryLuaTests
{
    [Fact]
    public void LuaAliasesKeepTheirContextWhenModelsShareANativeRegistry()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        var registry = ui.CreateDataModelRegistry();
        using var first = ui.CreateContext("lua-registry-first", 200, 80);
        using var second = ui.CreateContext("lua-registry-second", 200, 80);
        using var registrar = first.CreateDataModelWithRegistry("same", registry)
            .RegisterTransform("decorate_caption", static values => $"[{Assert.IsType<string>(values[0])}]");
        using var peer = second.CreateDataModelWithRegistry("same", registry);

        ui.ExecuteLua("""
            first_alias = assert(rmlui.contexts['lua-registry-first']:OpenDataModel('same', {caption = 'First'}))
            second_alias = assert(rmlui.contexts['lua-registry-second']:OpenDataModel('same', {caption = 'Second'}))
            """);
        using var document = second.LoadDocumentFromMemory("""
            <rml><body data-model="same"><p id="caption">{{caption | decorate_caption}}</p></body></rml>
            """).Show();
        first.Update();
        second.Update();
        Assert.Equal("[Second]", document["caption"].TextContent);

        var target = second.GetWritableDataModelVariable("same", "caption");
        Assert.True(target.TrySetValue("Written"));
        Assert.True(second.IsDataModelVariableDirty("same", "caption"));
        Assert.False(first.IsDataModelVariableDirty("same", "caption"));
        ui.ExecuteLua("assert(first_alias.caption == 'First' and second_alias.caption == 'Written')");
        second.Update();
        Assert.Equal("[Written]", document["caption"].TextContent);

        first.Dispose();
        Assert.True(registrar.IsDisposed);
        Assert.False(peer.IsDisposed);
        ui.ExecuteLua("""
            assert(not pcall(function() return first_alias.caption end))
            assert(second_alias.caption == 'Written')
            second_alias.caption = 'Survived'
            """);
        second.Update();
        Assert.Equal("[Survived]", document["caption"].TextContent);
    }
}
