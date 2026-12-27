using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CustomElementTests
{
    private sealed class TestRenderer : IRmlRenderer
    {
        public List<(RmlVertex[] Vertices, int[] Indices, Vector2 Translation, nuint Texture)> Draws { get; } = [];
        public RmlTexture LoadTexture(string source) => source == "?custom-texture" ? new(71, 1, 1) : default;
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
            => Draws.Add((vertices.ToArray(), indices.ToArray(), translation, texture));
    }

    private sealed class Behavior : IRmlCustomElement
    {
        public int Updates { get; private set; }
        public int Layouts { get; private set; }
        public int Resizes { get; private set; }
        public int Renders { get; private set; }
        public int DensityChanges { get; private set; }
        public int StyleChanges { get; private set; }
        public int Releases { get; private set; }
        public RmlIntrinsicDimensions? Intrinsic { get; set; }
        public Action? ReleaseAction { get; set; }
        public List<IReadOnlyDictionary<string, object?>> Attributes { get; } = [];
        public List<RmlEvent> Actions { get; } = [];
        public void OnUpdate() => Updates++;
        public void OnLayout() => Layouts++;
        public void OnResize() => Resizes++;
        public void OnRender() => Renders++;
        public void OnDpRatioChange() => DensityChanges++;
        public void OnStyleSheetChange() => StyleChanges++;
        public void OnAttributesChanged(IReadOnlyDictionary<string, object?> attributes) => Attributes.Add(attributes);
        public RmlIntrinsicDimensions? GetIntrinsicDimensions() => Intrinsic;
        public void OnDefaultAction(RmlEvent value) => Actions.Add(value);
        public void OnRelease()
        {
            Releases++;
            ReleaseAction?.Invoke();
        }
    }

    [Fact]
    public void RegistrationIsSessionScopedAndNeverReplacesNativeInstancers()
    {
        using (var ui = RmlUi.Create())
        {
            Assert.True(ui.HasElementInstancer("*"));
            Assert.True(ui.HasElementInstancer("input"));
            Assert.False(ui.HasElementInstancer("custom-gauge"));
            ui.RegisterElementInstancer("custom-gauge", _ => new Behavior());
            Assert.True(ui.HasElementInstancer("custom-gauge"));
            Assert.Throws<RmlException>(() => ui.RegisterElementInstancer("custom-gauge", _ => new Behavior()));
            Assert.Throws<RmlException>(() => ui.RegisterElementInstancer("input", _ => new Behavior()));
            Assert.Throws<ArgumentException>(() => ui.RegisterElementInstancer("*", _ => new Behavior()));
            Assert.Throws<ArgumentException>(() => ui.RegisterElementInstancer("BadTag", _ => new Behavior()));
            Assert.Throws<ArgumentNullException>(() => ui.RegisterElementInstancer("bad", null!));
        }

        using var next = RmlUi.Create();
        Assert.False(next.HasElementInstancer("custom-gauge"));
        next.RegisterElementInstancer("custom-gauge", _ => new Behavior());
        Assert.True(next.HasElementInstancer("custom-gauge"));
    }

    [Fact]
    public void CustomMarkupReceivesPerInstanceCallbacksAndIntrinsicDimensions()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new TestRenderer()).Build();
        ui.RegisterEventType("measure", true, true, RmlDefaultActionPhase.TargetAndBubble);
        var created = new List<(RmlElementInstantiation Instance, Behavior Behavior)>();
        ui.RegisterElementInstancer("custom-gauge", args =>
        {
            var behavior = new Behavior { Intrinsic = new(new Vector2(32, 16), 2) };
            created.Add((args, behavior));
            return behavior;
        });

        using var context = ui.CreateContext("custom-element", 240, 160);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><div id='parent'><custom-gauge id='first' label='Caf\u00e9'/><custom-gauge id='second'/></div></body></rml>").Show();
        Assert.Equal(2, created.Count);
        var (instance, first) = created.Single(entry => Equals(entry.Instance.Attributes["id"], "first"));
        var second = created.Single(entry => Equals(entry.Instance.Attributes["id"], "second")).Behavior;
        Assert.NotSame(first, second);
        Assert.Equal("custom-gauge", instance.Tag);
        Assert.Equal("div", instance.ParentTag);
        Assert.Equal("parent", instance.ParentId);
        Assert.Equal("Caf\u00e9", instance.Attributes["label"]);
        var element = document["first"];
        context.Update().Render();
        Assert.True(element.TryGetIntrinsicDimensions(out var dimensions, out var ratio));
        Assert.Equal(new Vector2(32, 16), dimensions);
        Assert.Equal(2f, ratio);
        Assert.True(first.Updates > 0);
        Assert.True(first.Layouts > 0);
        Assert.True(first.Resizes > 0);
        Assert.True(first.Renders > 0);
        int density = first.DensityChanges, style = first.StyleChanges;
        context.SetScale(2).Update();
        Assert.True(first.DensityChanges > density);
        using var sheet = ui.LoadStyleSheetFromMemory("custom-gauge { width: 30px; }"u8, "custom.rcss");
        document.SetStyleSheetContainer(sheet);
        context.Update();
        Assert.True(first.StyleChanges > style);

        element.SetAttribute("level", 42);
        Assert.Equal(42, first.Attributes.Last()["level"]);
        element.RemoveAttribute("level");
        Assert.Null(first.Attributes.Last()["level"]);
        Assert.Equal("Caf\u00e9", instance.Attributes["label"]);
        Assert.True(element.DispatchEvent("measure", new Dictionary<string, object?> { ["value"] = "request", ["amount"] = 7 }));
        var action = Assert.Single(first.Actions, e => e.Type == "measure");
        Assert.Equal("first", action.TargetId);
        Assert.Equal("request", action.Value);
        Assert.Equal(7, action.Parameters["amount"]);

        document.Close();
        context.Update();
        Assert.Equal(1, first.Releases);
        Assert.Equal(1, second.Releases);
    }

    [Fact]
    public void DetachedFactoryRetainsTypedAttributesAndReleasesExactlyOnce()
    {
        using var ui = RmlUi.Create();
        var instances = new List<(RmlElementInstantiation, Behavior)>();
        ui.RegisterElementInstancer("custom-gauge", args =>
        {
            var handler = new Behavior();
            instances.Add((args, handler));
            return handler;
        });
        using var context = ui.CreateContext("custom-element-detached", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = document["root"];
        var custom = root.InstanceElement("custom-gauge", "custom-pilot", new Dictionary<string, object?>
        {
            ["id"] = "pilot", ["index"] = 7, ["color"] = new Vector4(1, 2, 3, 4)
        });
        Assert.True(custom.IsDetached);
        var (instance, handler) = Assert.Single(instances);
        Assert.Equal("custom-pilot", instance.Tag);
        Assert.Equal("root", instance.ParentId);
        Assert.Equal(7, instance.Attributes["index"]);
        Assert.Equal(new Vector4(1, 2, 3, 4), instance.Attributes["color"]);
        Assert.False(custom.TryGetIntrinsicDimensions(out _, out _));
        custom.ReleaseDetached();
        Assert.Equal(1, handler.Releases);
        document.Close();
        context.Update();
        Assert.Equal(1, handler.Releases);
    }

    private sealed class DrawingBehavior : IRmlCustomElement
    {
        public Vector2 RenderSize { get; private set; }
        public string? Texture { get; set; }
        public int[] Indices { get; set; } = [0, 1, 2];
        public RmlVertex[] Vertices { get; set; } =
        [
            new(new(0, 0), new(255, 0, 0), new(0, 0)),
            new(new(10, 0), new(255, 0, 0), new(1, 0)),
            new(new(0, 10), new(255, 0, 0), new(0, 1))
        ];

        public void OnRender(RmlElementRenderContext context)
        {
            RenderSize = context.Size;
            context.Draw(Vertices, Indices, Texture);
        }
    }

    [Fact]
    public void CustomGeometryUsesNativeElementOffsetAndTextureAndRejectsBadMeshes()
    {
        var renderer = new TestRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var drawing = new DrawingBehavior();
        ui.RegisterElementInstancer("custom-draw", _ => drawing);
        using var context = ui.CreateContext("custom-geometry", 64, 64);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><custom-draw id="draw" style="position:absolute;left:8px;top:6px;display:block;width:12px;height:14px;"/></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal(new Vector2(12, 14), drawing.RenderSize);
        var draw = Assert.Single(renderer.Draws);
        Assert.Equal(drawing.Vertices, draw.Vertices);
        Assert.Equal(drawing.Indices, draw.Indices);
        Assert.Equal(new Vector2(8, 6), draw.Translation);
        Assert.Equal((nuint)0, draw.Texture);

        drawing.Texture = "?custom-texture";
        renderer.Draws.Clear();
        context.Render();
        Assert.Equal((nuint)71, Assert.Single(renderer.Draws).Texture);

        drawing.Indices = [0, 1, 3];
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Render());
        drawing.Indices = [0, 1, 2];
        drawing.Texture = "?missing";
        Assert.Throws<RmlException>(() => context.Render());
        drawing.Texture = null;
        drawing.Vertices[0] = new(new(float.NaN, 0), new(255, 0, 0));
        Assert.Throws<ArgumentException>(() => context.Render());
        drawing.Vertices[0] = new(new(0, 0), new(255, 0, 0));
        renderer.Draws.Clear();
        context.Render();
        Assert.Single(renderer.Draws);
    }

    [Fact]
    public void ShutdownReleasesAttachedAndDetachedElementsAndSurfacesReleaseErrors()
    {
        using var ui = RmlUi.Create();
        var instances = new List<Behavior>();
        var exception = new InvalidOperationException("release failure");
        ui.RegisterElementInstancer("custom-gauge", _ =>
        {
            var instance = new Behavior();
            instances.Add(instance);
            return instance;
        });
        using var context = ui.CreateContext("release-custom-elements", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><custom-gauge id='first'/></body></rml>");
        var detached = document.CreateElement("custom-gauge");
        Assert.Equal(2, instances.Count);
        instances[1].ReleaseAction = () => throw exception;
        Assert.Same(exception, Assert.Throws<InvalidOperationException>(detached.ReleaseDetached));
        Assert.Equal(1, instances[1].Releases);
        document.CreateElement("custom-gauge");
        Assert.Equal(3, instances.Count);
        ui.Dispose();
        Assert.All(instances, instance => Assert.Equal(1, instance.Releases));
    }

    [Fact]
    public void FactoryRejectionAndCallbackFailureRecoverWithoutReentry()
    {
        using var ui = RmlUi.Create();
        ui.RegisterElementInstancer("reject", _ => null);
        var expected = new InvalidOperationException("factory failure");
        ui.RegisterElementInstancer("throw", _ => throw expected);
        var handler = new Behavior { Intrinsic = new(new Vector2(float.NaN, 1)) };
        ui.RegisterElementInstancer("invalid-size", _ => handler);
        ui.RegisterElementInstancer("reenter", _ =>
        {
            ui.HasElementInstancer("input");
            return new Behavior();
        });
        using var context = ui.CreateContext("custom-element-errors", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = document["root"];
        Assert.Throws<RmlException>(() => root.InstanceElement("reject", "reject"));
        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => root.InstanceElement("throw", "throw")));
        Assert.Throws<InvalidOperationException>(() => root.InstanceElement("reenter", "reenter"));
        var element = root.InstanceElement("invalid-size", "invalid-size");
        Assert.Throws<ArgumentOutOfRangeException>(() => element.TryGetIntrinsicDimensions(out _, out _));
        handler.Intrinsic = new(new Vector2(40, 20), 2);
        Assert.True(element.TryGetIntrinsicDimensions(out var size, out var ratio));
        Assert.Equal(new Vector2(40, 20), size);
        Assert.Equal(2f, ratio);
        element.ReleaseDetached();
        Assert.Equal(1, handler.Releases);
    }
}
