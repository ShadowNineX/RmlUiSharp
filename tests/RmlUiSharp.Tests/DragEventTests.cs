namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DragEventTests
{
    [Fact]
    public void MouseDragReportsTheSameOwnedSourceAcrossNativeDragEvents()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("drag", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0;width:160px;height:100px">
                <div id="source" style="position:absolute;left:8px;top:8px;width:36px;height:36px;drag:drag-drop"/>
                <div id="drop" style="position:absolute;left:84px;top:8px;width:36px;height:36px"/>
            </body></rml>
            """).Show();
        var source = document["source"];
        var drop = document["drop"];
        var events = new List<RmlEvent>();
        using var start = source.Subscribe("dragstart", events.Add);
        using var over = drop.Subscribe("dragover", events.Add);
        using var move = drop.Subscribe("dragmove", events.Add);
        using var end = source.Subscribe("dragend", events.Add);
        using var dropped = drop.InterceptWithEndpoints("dragdrop", (e, endpoints) =>
        {
            Assert.True(endpoints.Target.Matches(drop));
            Assert.False(endpoints.Target.Matches(source));
            events.Add(e);
            return RmlEventPropagation.Continue;
        });
        context.Update();

        context.MouseMove(18, 18);
        Assert.Equal("source", context.HoverTarget.Element?.ElementId);
        context.MouseDown();
        context.MouseMove(94, 18);
        Assert.Equal("drop", context.HoverTarget.Element?.ElementId);
        context.MouseUp();

        Assert.Equal(["dragstart", "dragover", "dragmove", "dragdrop", "dragend"], events.Select(e => e.Type));
        Assert.Equal(["source", "drop", "drop", "drop", "source"], events.Select(e => e.TargetId));
        var retained = Assert.IsType<RmlEventDragSource>(events[0].DragSource);
        Assert.Equal("source", retained.ElementId);
        Assert.Equal("div", retained.TagName);
        foreach (var e in events)
        {
            Assert.Equal(retained, e.DragSource);
            Assert.True(e.Parameters.TryGetValue("drag_element", out var raw));
            Assert.Null(raw);
        }
        Assert.True(retained.Matches(source));
        Assert.False(retained.Matches(drop));

        document.Root.RemoveChild(source).ReleaseDetached();
        var replacement = document.Root.Append("div").SetElementId("source");
        Assert.True(retained.Matches(source));
        Assert.False(retained.Matches(replacement));

        Assert.True(drop.DispatchEvent("dragdrop", new Dictionary<string, object?> { ["drag_element"] = "source" }));
        Assert.Null(events[^1].DragSource);
        Assert.Equal("source", events[^1].Parameters["drag_element"]);
    }
}
