using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CallbackTextureDrawingTests
{
    [Fact]
    public void RenderPreparesTheSharedManagerViewportBeforeGeneratingTheTexture()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var first = ui.CreateContext("callback-viewport-first", 80, 60);
        using var sibling = ui.CreateContext("callback-viewport-sibling", 120, 90, renderer);
        var firstManager = first.GetRenderManager();
        var siblingManager = sibling.GetRenderManager();
        Assert.True(firstManager.SharesResourcesWith(siblingManager));

        var generations = new List<(RmlRenderManagerIdentity Manager, (int, int) Viewport, int DrawCount)>();
        using var source = RmlCallbackTextureSource.FromFactoryWithContext(factory =>
        {
            generations.Add((factory.ManagerIdentity, factory.Viewport, renderer.Draws.Count));
            return new((nuint)(70 + generations.Count), 4, 4);
        });
        using var texture = source.GetTexture(siblingManager);
        ui.RegisterElementInstancer("callback-paint", _ => new Behavior(draw =>
            Assert.True(draw.DrawWithTexture(texture, Triangle, [0, 1, 2]))));
        using var firstDocument = first.LoadDocumentFromMemory(Markup).Show();
        using var siblingDocument = sibling.LoadDocumentFromMemory(Markup).Show();
        Assert.Empty(generations);

        sibling.Resize(140, 110).Update();
        first.Update();
        Assert.Equal((140, 110), firstManager.GetViewport());
        first.Render();
        Assert.Equal((firstManager.Identity, (80, 60), 0), Assert.Single(generations));
        Assert.Equal((nuint)71, Assert.Single(renderer.Draws));

        ui.ReleaseTextures(renderer);
        Assert.Equal((nuint)71, Assert.Single(renderer.ReleasedTextures));
        Assert.Equal((80, 60), siblingManager.GetViewport());
        sibling.Render();
        Assert.Equal(
            [(firstManager.Identity, (80, 60), 0), (firstManager.Identity, (140, 110), 1)],
            generations);
        Assert.Equal([(nuint)71, (nuint)72], renderer.Draws);
    }

    [Fact]
    public void RetainedGeometryFollowsUploadsWithoutKeepingTheTextureAlive()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("callback-paint", 120, 80);
        using var sibling = ui.CreateContext("callback-owner", 120, 80, renderer);
        int attempts = 0;
        using var first = sibling.GetRenderManager().MakeCallbackTexture(_ => ++attempts == 1
            ? default : new((nuint)(70 + attempts), 4, 4));
        var texture = first;
        var geometry = new RmlElementGeometry(Triangle, [0, 1, 2]);
        List<bool> drawn = [];
        ui.RegisterElementInstancer("callback-paint", _ => new Behavior(draw => drawn.Add(draw.DrawWithTexture(texture, geometry))));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render().Render().Render();
        Assert.Equal([false, true, true], drawn);
        Assert.Equal([(nuint)72, (nuint)72], renderer.Draws);
        Assert.Equal(1, renderer.Compiles);

        ui.ReleaseTextures(renderer);
        context.Render();
        Assert.Equal([(nuint)72, (nuint)72, (nuint)73], renderer.Draws);
        Assert.Equal(1, renderer.Compiles);
        texture.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.Render());
        Assert.Equal([(nuint)72, (nuint)73], renderer.ReleasedTextures);
        Assert.Equal(3, renderer.Draws.Count);
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));

        using var replacement = sibling.GetRenderManager().MakeCallbackTexture(_ => new(74, 4, 4));
        texture = replacement;
        context.Render();
        Assert.Equal((nuint)74, renderer.Draws[^1]);
        Assert.Equal(2, renderer.Compiles);
    }

    [Fact]
    public void TransientDrawRejectsAnotherRenderManagerBeforeUploading()
    {
        var renderer = new Recorder();
        var alternate = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("callback-paint", 120, 80);
        using var other = ui.CreateContext("callback-other", 120, 80, alternate);
        int unexpectedCalls = 0;
        using var source = new RmlCallbackTextureSource(backend =>
        {
            if (ReferenceEquals(renderer, backend)) return new(89, 4, 4);
            unexpectedCalls++;
            return new(88, 4, 4);
        });
        using var foreign = source.GetTexture(other.GetRenderManager());
        using var local = source.GetTexture(context.GetRenderManager());
        var texture = foreign;
        ui.RegisterElementInstancer("callback-paint", _ => new Behavior(draw => Assert.True(draw.DrawWithTexture(texture, Triangle, [0, 1, 2]))));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Equal(0, unexpectedCalls);
        Assert.Equal(0, renderer.Compiles);
        Assert.Empty(renderer.Draws);
        texture = local;
        context.Render();
        Assert.Equal((nuint)89, Assert.Single(renderer.Draws));
        Assert.Equal((nuint)51, Assert.Single(renderer.ReleasedGeometry));
    }

    private const string Markup = """
        <rml><body><callback-paint style="display:block;width:20px;height:20px"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(16, 0), new(255, 0, 0)), new(new(0, 16), new(255, 0, 0))];

    private delegate void DrawCallback(RmlElementRenderContext context);
    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlCompiledGeometryRenderer
    {
        public int Compiles { get; private set; }
        public List<nuint> Draws { get; } = [];
        public List<nuint> ReleasedGeometry { get; } = [];
        public List<nuint> ReleasedTextures { get; } = [];
        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices) => (nuint)(50 + ++Compiles);
        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture) => Draws.Add(texture);
        public void ReleaseGeometry(nuint geometry) => ReleasedGeometry.Add(geometry);
        public void ReleaseTexture(nuint texture) => ReleasedTextures.Add(texture);
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
