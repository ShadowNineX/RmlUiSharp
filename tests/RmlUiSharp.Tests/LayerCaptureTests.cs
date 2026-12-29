using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LayerCaptureTests
{
    [Fact]
    public void CaptureUsesActiveScissorAndExpiresWithoutCapturingAnotherLayer()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("capture-draw", 120, 80);
        using var sibling = ui.CreateContext("capture-owner", 120, 80, renderer);
        var manager = sibling.GetRenderManager();
        RmlCallbackTexture? captured = null;
        bool takeCapture = true;
        bool? drawn = null;
        ui.RegisterElementInstancer("capture-draw", _ => new Behavior(draw =>
        {
            Assert.Null(draw.TryCaptureLayerTexture(manager));
            draw.IntersectScissor(new(2, 3, 10, 7));
            Assert.True(draw.TryDrawLayer(layer =>
            {
                if (takeCapture)
                {
                    layer.SetScissor(new(1, 2, 14, 9));
                    Assert.Null(layer.TryCaptureLayerTexture(manager));
                    layer.IntersectScissor(new(2, 3, 10, 7));
                    captured = layer.TryCaptureLayerTexture(manager);
                    layer.IntersectScissor(new(2, 3, 0, 0));
                    Assert.Null(layer.TryCaptureLayerTexture(manager));
                }
                else
                {
                    drawn = layer.DrawWithTexture(captured!, Triangle, [0, 1, 2]);
                }
            }));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render();
        using var snapshot = Assert.IsType<RmlCallbackTexture>(captured);
        Assert.Same(manager, snapshot.Manager);
        Assert.Equal((10, 7), snapshot.GetDimensions());
        var capture = Assert.Single(renderer.Captures);
        Assert.Equal(1, capture.LayerDepth);
        Assert.Equal(new RmlClip(2, 3, 10, 7), capture.Scissor);
        Assert.Equal(0, renderer.LayerDepth);

        takeCapture = false;
        context.Render();
        Assert.True(drawn);
        Assert.Equal((nuint)71, Assert.Single(renderer.DrawnTextures));
        ui.ReleaseTextures(renderer);
        Assert.Equal((0, 0), snapshot.GetDimensions());
        context.Render();
        Assert.False(drawn);
        Assert.Single(renderer.DrawnTextures);
        Assert.Single(renderer.Captures);
        snapshot.Dispose();
        Assert.Equal((nuint)71, Assert.Single(renderer.ReleasedTextures));
    }

    [Fact]
    public void BackendDeclinesCaptureAndForeignManagerCannotStartIt()
    {
        var renderer = new Recorder { CanCapture = false };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("capture-draw", 120, 80);
        var alternate = new Recorder();
        using var foreign = ui.CreateContext("capture-foreign", 120, 80, alternate);
        var manager = context.GetRenderManager();
        var otherManager = foreign.GetRenderManager();
        bool tryForeign = false;
        ui.RegisterElementInstancer("capture-draw", _ => new Behavior(draw =>
        {
            Assert.True(draw.TryDrawLayer(layer =>
            {
                layer.IntersectScissor(new(2, 3, 10, 7));
                Assert.Null(layer.TryCaptureLayerTexture(tryForeign ? otherManager : manager));
            }));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render();
        Assert.Single(renderer.Captures);
        tryForeign = true;
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Single(renderer.Captures);
        Assert.Empty(alternate.Captures);
        Assert.Equal(0, renderer.LayerDepth);
        Assert.Empty(renderer.ReleasedTextures);
    }

    [Fact]
    public void ThrowingBackendDiscardsLayerRestoresScissorAndCanRetry()
    {
        var error = new InvalidOperationException("backend capture failed");
        var renderer = new Recorder { NextCaptureError = error };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("capture-draw", 120, 80);
        var manager = context.GetRenderManager();
        RmlCallbackTexture? captured = null;
        var outer = new RmlClip(1, 1, 16, 16);
        ui.RegisterElementInstancer("capture-draw", _ => new Behavior(draw =>
        {
            draw.IntersectScissor(outer);
            bool composited = draw.TryDrawLayer(layer =>
            {
                layer.IntersectScissor(new(2, 3, 10, 7));
                captured = layer.TryCaptureLayerTexture(manager);
            });
            Assert.Equal(outer, draw.State.Scissor);
            Assert.Equal(captured is not null, composited);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update();
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Null(captured);
        Assert.Equal(0, renderer.LayerDepth);
        Assert.Equal(0, renderer.Composites);
        Assert.Empty(renderer.ReleasedTextures);

        context.Render();
        using var snapshot = Assert.IsType<RmlCallbackTexture>(captured);
        Assert.Equal((10, 7), snapshot.GetDimensions());
        Assert.Equal(2, renderer.Captures.Count);
        Assert.Equal(1, renderer.Composites);
        snapshot.Dispose();
        Assert.Equal((nuint)71, Assert.Single(renderer.ReleasedTextures));
    }

    [Fact]
    public void OffscreenCaptureSurvivesItsLayerAndRestoresStateAfterFailureAndRetry()
    {
        var error = new InvalidOperationException("backend offscreen capture failed");
        var renderer = new Recorder { NextCaptureError = error };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("capture-draw", 120, 80);
        var manager = context.GetRenderManager();
        var outer = new RmlClip(1, 1, 16, 16);
        var inner = new RmlClip(2, 3, 10, 7);
        var transform = Matrix4x4.CreateTranslation(3, 5, 0);
        RmlCallbackTexture? captured = null;
        bool takeCapture = true;
        ui.RegisterElementInstancer("capture-draw", _ => new Behavior(draw =>
        {
            draw.SetScissor(outer);
            draw.SetTransform(transform);
            if (takeCapture)
            {
                bool completed = draw.TryDrawOffscreenLayer(layer =>
                {
                    layer.SetScissor(inner);
                    layer.SetTransform(Matrix4x4.CreateScale(2));
                    layer.Draw(Triangle, [0, 1, 2]);
                    captured = layer.TryCaptureLayerTexture(manager);
                });
                Assert.Equal(captured is not null, completed);
                Assert.Equal(outer, draw.State.Scissor);
                Assert.Equal(transform, draw.State.Transform);
            }
            else Assert.True(draw.DrawWithTexture(captured!, Triangle, [0, 1, 2]));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update();
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Null(captured);
        Assert.Equal(0, renderer.LayerDepth);
        Assert.Equal(0, renderer.Composites);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);

        context.Render();
        using var snapshot = Assert.IsType<RmlCallbackTexture>(captured);
        Assert.Equal((10, 7), snapshot.GetDimensions());
        Assert.Equal(2, renderer.Captures.Count);
        Assert.All(renderer.Captures, capture =>
        {
            Assert.Equal(1, capture.LayerDepth);
            Assert.Equal(inner, capture.Scissor);
        });

        takeCapture = false;
        context.Render();
        Assert.Equal(new[] { (1, (nuint)0), (1, (nuint)0), (0, (nuint)71) }, renderer.DrawTargets);
        Assert.Equal(0, renderer.Composites);
        Assert.Equal(0, renderer.LayerDepth);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
        Assert.Empty(renderer.ReleasedTextures);
        snapshot.Dispose();
        Assert.Equal((nuint)71, Assert.Single(renderer.ReleasedTextures));
    }

    private const string Markup = """
        <rml><body><capture-draw style="display:block;width:20px;height:20px"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(16, 0), new(255, 0, 0)), new(new(0, 16), new(255, 0, 0))];

    private delegate void DrawCallback(RmlElementRenderContext context);
    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlRenderer
    {
        public RmlClip? Scissor { get; private set; }
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public bool CanCapture { get; init; } = true;
        public Exception? NextCaptureError { get; set; }
        public int LayerDepth { get; private set; }
        public int Composites { get; private set; }
        public List<(int LayerDepth, RmlClip? Scissor)> Captures { get; } = [];
        public List<nuint> DrawnTextures { get; } = [];
        public List<(int LayerDepth, nuint Texture)> DrawTargets { get; } = [];
        public List<nuint> ReleasedTextures { get; } = [];
        public void SetScissor(RmlClip? clip) => Scissor = clip;
        public void SetTransform(Matrix4x4 transform) => Transform = transform;
        public nuint PushLayer() => (nuint)(++LayerDepth);
        public void PopLayer() => LayerDepth--;
        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode mode, ReadOnlySpan<nuint> filters) => Composites++;
        public nuint SaveLayerAsTexture()
        {
            Captures.Add((LayerDepth, Scissor));
            if (NextCaptureError is { } error)
            {
                NextCaptureError = null;
                throw error;
            }
            return CanCapture ? 71u : 0u;
        }
        public void ReleaseTexture(nuint texture) => ReleasedTextures.Add(texture);
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            DrawnTextures.Add(texture);
            DrawTargets.Add((LayerDepth, texture));
        }
    }
}
