namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class DragEventLuaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedPrimaryPressStartsADistinctDragOnTheSameElement(bool restartOnDragStart)
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-drag-restart", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body id="surface" style="margin:0;width:160px;height:100px">
                <div id="source" style="position:absolute;left:8px;top:8px;width:36px;height:36px;drag:drag-drop"/>
                <div id="drop" style="position:absolute;left:84px;top:8px;width:36px;height:36px"/>
            </body></rml>
            """).Show();
        var source = document["source"];
        var restartEvent = restartOnDragStart ? "dragstart" : "dragend";
        var releaseOlderPress = restartOnDragStart ? "ctx:ProcessMouseButtonUp(0, 0)" : "";
        ui.ExecuteLua($$"""
            local ctx = rmlui.contexts['lua-drag-restart']
            local source = ctx.documents[1]:GetElementById('source')
            source:AddEventListener('{{restartEvent}}', function(event)
                if restarted_drag then return end
                restarted_drag = true
                {{releaseOlderPress}}
                ctx:ProcessMouseButtonDown(0, 0)
            end)
            """);
        var events = new List<RmlEvent>();
        using var start = context.Subscribe("dragstart", events.Add, capture: true);
        using var drag = context.Subscribe("drag", events.Add, capture: true);
        using var drop = context.Subscribe("dragdrop", events.Add, capture: true);
        using var end = context.Subscribe("dragend", events.Add, capture: true);
        context.Update();
        // The native drop hit test ignores the dragged element. Over the source, it finds the document body.
        Assert.Equal("surface", context.HitTest(new(21, 18), ignoreElement: source).Element?.ElementId);

        context.MouseMove(18, 18);
        context.MouseDown();
        context.MouseMove(21, 18);
        if (!restartOnDragStart) context.MouseUp();
        context.MouseMove(94, 18);
        context.MouseUp();

        ui.ExecuteLua("assert(restarted_drag)");
        (string Type, string TargetId)[] expected = restartOnDragStart
            ? [("dragstart", "source"), ("dragstart", "source"), ("drag", "source"), ("dragdrop", "drop"), ("dragend", "source")]
            : [("dragstart", "source"), ("drag", "source"), ("dragdrop", "surface"), ("dragend", "source"),
                ("dragstart", "source"), ("drag", "source"), ("dragdrop", "drop"), ("dragend", "source")];
        Assert.Equal(expected, events.Select(e => (e.Type, e.TargetId)));
        Assert.All(events, e => Assert.True(Assert.IsType<RmlEventDragSource>(e.DragSource).Matches(source)));
    }

    [Fact]
    public void RemovingTheSourceDuringDragStartCancelsTheDragAndPreservesPointerInput()
    {
        using var ui = RmlUi.CreateBuilder().WithLua().Build();
        using var context = ui.CreateContext("lua-drag-cancel", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0;width:160px;height:100px">
                <div id="source" style="position:absolute;left:8px;top:8px;width:36px;height:36px;drag:clone"/>
                <div id="drop" style="position:absolute;left:84px;top:8px;width:36px;height:36px"/>
            </body></rml>
            """).Show();
        var source = document["source"];
        var drop = document["drop"];
        ui.ExecuteLua("""
            local doc = rmlui.contexts['lua-drag-cancel'].documents[1]
            doc:GetElementById('source'):AddEventListener('dragstart', function(event)
                assert(doc:RemoveChild(event.target_element))
                removed_on_drag_start = true
            end)
            """);
        var starts = new List<RmlEvent>();
        var unexpectedDrag = new List<RmlEvent>();
        var clicks = new List<RmlEvent>();
        using var start = context.Subscribe("dragstart", starts.Add, capture: true);
        using var drag = context.Subscribe("drag", unexpectedDrag.Add, capture: true);
        using var over = context.Subscribe("dragover", unexpectedDrag.Add, capture: true);
        using var move = context.Subscribe("dragmove", unexpectedDrag.Add, capture: true);
        using var leave = context.Subscribe("dragout", unexpectedDrag.Add, capture: true);
        using var dropEvent = context.Subscribe("dragdrop", unexpectedDrag.Add, capture: true);
        using var end = context.Subscribe("dragend", unexpectedDrag.Add, capture: true);
        using var click = drop.Subscribe("click", clicks.Add);
        context.Update();

        context.MouseMove(18, 18);
        context.MouseDown();
        context.MouseMove(94, 18);
        context.MouseUp();

        ui.ExecuteLua("assert(removed_on_drag_start)");
        Assert.True(Assert.IsType<RmlEventDragSource>(Assert.Single(starts).DragSource).Matches(source));
        Assert.Empty(unexpectedDrag);
        Assert.Equal("drop", context.HoverTarget.Element?.ElementId);

        Assert.Empty(clicks);
        context.MouseDown();
        context.MouseUp();
        Assert.Equal("drop", Assert.Single(clicks).TargetId);
        Assert.Empty(unexpectedDrag);
    }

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
