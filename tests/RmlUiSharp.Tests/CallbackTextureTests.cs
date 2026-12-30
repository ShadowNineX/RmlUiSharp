using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CallbackTextureTests
{
    [Fact]
    public void CopiedPixelsUploadLazilyRetryAndReleaseOnce()
    {
        var renderer = new TextureRenderer { FailNextUpload = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("callback-pixels", 80, 60);
        var manager = context.GetRenderManager();
        byte[] source = [12, 8, 4, 16, 25, 50, 75, 100];
        using var texture = manager.MakeCallbackTexture(source, 2, 1);
        Assert.Same(manager, texture.Manager);
        Array.Clear(source);
        Assert.Empty(renderer.Uploads);

        Assert.Equal((0, 0), texture.GetDimensions());
        Assert.Equal((2, 1), texture.GetDimensions());
        Assert.Equal((2, 1), texture.GetDimensions());
        Assert.Equal(2, renderer.Uploads.Count);
        Assert.All(renderer.Uploads, upload => Assert.Equal([12, 8, 4, 16, 25, 50, 75, 100], upload));

        ui.ReleaseTextures(renderer);
        Assert.Equal([(nuint)51], renderer.Releases);
        Assert.Equal((2, 1), texture.GetDimensions());
        Assert.Equal(3, renderer.Uploads.Count);
        texture.Dispose();
        texture.Dispose();
        Assert.True(texture.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => texture.GetDimensions());
        Assert.Equal([(nuint)51, (nuint)52], renderer.Releases);
    }

    [Fact]
    public void FactoryReceivesSelectedBackendAndRecoversFromCallbackFailure()
    {
        var defaultRenderer = new TextureRenderer();
        var renderer = new TextureRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(defaultRenderer).Build();
        using var context = ui.CreateContext("callback-factory", 80, 60, renderer);
        var error = new InvalidOperationException("generation failed");
        int calls = 0;
        using var texture = context.GetRenderManager().MakeCallbackTexture(backend =>
        {
            Assert.Same(renderer, backend);
            if (++calls == 1) throw error;
            if (calls == 2) return new(87, 0, 4);
            return new(88, 8, 4);
        });
        Assert.Equal(0, calls);
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => texture.GetDimensions()));
        Assert.Throws<RmlException>(() => texture.GetDimensions());
        Assert.Equal((nuint)87, Assert.Single(renderer.Releases));
        Assert.Equal((8, 4), texture.GetDimensions());
        Assert.Equal((8, 4), texture.GetDimensions());
        Assert.Equal(3, calls);
        texture.Dispose();
        Assert.Equal([(nuint)87, (nuint)88], renderer.Releases);
        Assert.Empty(defaultRenderer.Releases);
    }

    [Fact]
    public void ContextFactoryReadsTheLiveViewportOnEachAttemptAndGuardsRmlUi()
    {
        var renderer = new TextureRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("callback-live-viewport", 80, 60);
        var manager = context.GetRenderManager();
        var viewports = new List<(int Width, int Height)>();
        using var texture = manager.MakeCallbackTextureWithContext(draw =>
        {
            Assert.Same(renderer, draw.Renderer);
            Assert.Equal(manager.Identity, draw.ManagerIdentity);
            Assert.Throws<InvalidOperationException>(() => context.GetRenderManager());
            viewports.Add(draw.Viewport);
            return viewports.Count == 1 ? default : new(101, 2, 1);
        });

        Assert.Empty(viewports);
        context.Resize(96, 72);
        Assert.Equal((0, 0), texture.GetDimensions());
        context.Resize(128, 96);
        Assert.Equal((2, 1), texture.GetDimensions());
        Assert.Equal([(96, 72), (128, 96)], viewports);
    }

    [Fact]
    public void SharedContextFactoryUsesEachGeneratingManagerAfterTheOriginCloses()
    {
        var firstRenderer = new TextureRenderer();
        var secondRenderer = new TextureRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).Build();
        using var origin = ui.CreateContext("callback-context-origin", 80, 60);
        using var sibling = ui.CreateContext("callback-context-sibling", 120, 90, firstRenderer);
        using var other = ui.CreateContext("callback-context-other", 200, 150, secondRenderer);
        var originManager = origin.GetRenderManager();
        var siblingManager = sibling.GetRenderManager();
        var otherManager = other.GetRenderManager();
        var observed = new List<(IRmlRenderBackend Renderer, RmlRenderManagerIdentity Manager, (int, int) Viewport)>();
        using var source = RmlCallbackTextureSource.FromFactoryWithContext(draw =>
        {
            observed.Add((draw.Renderer, draw.ManagerIdentity, draw.Viewport));
            return new((nuint)(100 + observed.Count), draw.Viewport.Width, draw.Viewport.Height);
        });

        using var unused = source.GetTexture(originManager);
        using var otherView = source.GetTexture(otherManager);
        Assert.Empty(observed);
        origin.Dispose();
        Assert.True(unused.IsDisposed);
        sibling.Resize(140, 110);
        other.Resize(240, 180);
        using var siblingView = source.GetTexture(siblingManager);
        Assert.Equal((140, 110), siblingView.GetDimensions());
        Assert.Equal((240, 180), otherView.GetDimensions());

        ui.ReleaseTextures(firstRenderer);
        sibling.Resize(160, 120);
        Assert.Equal((160, 120), siblingView.GetDimensions());
        Assert.Equal((240, 180), otherView.GetDimensions());
        Assert.Equal(
            [(firstRenderer, originManager.Identity, (140, 110)),
             (secondRenderer, otherManager.Identity, (240, 180)),
             (firstRenderer, siblingManager.Identity, (160, 120))],
            observed);
    }

    [Fact]
    public void DisposalWorksAfterOriginClosesAndAfterNativeManagerRetires()
    {
        var renderer = new TextureRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var origin = ui.CreateContext("callback-origin", 80, 60);
        using var sibling = ui.CreateContext("callback-sibling", 80, 60, renderer);
        var manager = origin.GetRenderManager();
        using var explicitTexture = manager.MakeCallbackTexture(_ => new(201, 2, 1));
        using var retiredTexture = manager.MakeCallbackTexture(_ => new(202, 3, 1));
        Assert.Equal((2, 1), explicitTexture.GetDimensions());
        Assert.Equal((3, 1), retiredTexture.GetDimensions());

        origin.Dispose();
        Assert.Throws<ObjectDisposedException>(() => retiredTexture.GetDimensions());
        ui.ReleaseRenderManagers();
        Assert.Empty(renderer.Releases);
        explicitTexture.Dispose();
        Assert.Equal([(nuint)201], renderer.Releases);
        sibling.Dispose();
        ui.ReleaseRenderManagers();
        Assert.Equal([(nuint)201, (nuint)202], renderer.Releases);
        retiredTexture.Dispose();
        Assert.Equal(2, renderer.Releases.Count);
        using var replacement = ui.CreateContext("callback-origin", 80, 60, renderer);
        using var last = replacement.GetRenderManager().MakeCallbackTexture(_ => new(203, 4, 1));
        Assert.Equal((4, 1), last.GetDimensions());
        ui.Dispose();
        Assert.Equal([(nuint)201, (nuint)202, (nuint)203], renderer.Releases);
        last.Dispose();
        Assert.True(last.IsDisposed);
    }

    [Fact]
    public void SourceSharesAnUploadAcrossSiblingContextsAndKeepsManagersIndependent()
    {
        var firstRenderer = new TextureRenderer();
        var secondRenderer = new TextureRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).Build();
        using var origin = ui.CreateContext("callback-source-origin", 80, 60);
        using var sibling = ui.CreateContext("callback-source-sibling", 80, 60);
        using var other = ui.CreateContext("callback-source-other", 80, 60, secondRenderer);
        var firstManager = origin.GetRenderManager();
        var secondManager = other.GetRenderManager();
        int firstCalls = 0;
        int secondCalls = 0;
        var error = new InvalidOperationException("generation failed");
        using var source = new RmlCallbackTextureSource(backend =>
        {
            if (ReferenceEquals(backend, firstRenderer))
                return new((nuint)(100 + ++firstCalls), 2, 1);
            Assert.Same(secondRenderer, backend);
            return ++secondCalls switch
            {
                1 => throw error,
                2 => default,
                _ => new(201, 1, 4)
            };
        });

        using var first = source.GetTexture(firstManager);
        using var otherTexture = source.GetTexture(secondManager);
        Assert.Equal(0, firstCalls);
        Assert.Equal(0, secondCalls);
        Assert.Equal((2, 1), first.GetDimensions());
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => otherTexture.GetDimensions()));
        Assert.Equal((0, 0), otherTexture.GetDimensions());
        Assert.Equal((1, 4), otherTexture.GetDimensions());

        origin.Dispose();
        Assert.True(first.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => source.GetTexture(firstManager));
        using var siblingView = source.GetTexture(sibling.GetRenderManager());
        Assert.Equal((2, 1), siblingView.GetDimensions());
        Assert.Equal(1, firstCalls);
        siblingView.Dispose();
        Assert.Empty(firstRenderer.Releases);
        Assert.Throws<ObjectDisposedException>(() => siblingView.GetDimensions());

        using var newView = source.GetTexture(sibling.GetRenderManager());
        ui.ReleaseTextures(firstRenderer);
        Assert.Equal((nuint)101, Assert.Single(firstRenderer.Releases));
        Assert.Empty(secondRenderer.Releases);
        Assert.Equal((2, 1), newView.GetDimensions());
        Assert.Equal((1, 4), otherTexture.GetDimensions());
        Assert.Equal(2, firstCalls);
        Assert.Equal(3, secondCalls);

        source.Dispose();
        source.Dispose();
        Assert.True(newView.IsDisposed);
        Assert.True(otherTexture.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => newView.GetDimensions());
        Assert.Throws<ObjectDisposedException>(() => source.GetTexture(secondManager));
        Assert.Equal([(nuint)101, (nuint)102], firstRenderer.Releases);
        Assert.Equal((nuint)201, Assert.Single(secondRenderer.Releases));
    }

    [Fact]
    public void PixelSourceCopiesInputAndSurvivesManagerRetirementAndSessionShutdown()
    {
        byte[] pixels = [12, 8, 4, 16];
        using var source = new RmlCallbackTextureSource(pixels, 1, 1);
        Array.Clear(pixels);
        var renderer = new TextureRenderer();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            using var origin = ui.CreateContext("callback-source-pixels", 80, 60);
            using var first = source.GetTexture(origin.GetRenderManager());
            Assert.Empty(renderer.Uploads);
            Assert.Equal((1, 1), first.GetDimensions());
            origin.Dispose();
            ui.ReleaseRenderManagers();
            Assert.Equal((nuint)51, Assert.Single(renderer.Releases));

            using var replacement = ui.CreateContext("callback-source-pixels", 80, 60);
            using var second = source.GetTexture(replacement.GetRenderManager());
            Assert.False(first.Manager.SharesResourcesWith(second.Manager));
            Assert.Equal((1, 1), second.GetDimensions());
        }
        Assert.Equal([(nuint)51, (nuint)52], renderer.Releases);
        Assert.Equal(2, renderer.Uploads.Count);
        Assert.All(renderer.Uploads, upload => Assert.Equal([12, 8, 4, 16], upload));

        var newRenderer = new TextureRenderer();
        using var newUi = RmlUi.CreateBuilder().WithRenderer(newRenderer).Build();
        using var newContext = newUi.CreateContext("callback-source-pixels", 80, 60);
        using var third = source.GetTexture(newContext.GetRenderManager());
        Assert.Equal((1, 1), third.GetDimensions());
        Assert.Equal([12, 8, 4, 16], Assert.Single(newRenderer.Uploads));
        source.Dispose();
        Assert.Equal((nuint)51, Assert.Single(newRenderer.Releases));
        Assert.Equal(2, renderer.Releases.Count);
    }

    [Fact]
    public void SourceDisposalReleasesOtherManagersAfterRendererFailure()
    {
        var error = new InvalidOperationException("release failed");
        var firstRenderer = new TextureRenderer { ReleaseError = error };
        var secondRenderer = new TextureRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).Build();
        using var firstContext = ui.CreateContext("callback-source-release-first", 80, 60);
        using var secondContext = ui.CreateContext("callback-source-release-second", 80, 60, secondRenderer);
        using var source = new RmlCallbackTextureSource(_ => new(201, 2, 1));
        using var first = source.GetTexture(firstContext.GetRenderManager());
        using var second = source.GetTexture(secondContext.GetRenderManager());
        Assert.Equal((2, 1), first.GetDimensions());
        Assert.Equal((2, 1), second.GetDimensions());

        Assert.Same(error, Assert.Throws<InvalidOperationException>(source.Dispose));
        Assert.True(first.IsDisposed);
        Assert.True(second.IsDisposed);
        source.Dispose();
        Assert.Equal((nuint)201, Assert.Single(firstRenderer.Releases));
        Assert.Equal((nuint)201, Assert.Single(secondRenderer.Releases));
    }

    private sealed class TextureRenderer : IRmlRenderer
    {
        private nuint _nextHandle = 51;
        public bool FailNextUpload { get; set; }
        public Exception? ReleaseError { get; init; }
        public List<byte[]> Uploads { get; } = [];
        public List<nuint> Releases { get; } = [];

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Uploads.Add(pixels.ToArray());
            if (!FailNextUpload) return _nextHandle++;
            FailNextUpload = false;
            return 0;
        }

        public void ReleaseTexture(nuint texture)
        {
            Releases.Add(texture);
            if (ReleaseError is not null) throw ReleaseError;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
