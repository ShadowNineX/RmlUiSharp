using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventProjectionTests
{
    [Fact]
    public void SyntheticProjectionUsesCurrentTransformAndRetainsScreenCoordinates()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new Renderer()).Build();
        using var context = ui.CreateContext("event-projection", 240, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
              <div id="parent" style="width:100px;height:60px;transform:translate(40px, 10px)">
                <button id="target" style="width:40px;height:20px"/>
              </div>
              <div id="singular" style="width:30px;height:30px;transform:scale(0)"/>
            </body></rml>
            """).Show();
        context.Update().Render();
        var target = document["target"];
        var parent = document["parent"];
        int dispatched = 0;
        using var capture = parent.Intercept("click", _ => { dispatched++; return RmlEventPropagation.Stop; }, capture: true);
        using var subscribe = target.Subscribe("click", _ => dispatched++);
        var builder = target.PrepareEvent("click").WithParameter("button", 0).WithMousePosition(new(75, 35));
        var snapshot = builder.At(parent, RmlEventPhase.Capture).Build();

        Assert.Equal("click", snapshot.Type);
        Assert.Equal("target", snapshot.TargetId);
        Assert.Equal("parent", snapshot.CurrentTargetId);
        Assert.Equal(RmlEventPhase.Capture, snapshot.Phase);
        Assert.Equal(new Vector2(75, 35), snapshot.UnprojectedMousePosition);
        Assert.True(parent.TryProject(snapshot.UnprojectedMousePosition, out var projected));
        Assert.Equal(35, projected.X, 3);
        Assert.Equal(25, projected.Y, 3);
        Assert.Equal(projected.X, Assert.IsType<float>(snapshot.Parameters["mouse_x"]), 3);
        Assert.Equal(projected.Y, Assert.IsType<float>(snapshot.Parameters["mouse_y"]), 3);
        Assert.Equal(0, Assert.IsType<int>(snapshot.Parameters["button"]));
        Assert.True(snapshot.IsPropagating);
        Assert.True(snapshot.IsImmediatePropagating);

        var raw = builder.WithoutCurrentElement().Build();
        Assert.Equal(RmlEventPhase.None, raw.Phase);
        Assert.Empty(raw.CurrentTargetId);
        Assert.Equal(snapshot.UnprojectedMousePosition, raw.UnprojectedMousePosition);
        Assert.Equal(75f, Assert.IsType<float>(raw.Parameters["mouse_x"]));
        Assert.Equal(35f, Assert.IsType<float>(raw.Parameters["mouse_y"]));
        var singular = builder.At(document["singular"], RmlEventPhase.Bubble).Build();
        Assert.False(singular.IsPropagating);
        Assert.True(singular.IsImmediatePropagating);
        Assert.Equal(snapshot.UnprojectedMousePosition, singular.UnprojectedMousePosition);
        ui.DispatchEvents();
        Assert.Equal(0, dispatched);
    }

    [Fact]
    public void SyntheticEventsUseTheRegisteredSpecAndCustomInstancerLifetime()
    {
        RmlEvent snapshot;
        int released = 0;
        using (var ui = RmlUi.Create())
        {
            var id = ui.RegisterEventType("prepare-action", interruptible: false, bubbles: true);
            ui.RegisterEventInstancer(info => info.Type == "prepare-action"
                ? new(new Dictionary<string, object?> { ["value"] = "bound" }, () => released++)
                : null);
            using var context = ui.CreateContext("event-instancer-projection", 120, 80);
            using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
            var input = new Dictionary<string, object?> { ["position"] = new Vector3(1, 2, 3), ["value"] = "before" };
            var builder = document["target"].PrepareEvent("prepare-action").WithParameters(input);
            input["position"] = new Vector3(4, 5, 6);
            snapshot = builder.Build();
            Assert.Equal(1, released);
            Assert.Equal(id, snapshot.Id);
            Assert.Equal(RmlEventPhase.Target, snapshot.Phase);
            Assert.False(snapshot.IsInterruptible);
        }
        Assert.Equal("bound", snapshot.Value);
        Assert.Equal(new Vector3(1, 2, 3), Assert.IsType<Vector3>(snapshot.Parameters["position"]));
        Assert.Equal("target", snapshot.CurrentTargetId);
        Assert.Equal(1, released);
    }

    [Fact]
    public void RejectsUnknownTypeUnattachedElementsAndCrossDocumentProjection()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-event-projection", 120, 80);
        using var first = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        using var second = context.LoadDocumentFromMemory("<rml><body><div id='other'/></body></rml>");
        var builder = first["target"].PrepareEvent("click");
        Assert.Throws<ArgumentException>(() => builder.At(second["other"]).Build());
        var detached = first.Root.RemoveChild(first["target"]);
        Assert.Throws<RmlException>(() => detached.PrepareEvent("click").Build());
        first.Root.AppendChild(detached);
        Assert.Throws<RmlException>(() => first["target"].PrepareEvent("unknown-event").Build());
        ui.RegisterEventType("unknown-event", interruptible: true, bubbles: true);
        Assert.Equal("unknown-event", first["target"].PrepareEvent("unknown-event").Build().Type);
        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => builder.Build());
    }

    [Fact]
    public void RejectsMalformedMouseParametersAndRecoversWithAFinitePair()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-event-mouse", 120, 80);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var target = document["target"];
        var builder = target.PrepareEvent("click").WithParameter("mouse_x", 3);
        Assert.Throws<RmlException>(() => builder.Build());
        Assert.Throws<RmlException>(() => builder.WithParameter("mouse_y", double.PositiveInfinity).Build());
        Assert.Throws<RmlException>(() => builder.WithParameter("mouse_y", "4").Build());
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithMousePosition(new(float.NaN, 4)));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.At(target, RmlEventPhase.None));
        var valid = builder.WithMousePosition(new(3, 4)).Build();
        Assert.Equal(new Vector2(3, 4), valid.UnprojectedMousePosition);
        var bytes = builder.WithParameters(new Dictionary<string, object?>
            { ["mouse_x"] = (byte)255, ["button"] = (byte)2 })
            .WithParameter("mouse_y", (sbyte)-12).Build();
        Assert.Equal(new Vector2(255, -12), bytes.UnprojectedMousePosition);
        Assert.Equal((byte)2, Assert.IsType<byte>(bytes.Parameters["button"]));
    }

    private sealed class Renderer : IRmlRenderer
    {
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
