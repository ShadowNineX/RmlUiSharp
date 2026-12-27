using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ContextRendererTests
{
    private const string Image = "<rml><body><img src='red.tga' width='32' height='32'/></body></rml>";
    private const string Effects = """
        <rml><head><style>
          #effect { display: block; width: 50px; height: 40px;
                    filter: brightness(0.5); decorator: linear-gradient(to right, red, blue); }
        </style></head><body><div id="effect"/></body></rml>
        """;

    [Fact]
    public void DefaultAndOverrideRenderersKeepSeparateTextureCaches()
    {
        var fallback = new RecordingRenderer(100);
        var alternate = new RecordingRenderer(200);
        using var ui = RmlUi.CreateBuilder().WithRenderer(fallback).Build();
        using var first = ui.CreateContext("renderer-default", 100, 100);
        using var second = ui.CreateContext("renderer-override", 100, 100, alternate);
        using var firstDoc = first.LoadDocumentFromMemory(Image, "hud.rml").Show();
        using var secondDoc = second.LoadDocumentFromMemory(Image, "hud.rml").Show();
        Assert.Same(fallback, first.Renderer);
        Assert.Same(alternate, second.Renderer);
        first.Update().Render();
        second.Update().Render();
        Assert.Single(fallback.Loaded);
        Assert.Single(alternate.Loaded);
        Assert.NotEmpty(fallback.DrawnTextures);
        Assert.NotEmpty(alternate.DrawnTextures);
        Assert.All(fallback.DrawnTextures, h => Assert.Contains(h, fallback.Loaded));
        Assert.All(alternate.DrawnTextures, h => Assert.Contains(h, alternate.Loaded));

        Assert.True(ui.ReleaseTexture("red.tga", alternate));
        Assert.Equal(alternate.Loaded, alternate.Released);
        Assert.Empty(fallback.Released);
        second.Render();
        Assert.Equal(2, alternate.Loaded.Count);
        ui.ReleaseTextures(fallback);
        Assert.Single(fallback.Released);
        Assert.Single(alternate.Released);
        ui.ReleaseCompiledGeometry(alternate);
        second.Render();
        Assert.True(alternate.DrawnTextures.Count >= 3);
        first.Render();
        Assert.Equal(2, fallback.Loaded.Count);
        ui.ReleaseTextures();
        Assert.Equal(fallback.Loaded, fallback.Released);
        Assert.Equal(alternate.Loaded, alternate.Released);
    }

    [Fact]
    public void ContextsWithTheSameRendererShareItsCache()
    {
        var renderer = new RecordingRenderer(300);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var first = ui.CreateContext("renderer-shared-first", 100, 100);
        using var second = ui.CreateContext("renderer-shared-second", 100, 100, renderer);
        using var firstDoc = first.LoadDocumentFromMemory(Image, "hud.rml").Show();
        using var secondDoc = second.LoadDocumentFromMemory(Image, "hud.rml").Show();
        first.Update().Render();
        second.Update().Render();
        Assert.Same(renderer, first.Renderer);
        Assert.Same(renderer, second.Renderer);
        Assert.Single(renderer.Loaded);
        Assert.True(renderer.DrawnTextures.Count >= 2);
        Assert.True(ui.ReleaseTexture("red.tga", renderer));
        Assert.Single(renderer.Released);
        first.Render();
        second.Render();
        Assert.Equal(2, renderer.Loaded.Count);
    }

    [Fact]
    public void ContextRendererWorksWithoutSessionRendererAndRejectsUnknownBackends()
    {
        var renderer = new RecordingRenderer(400);
        var unknown = new RecordingRenderer(500);
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("renderer-context-only", 100, 100, renderer);
        using var document = context.LoadDocumentFromMemory(Image, "hud.rml").Show();
        Assert.Same(renderer, context.Renderer);
        context.Update().Render();
        Assert.Single(renderer.Loaded);
        Assert.Throws<ArgumentException>(() => ui.ReleaseTexture("red.tga", unknown));
        Assert.Throws<ArgumentException>(() => ui.ReleaseTextures(unknown));
        Assert.Throws<ArgumentException>(() => ui.ReleaseCompiledGeometry(unknown));
        Assert.Empty(renderer.Released);
        Assert.True(ui.ReleaseTexture("red.tga", renderer));
        Assert.Single(renderer.Released);
        Assert.False(ui.ReleaseTexture("missing", renderer));
    }

    [Fact]
    public void FailedDuplicateContextDoesNotRegisterItsRenderer()
    {
        var renderer = new RecordingRenderer(1000);
        var unused = new RecordingRenderer(1100);
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("renderer-duplicate", 100, 100, renderer);
        Assert.Throws<RmlException>(() => ui.CreateContext("renderer-duplicate", 100, 100, unused));
        Assert.Throws<ArgumentException>(() => ui.ReleaseTextures(unused));
        Assert.Throws<ArgumentException>(() => ui.ReleaseTexture("red.tga", unused));
        Assert.Throws<ArgumentException>(() => ui.ReleaseCompiledGeometry(unused));
    }

    [Fact]
    public void EffectsAndCleanupAreRoutedToTheOwningRenderer()
    {
        var fallback = new RecordingRenderer(600);
        var alternate = new RecordingRenderer(700);
        using (var ui = RmlUi.CreateBuilder().WithRenderer(fallback).Build())
        {
            using (var first = ui.CreateContext("effects-default", 100, 100))
            using (var second = ui.CreateContext("effects-override", 100, 100, alternate))
            using (var firstDoc = first.LoadDocumentFromMemory(Effects).Show())
            using (var secondDoc = second.LoadDocumentFromMemory(Effects).Show())
            {
                first.Update().Render();
                second.Update().Render();
                Assert.NotEmpty(fallback.Shaders);
                Assert.NotEmpty(alternate.Shaders);
                Assert.True(fallback.ShaderDraws > 0);
                Assert.True(alternate.ShaderDraws > 0);
                Assert.True(fallback.LayerPushes > 0);
                Assert.True(alternate.LayerPushes > 0);
                Assert.Equal(fallback.LayerPushes, fallback.LayerPops);
                Assert.Equal(alternate.LayerPushes, alternate.LayerPops);
            }
            ui.ReleaseRenderManagers();
        }
        Assert.Equal(fallback.Shaders.Order(), fallback.ReleasedShaders.Order());
        Assert.Equal(alternate.Shaders.Order(), alternate.ReleasedShaders.Order());
        Assert.Equal(fallback.Filters.Order(), fallback.ReleasedFilters.Order());
        Assert.Equal(alternate.Filters.Order(), alternate.ReleasedFilters.Order());
    }

    [Fact]
    public void OverrideCallbackErrorsPropagateWithoutCallingDefaultRenderer()
    {
        var fallback = new RecordingRenderer(800);
        var alternate = new RecordingRenderer(900) { FailShader = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(fallback).Build();
        using var context = ui.CreateContext("renderer-error", 100, 100, alternate);
        using var document = context.LoadDocumentFromMemory(Effects).Show();
        Assert.Same(alternate.Error, Assert.Throws<InvalidOperationException>(() => context.Update().Render()));
        Assert.Empty(fallback.Shaders);
        alternate.FailShader = false;
        Assert.Equal("6.3", ui.Version);
    }

    private sealed class RecordingRenderer(nuint firstHandle) : IRmlRenderer
    {
        private nuint _next = firstHandle;
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures |
            RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters | RmlRendererCapabilities.Shaders;
        public List<nuint> Loaded { get; } = [];
        public List<nuint> Released { get; } = [];
        public List<nuint> DrawnTextures { get; } = [];
        public List<nuint> Shaders { get; } = [];
        public List<nuint> ReleasedShaders { get; } = [];
        public List<nuint> Filters { get; } = [];
        public List<nuint> ReleasedFilters { get; } = [];
        public int ShaderDraws { get; private set; }
        public int LayerPushes { get; private set; }
        public int LayerPops { get; private set; }
        public bool FailShader { get; set; }
        public InvalidOperationException Error { get; } = new("override shader failed");
        public RmlTexture LoadTexture(string source) { var handle = ++_next; Loaded.Add(handle); return new(handle, 1, 1); }
        public void ReleaseTexture(nuint handle) => Released.Add(handle);
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (texture != 0) DrawnTextures.Add(texture);
        }
        public nuint PushLayer() { LayerPushes++; return ++_next; }
        public void PopLayer() => LayerPops++;
        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters) { }
        public nuint CompileFilter(string name, RmlFilterParameters parameters) { var handle = ++_next; Filters.Add(handle); return handle; }
        public void ReleaseFilter(nuint filter) => ReleasedFilters.Add(filter);
        public nuint CompileShader(string name, RmlShaderParameters parameters)
        {
            if (FailShader) throw Error;
            var handle = ++_next; Shaders.Add(handle); return handle;
        }
        public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture, double elapsedTime = 0) => ShaderDraws++;
        public void ReleaseShader(nuint shader) => ReleasedShaders.Add(shader);
    }
}
