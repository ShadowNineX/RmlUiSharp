using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RendererRetirementTests
{
    [Fact]
    public void RefusesTheDefaultAndAnInUseSecondaryWithoutReleasingResources()
    {
        var fallback = new Renderer();
        var secondary = new Renderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(fallback).Build();
        using var main = ui.CreateContext("main", 80, 60);
        using var first = ui.CreateContext("first", 80, 60, secondary);
        using var second = ui.CreateContext("second", 80, 60, secondary);
        var file = new RmlTextureSource("secondary.tga").GetTexture(second.GetRenderManager());
        Assert.Equal((8, 8), file.GetDimensions());
        Assert.Throws<ArgumentException>(() => ui.TryReleaseRenderer(fallback));
        Assert.Throws<ArgumentException>(() => ui.TryReleaseRenderer(new Renderer()));
        Assert.Throws<ArgumentNullException>(() => ui.TryReleaseRenderer(null!));
        Assert.False(ui.TryReleaseRenderer(secondary));
        first.Dispose();
        Assert.False(ui.TryReleaseRenderer(secondary));
        Assert.Empty(secondary.Releases);
        Assert.Equal((8, 8), file.GetDimensions());

        second.Dispose();
        Assert.True(ui.TryReleaseRenderer(secondary));
        Assert.Single(secondary.Releases);
        Assert.Empty(fallback.Releases);
        Assert.Equal(1, ui.ContextCount);
        using var replacement = ui.CreateContext("replacement", 80, 60, secondary);
        Assert.Equal((8, 8), new RmlTextureSource("secondary.tga").GetTexture(replacement.GetRenderManager()).GetDimensions());
        Assert.Equal(2, secondary.Uploads);
    }

    [Fact]
    public void ClosesDetachedImageBeforeRetiringItsUnrenderedFileTexture()
    {
        var secondary = new Renderer();
        var sentinel = new DetachedImageOwner();
        using var ui = RmlUi.Create();
        ui.RegisterElementInstancer("image-owner", _ => sentinel);
        using var context = ui.CreateContext("detached-image", 80, 60, secondary);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><image-owner id="owner"><img id="image" src="secondary.tga"/></image-owner></body></rml>
            """);
        var image = document["image"];
        Assert.True(image.TryGetIntrinsicDimensions(out var dimensions, out _));
        Assert.Equal(new Vector2(8, 8), dimensions);
        Assert.Equal(1, secondary.Uploads);
        var detached = document.Root.RemoveChild(document["owner"]);
        Assert.True(detached.IsDetached);
        Assert.True(image.IsAlive);
        Assert.Equal(0, sentinel.Releases);
        Assert.False(ui.TryReleaseRenderer(secondary));

        context.Dispose();
        Assert.Equal(1, sentinel.Releases);
        Assert.False(image.IsAlive);
        Assert.Empty(secondary.Draws);
        Assert.Empty(secondary.Releases);
        Assert.True(ui.TryReleaseRenderer(secondary));
        Assert.Single(secondary.Releases);

        using var replacement = ui.CreateContext("replacement-image", 80, 60, secondary);
        var texture = new RmlTextureSource("secondary.tga").GetTexture(replacement.GetRenderManager());
        Assert.Equal((8, 8), texture.GetDimensions());
        Assert.Equal(2, secondary.Uploads);
    }

    [Fact]
    public void RetainedGeometryAndNonFontCallbackTexturesPreventRetirementUntilReleased()
    {
        var secondary = new Renderer();
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("retained", 80, 60, secondary);
        var manager = context.GetRenderManager();
        using var geometry = manager.MakeGeometry(new(Triangle, [0, 1, 2]));
        using var texture = manager.MakeCallbackTexture([255, 255, 255, 255], 1, 1);
        Assert.Equal((1, 1), texture.GetDimensions());
        context.Dispose();

        Assert.False(ui.TryReleaseRenderer(secondary));
        Assert.Empty(secondary.Releases);
        geometry.Dispose();
        Assert.False(ui.TryReleaseRenderer(secondary));
        Assert.Empty(secondary.Releases);
        texture.Dispose();
        Assert.Single(secondary.Releases);
        Assert.True(ui.TryReleaseRenderer(secondary));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EvictsOnlyTheSecondaryFontAtlasAndRecreatesItOnReattachment(bool managed)
    {
        var fallback = new Renderer();
        var secondary = new Renderer();
        var fonts = new AtlasFonts();
        var builder = RmlUi.CreateBuilder().WithRenderer(fallback);
        if (managed) builder.WithFontEngine(fonts);
        using var ui = builder.Build();
        if (!managed) ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "retirement");
        const string markup = "<rml><body style='font-family:retirement;font-size:16px'>Atlas</body></rml>";
        using var main = ui.CreateContext("main-atlas", 120, 80);
        using var other = ui.CreateContext("secondary-atlas", 120, 80, secondary);
        using var mainDocument = main.LoadDocumentFromMemory(markup).Show();
        using var otherDocument = other.LoadDocumentFromMemory(markup).Show();
        main.Update().Render();
        other.Update().Render();
        int uploadsPerBackend = fallback.Uploads;
        Assert.True(uploadsPerBackend > 0);
        if (managed) Assert.Equal(2, uploadsPerBackend);
        Assert.Equal(uploadsPerBackend, secondary.Uploads);
        Assert.NotEmpty(fallback.Draws);
        Assert.NotEmpty(secondary.Draws);

        other.Dispose();
        Assert.True(ui.TryReleaseRenderer(secondary));
        Assert.Equal(uploadsPerBackend, secondary.Releases.Count);
        Assert.Empty(fallback.Releases);
        Assert.Equal(0, fonts.GlobalReleases);
        fallback.Draws.Clear();
        main.Update().Render();
        Assert.NotEmpty(fallback.Draws);
        Assert.Equal(uploadsPerBackend, fallback.Uploads);

        using var replacement = ui.CreateContext("reused-atlas", 120, 80, secondary);
        using var document = replacement.LoadDocumentFromMemory(markup).Show();
        replacement.Update().Render();
        Assert.Equal(uploadsPerBackend * 2, secondary.Uploads);
        Assert.Empty(fallback.Releases);
    }

    [Fact]
    public void AReleaseCallbackExceptionLeavesTheRetiredSlotDetached()
    {
        var fallback = new Renderer();
        var secondary = new Renderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(fallback).Build();
        using var main = ui.CreateContext("main-failure", 80, 60);
        using (var context = ui.CreateContext("secondary-failure", 80, 60, secondary))
            Assert.Equal((8, 8), new RmlTextureSource("throw.tga").GetTexture(context.GetRenderManager()).GetDimensions());
        var failure = new IOException("texture release failed");
        secondary.ReleaseFailure = failure;

        Assert.Same(failure, Assert.Throws<IOException>(() => ui.TryReleaseRenderer(secondary)));
        Assert.Single(secondary.Releases);
        Assert.Throws<ArgumentException>(() => ui.ReleaseTextures(secondary));
        Assert.Empty(fallback.Releases);
        secondary.ReleaseFailure = null;
        using var replacement = ui.CreateContext("replacement-failure", 80, 60, secondary);
        Assert.Equal((8, 8), new RmlTextureSource("throw.tga").GetTexture(replacement.GetRenderManager()).GetDimensions());
        Assert.Equal(2, secondary.Uploads);
    }

    private static readonly RmlVertex[] Triangle =
        [new(Vector2.Zero, new(255, 255, 255)), new(new(8, 0), new(255, 255, 255)), new(new(0, 8), new(255, 255, 255))];

    private sealed class DetachedImageOwner : IRmlCustomElement
    {
        public int Releases { get; private set; }
        public void OnRelease() => Releases++;
    }

    private sealed class Renderer : IRmlRenderer
    {
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures;
        public int Uploads { get; private set; }
        public List<nuint> Releases { get; } = [];
        public List<nuint> Draws { get; } = [];
        public IOException? ReleaseFailure { get; set; }
        internal RmlTexture Upload()
        {
            Uploads++;
            return new((nuint)Uploads, 8, 8);
        }
        public RmlTexture LoadTexture(string source) => Upload();
        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height) => Upload().Handle;
        public void ReleaseTexture(nuint handle)
        {
            Releases.Add(handle);
            if (ReleaseFailure is { } failure) throw failure;
        }
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (texture != 0 && !indices.IsEmpty) Draws.Add(texture);
        }
    }

    private sealed class AtlasFonts : IRmlFontEngine
    {
        private readonly RmlGlyphAtlas _atlas = new(1, 1, [255, 255, 255, 255]);
        private readonly RmlGlyphTexture _texture = new(backend => ((Renderer)backend).Upload());
        public int GlobalReleases { get; private set; }
        public void ReleaseFontResources() => GlobalReleases++;
        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) =>
            family == "retirement" ? 1u : 0u;
        public RmlFontMetrics GetMetrics(nuint face) => new(16, 12, 4, 16, 8, 2, 1, false);
        public int MeasureText(in RmlTextRun run, int previousCharacter) => run.Text.Length * 8;
        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes)
        {
            meshes.AddWithAtlas(Triangle, [0, 1, 2], _atlas);
            meshes.AddWithTexture(Triangle, [0, 1, 2], _texture);
            return run.Text.Length * 8;
        }
    }
}
