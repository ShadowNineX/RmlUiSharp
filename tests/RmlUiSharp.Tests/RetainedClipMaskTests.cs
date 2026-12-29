using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RetainedClipMaskTests
{
    private const string Markup = """
        <rml><body style="margin:0"><retained-mask style="display:block;width:20px;height:20px;clip:none"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(16, 0), new(255, 0, 0)), new(new(0, 16), new(255, 0, 0))];
    private static readonly int[] Indices = [0, 1, 2];

    [Fact]
    public void ReusesManagerGeometryForMasksAndOrdinaryDrawsAcrossFrames()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var origin = ui.CreateContext("mask-origin", 40, 30);
        using var context = ui.CreateContext("mask-sibling", 40, 30, renderer);
        using var geometry = origin.GetRenderManager().MakeGeometry(new(Triangle, Indices));
        ui.RegisterElementInstancer("retained-mask", _ => new Behavior(draw =>
        {
            draw.SetClipMask(geometry, new(2.4f, 1.4f));
            Assert.True(draw.State.HasClipMask);
            draw.Draw(geometry);
            draw.SetClipMask(geometry, inverse: true);
            Assert.Throws<InvalidOperationException>(geometry.Dispose);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        origin.Dispose();
        ui.ReleaseRenderManagers();
        context.Update().Render().Render();

        Assert.Equal(1, renderer.Compiles);
        Assert.Equal([(nuint)51, (nuint)51], renderer.Draws);
        Assert.Equal(new[]
        {
            (RmlClipMaskOperation.Set, (nuint)51, new Vector2(2, 1)),
            (RmlClipMaskOperation.SetInverse, (nuint)51, Vector2.Zero),
            (RmlClipMaskOperation.Set, (nuint)51, new Vector2(2, 1)),
            (RmlClipMaskOperation.SetInverse, (nuint)51, Vector2.Zero)
        }, renderer.Masks);
        Assert.False(renderer.MaskEnabled);
        Assert.Empty(renderer.Released);

        geometry.Dispose();
        Assert.Equal((nuint)51, Assert.Single(renderer.Released));
        Assert.Throws<ObjectDisposedException>(() => context.Render());
        Assert.Equal(4, renderer.Masks.Count);
    }

    [Fact]
    public void ReplaysTheSameRetainedMaskWithIdentityTransformAfterScissorAndLayerRestores()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("mask-replay", 40, 30);
        using var geometry = context.GetRenderManager().MakeGeometry(new(Triangle, Indices));
        var narrow = new RmlClip(1, 1, 10, 10);
        var wide = new RmlClip(0, 0, 20, 20);
        var drawTransform = Matrix4x4.CreateTranslation(3, 5, 0);
        ui.RegisterElementInstancer("retained-mask", _ => new Behavior(draw =>
        {
            draw.SetTransform(drawTransform);
            draw.SetScissor(narrow);
            draw.SetClipMask(geometry);
            draw.SetScissor(wide);
            Assert.True(draw.TryDrawLayer(outer =>
            {
                Assert.True(outer.TryDrawLayer(inner =>
                {
                    inner.SetScissor(narrow);
                    inner.SetTransform(Matrix4x4.CreateScale(2));
                }));
                Assert.Equal(wide, outer.State.Scissor);
                Assert.Equal(drawTransform, outer.State.Transform);
                outer.SetScissor(narrow);
            }));
            Assert.Equal(wide, draw.State.Scissor);
            Assert.Equal(drawTransform, renderer.Transform);
            draw.Draw(geometry);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render();

        Assert.Equal(1, renderer.Compiles);
        Assert.Equal((nuint)51, Assert.Single(renderer.Draws));
        Assert.Equal([(nuint)51, (nuint)51, (nuint)51, (nuint)51], renderer.Masks.Select(mask => mask.Geometry));
        Assert.Equal(new RmlClip?[] { narrow, wide, wide, wide }, renderer.MaskStates.Select(state => state.Scissor));
        Assert.Equal([0, 0, 2, 1], renderer.MaskStates.Select(state => state.LayerDepth));
        Assert.All(renderer.MaskStates, state => Assert.Equal(Matrix4x4.Identity, state.Transform));
        Assert.False(renderer.MaskEnabled);
        Assert.Equal(0, renderer.LayerDepth);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
    }

    [Fact]
    public void RejectsForeignGeometryAndRestoresTheMaskAfterCallbackFailure()
    {
        var renderer = new Recorder();
        var other = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("mask-local", 40, 30);
        using var foreignContext = ui.CreateContext("mask-foreign", 40, 30, other);
        var mesh = new RmlElementGeometry(Triangle, Indices);
        using var local = context.GetRenderManager().MakeGeometry(mesh);
        using var foreign = foreignContext.GetRenderManager().MakeGeometry(mesh);
        var geometry = foreign;
        ui.RegisterElementInstancer("retained-mask", _ => new Behavior(draw => draw.SetClipMask(geometry)));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();

        Assert.Throws<RmlException>(() => context.Render());
        Assert.Equal(0, renderer.Compiles);
        Assert.Equal(0, other.Compiles);
        Assert.False(renderer.MaskEnabled);
        Assert.Empty(renderer.Masks);

        geometry = local;
        renderer.FailMask = true;
        Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.False(renderer.MaskEnabled);
        Assert.Empty(renderer.Released);

        renderer.FailMask = false;
        context.Render();
        Assert.Equal((nuint)51, Assert.Single(renderer.Masks).Geometry);
        Assert.Equal(1, renderer.Compiles);
        Assert.False(renderer.MaskEnabled);
    }

    private delegate void DrawCallback(RmlElementRenderContext draw);
    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlCompiledClipMaskRenderer
    {
        private bool _active;
        public int Compiles { get; private set; }
        public bool MaskEnabled { get; private set; }
        public RmlClip? Scissor { get; private set; }
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public int LayerDepth { get; private set; }
        public bool FailMask { get; set; }
        public InvalidOperationException Error { get; } = new("The retained mask draw failed.");
        public List<(RmlClipMaskOperation Operation, nuint Geometry, Vector2 Translation)> Masks { get; } = [];
        public List<(RmlClip? Scissor, Matrix4x4 Transform, int LayerDepth)> MaskStates { get; } = [];
        public List<nuint> Draws { get; } = [];
        public List<nuint> Released { get; } = [];

        public void EnableClipMask(bool enable) => MaskEnabled = enable;
        public void SetScissor(RmlClip? region) => Scissor = region;
        public void SetTransform(Matrix4x4 transform) => Transform = transform;
        public nuint PushLayer() => (nuint)(++LayerDepth);
        public void PopLayer() => LayerDepth--;

        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            Assert.Equal(Triangle, vertices.ToArray());
            Assert.Equal(Indices, indices.ToArray());
            Assert.False(_active);
            _active = true;
            Compiles++;
            return 51;
        }

        public void RenderCompiledToClipMask(RmlClipMaskOperation operation, nuint geometry, Vector2 translation)
        {
            Assert.True(MaskEnabled && _active);
            if (FailMask) throw Error;
            Masks.Add((operation, geometry, translation));
            MaskStates.Add((Scissor, Transform, LayerDepth));
        }

        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
        {
            Assert.True(MaskEnabled && _active);
            Draws.Add(geometry);
        }

        public void ReleaseGeometry(nuint geometry)
        {
            Assert.True(_active);
            Assert.False(MaskEnabled);
            _active = false;
            Released.Add(geometry);
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
