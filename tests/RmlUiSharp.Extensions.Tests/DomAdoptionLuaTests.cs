namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class DomAdoptionLuaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdoptionPreservesLuaBorrowAndResolvesTheDestinationForInlineListeners(bool crossContexts)
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-adoption", 100, 100);
        using var otherContext = crossContexts ? ui.CreateContext("lua-adoption-destination", 100, 100) : null;
        using var source = context.LoadDocumentFromMemory("""
            <rml><body id="source"><div id="target" onclick="seen = document.id"/></body></rml>
            """);
        using var destination = (otherContext ?? context).LoadDocumentFromMemory("<rml><body id='destination'/></rml>");
        var target = source["target"];
        ui.ExecuteLua("""
            adopted = assert(rmlui.contexts['lua-adoption'].documents[1]:GetElementById('target'))
            assert(adopted.owner_document.id == 'source')
            """);

        destination.AdoptElement(source.Root.RemoveChild(target));
        source.Close();
        context.Update();
        if (crossContexts) context.Dispose();
        ui.ExecuteLua("assert(adopted.id == 'target' and adopted.owner_document == nil)");
        destination.Root.AppendChild(target);
        target.Click();
        ui.ExecuteLua("assert(adopted.owner_document.id == 'destination' and seen == 'destination')");
    }
}
