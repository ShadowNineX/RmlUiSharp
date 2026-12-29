namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class LuaEventLifetimeTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TargetDestructionEndsDispatchAndPreservesEarlierSnapshots(bool interruptible)
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        ui.RegisterEventType("selection", interruptible, bubbles: true);
        using var context = ui.CreateContext("lifetime", 200, 80);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><div id='parent'><button id='target'/></div></body></rml>").Show();
        ui.ExecuteLua("""
            local doc = rmlui.contexts.lifetime.documents[1]
            local parent = doc:GetElementById('parent')
            parent:AddEventListener('selection', function()
                if parent:GetElementById('target') then
                    parent.inner_rml = "<button id='replacement'/>"
                end
            end, true)
            """);

        var captured = new List<RmlEvent>();
        var bubbled = new List<RmlEvent>();
        using var early = context.Subscribe("selection", captured.Add, capture: true);
        using var late = context.Subscribe("selection", bubbled.Add);
        var original = document["target"];

        Assert.False(original.DispatchEvent("selection"));
        Assert.Equal("target", Assert.Single(captured).TargetId);
        Assert.Empty(bubbled);
        Assert.Throws<RmlException>(() => original.ElementId);

        Assert.True(document["replacement"].DispatchEvent("selection"));
        Assert.Equal("replacement", Assert.Single(bubbled).TargetId);
    }
}
