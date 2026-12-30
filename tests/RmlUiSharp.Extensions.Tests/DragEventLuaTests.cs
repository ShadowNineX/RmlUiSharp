namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class DragEventLuaTests
{
    [Fact]
    public void NativeListenerCannotReplaceAnInFlightDragSourceIdentity()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-drag", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0;width:160px;height:100px">
                <div id="source" style="position:absolute;left:8px;top:8px;width:36px;height:36px;drag:drag-drop"/>
                <div id="drop" style="position:absolute;left:84px;top:8px;width:36px;height:36px"/>
            </body></rml>
            """).Show();
        var source = document["source"];
        var drop = document["drop"];
        RmlEventDragSource? captured = null;
        using var capture = context.Intercept("dragdrop", e =>
        {
            if (e.Parameters["drag_element"] is string fake)
            {
                Assert.Equal("synthetic", fake);
                Assert.Null(e.DragSource);
            }
            else
            {
                captured = e.DragSource;
            }
            return RmlEventPropagation.Continue;
        }, capture: true);
        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-drag'].documents[1]
            local drop = doc:GetElementById('drop')
            local dispatched_synthetic = false
            drop:AddEventListener('dragdrop', function(event)
                if dispatched_synthetic then return end
                dispatched_synthetic = true
                drop:DispatchEvent('dragdrop', { drag_element = 'synthetic' })
                assert(doc:RemoveChild(doc:GetElementById('source')))
                local replacement = assert(doc:AppendChild(doc:CreateElement('div')))
                replacement.id = 'source'
                replaced_drag_source = true
            end)
            """);
        var delivered = new List<object?>();
        using var dropListener = drop.Intercept("dragdrop", e =>
        {
            delivered.Add(e.Parameters["drag_element"]);
            Assert.Null(e.DragSource);
            Assert.Equal("drop", e.TargetId);
            return RmlEventPropagation.Continue;
        });
        context.Update();

        context.MouseMove(18, 18);
        context.MouseDown();
        context.MouseMove(94, 18);
        context.MouseUp();

        ui.ExecuteLua("assert(replaced_drag_source)");
        Assert.Equal(["synthetic", null], delivered);
        var retained = Assert.IsType<RmlEventDragSource>(captured);
        Assert.True(retained.Matches(source));
        Assert.False(retained.Matches(document["source"]));
    }
}
