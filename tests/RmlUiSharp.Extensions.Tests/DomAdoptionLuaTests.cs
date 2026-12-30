namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class DomAdoptionLuaTests
{
    [Fact]
    public void AdoptionPreservesLuaBorrowAndResolvesTheDestinationForInlineListeners()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-adoption", 100, 100);
        using var source = context.LoadDocumentFromMemory("""
            <rml><body id="source"><div id="target" onclick="seen = document.id"/></body></rml>
            """);
        using var destination = context.LoadDocumentFromMemory("<rml><body id='destination'/></rml>");
        var target = source["target"];
        ui.ExecuteLua("""
            adopted = assert(rmlui.contexts['lua-adoption'].documents[1]:GetElementById('target'))
            assert(adopted.owner_document.id == 'source')
            """);

        destination.AdoptElement(source.Root.RemoveChild(target));
        source.Close();
        context.Update();
        ui.ExecuteLua("assert(adopted.id == 'target' and adopted.owner_document == nil)");
        destination.Root.AppendChild(target);
        target.Click();
        ui.ExecuteLua("assert(adopted.owner_document.id == 'destination' and seen == 'destination')");
    }
}
