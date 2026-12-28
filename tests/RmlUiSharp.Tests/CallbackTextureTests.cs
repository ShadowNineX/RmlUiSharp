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

    private sealed class TextureRenderer : IRmlRenderer
    {
        private nuint _nextHandle = 51;
        public bool FailNextUpload { get; set; }
        public List<byte[]> Uploads { get; } = [];
        public List<nuint> Releases { get; } = [];

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Uploads.Add(pixels.ToArray());
            if (!FailNextUpload) return _nextHandle++;
            FailNextUpload = false;
            return 0;
        }

        public void ReleaseTexture(nuint texture) => Releases.Add(texture);

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
