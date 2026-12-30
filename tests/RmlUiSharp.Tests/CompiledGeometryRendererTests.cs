using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CompiledGeometryRendererTests
{
    private const string Solid = "<rml><body style='margin:0;width:16px;height:12px;background-color:red'/></rml>";
    private const string Textured = """
        <rml><body style='margin:0'><img src='sprite.tga'
            style='position:absolute;left:6px;top:7px;width:8px;height:8px'/></body></rml>
        """;

    [Fact]
    public void ReusesHandlesAndReleasesOnlyTheSelectedRendererCache()
    {
        var renderer = new Recorder();
        var other = new Recorder();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            using var first = ui.CreateContext("compiled-first", 32, 32);
            using var second = ui.CreateContext("compiled-second", 32, 32, other);
            using var firstDoc = first.LoadDocumentFromMemory(Solid).Show();
            using var secondDoc = second.LoadDocumentFromMemory(Solid).Show();
            first.Update().Render().Render();
            second.Update().Render();

            var handle = Assert.Single(renderer.Handles);
            Assert.Equal(new[] { handle, handle }, renderer.Rendered);
            Assert.Equal(handle, Assert.Single(other.Handles));
            Assert.Empty(renderer.Draws);

            ui.ReleaseCompiledGeometry(renderer);
            Assert.Equal(handle, Assert.Single(renderer.Released));
            Assert.Empty(other.Released);
            first.Render();
            second.Render();
            Assert.Equal(2, renderer.Handles.Count);
            Assert.NotEqual(handle, renderer.Rendered[^1]);
            Assert.Equal(new[] { handle, handle }, other.Rendered);
        }

        Assert.Equal(renderer.Handles, renderer.Released);
        Assert.Equal(other.Handles, other.Released);
    }

    [Fact]
    public void ReleasingAllCompiledGeometryRebuildsBothManagersWithoutEvictingFileTextures()
    {
        var renderer = new Recorder();
        var other = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var first = ui.CreateContext("geometry-global-first", 32, 32);
        using var second = ui.CreateContext("geometry-global-second", 32, 32, other);
        using var firstDocument = first.LoadDocumentFromMemory(Textured).Show();
        using var secondDocument = second.LoadDocumentFromMemory(Textured).Show();
        first.Update().Render();
        second.Update().Render();

        nuint firstHandle = Assert.Single(renderer.Rendered);
        nuint secondHandle = Assert.Single(other.Rendered);
        Assert.Same(ui, ui.ReleaseCompiledGeometry());
        Assert.Equal(firstHandle, Assert.Single(renderer.Released));
        Assert.Equal(secondHandle, Assert.Single(other.Released));
        Assert.Equal(1, renderer.CompileCalls);
        Assert.Equal(1, other.CompileCalls);

        first.Render();
        second.Render();
        foreach (var backend in new[] { renderer, other })
        {
            Assert.Equal(2, backend.CompileCalls);
            Assert.Equal(backend.Handles, backend.Rendered);
            Assert.NotEqual(backend.Rendered[0], backend.Rendered[1]);
            Assert.Equal(1, backend.TextureLoads);
            Assert.Empty(backend.ReleasedTextures);
            Assert.All(backend.DrawArguments, argument => Assert.Equal((nuint)987, argument.Texture));
        }
    }

    [Fact]
    public void DecliningAGeometryPreservesDrawAndDoesNotReleaseAZeroHandle()
    {
        var renderer = new Recorder { Decline = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("compiled-fallback", 32, 32);
        using var doc = context.LoadDocumentFromMemory(Solid).Show();

        context.Update().Render().Render();
        Assert.Equal(1, renderer.CompileCalls);
        Assert.Equal(2, renderer.Draws.Count);
        Assert.Empty(renderer.Rendered);
        ui.ReleaseCompiledGeometry();
        Assert.Empty(renderer.Released);
        context.Render();
        Assert.Equal(2, renderer.CompileCalls);
        Assert.Equal(3, renderer.Draws.Count);
    }

    [Fact]
    public void RetriesCompilationAfterACallbackException()
    {
        var renderer = new Recorder { FailCompile = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("compiled-retry", 32, 32);
        using var doc = context.LoadDocumentFromMemory(Solid).Show();
        context.Update();

        Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Equal(1, renderer.CompileCalls);
        Assert.Empty(renderer.Draws);
        Assert.Empty(renderer.Rendered);
        renderer.FailCompile = false;
        context.Render();
        Assert.Equal(2, renderer.CompileCalls);
        Assert.Equal(Assert.Single(renderer.Handles), Assert.Single(renderer.Rendered));
    }

    [Fact]
    public void RenderAndReleaseExceptionsRetainNormalCacheTransitions()
    {
        var renderer = new Recorder { FailRender = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("compiled-failure", 32, 32);
        using var doc = context.LoadDocumentFromMemory(Solid).Show();
        context.Update();

        Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        var old = Assert.Single(renderer.Handles);
        renderer.FailRender = false;
        context.Render();
        Assert.Equal(old, Assert.Single(renderer.Rendered));
        renderer.FailRelease = true;
        Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => ui.ReleaseCompiledGeometry()));
        renderer.FailRelease = false;
        context.Render();
        Assert.Equal(old, Assert.Single(renderer.Released));
        Assert.Equal(2, renderer.Handles.Count);
        Assert.NotEqual(old, renderer.Rendered[^1]);
    }

    [Fact]
    public void ShaderAndClipMaskDrawsStillReceiveTheirMeshSpans()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("compiled-effects", 64, 64);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            #clip { display: block; width:20px; height:20px; border-radius:10px; overflow:hidden; }
            #gradient { display:block; width:32px; height:32px; decorator:linear-gradient(to right,red,blue); }
            </style></head><body><div id="clip"><div id="gradient"/></div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.NotEmpty(renderer.Handles);
        Assert.True(renderer.MaskDraws > 0);
        Assert.True(renderer.ShaderDraws > 0);
        Assert.Empty(renderer.Draws);
    }

    [Fact]
    public void CompiledDrawReceivesTheTextureAndTranslation()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("compiled-texture", 32, 32);
        using var doc = context.LoadDocumentFromMemory(Textured).Show();
        context.Update().Render();

        Assert.Single(renderer.Handles);
        Assert.Single(renderer.Rendered);
        Assert.Equal((new Vector2(6, 7), (nuint)987), Assert.Single(renderer.DrawArguments));
        Assert.Empty(renderer.Draws);
    }

    private sealed class Recorder : IRmlCompiledGeometryRenderer
    {
        public readonly InvalidOperationException Error = new("Renderer callback failed.");
        public bool Decline { get; set; }
        public bool FailCompile { get; set; }
        public bool FailRender { get; set; }
        public bool FailRelease { get; set; }
        public int CompileCalls { get; private set; }
        public int TextureLoads { get; private set; }
        public int MaskDraws { get; private set; }
        public int ShaderDraws { get; private set; }
        public List<nuint> Handles { get; } = [];
        public List<nuint> Rendered { get; } = [];
        public List<(Vector2 Translation, nuint Texture)> DrawArguments { get; } = [];
        public List<nuint> Released { get; } = [];
        public List<nuint> ReleasedTextures { get; } = [];
        public List<int> Draws { get; } = [];

        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            CheckMesh(vertices, indices);
            CompileCalls++;
            if (FailCompile) throw Error;
            if (Decline) return 0;
            var handle = (nuint)(Handles.Count + 1);
            Handles.Add(handle);
            return handle;
        }

        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
        {
            if (FailRender) throw Error;
            Assert.Contains(geometry, Handles);
            Assert.DoesNotContain(geometry, Released);
            Rendered.Add(geometry);
            DrawArguments.Add((translation, texture));
        }

        public RmlTexture LoadTexture(string source)
        {
            TextureLoads++;
            return new(987, 8, 8);
        }

        public void ReleaseTexture(nuint texture) => ReleasedTextures.Add(texture);

        public void ReleaseGeometry(nuint geometry)
        {
            Assert.Contains(geometry, Handles);
            Assert.DoesNotContain(geometry, Released);
            Released.Add(geometry);
            if (FailRelease) throw Error;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            CheckMesh(vertices, indices);
            Draws.Add(indices.Length);
        }

        public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices,
            ReadOnlySpan<int> indices, Vector2 translation)
        {
            CheckMesh(vertices, indices);
            MaskDraws++;
        }

        public nuint CompileShader(string name, RmlShaderParameters parameters) => 1;

        public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
            Vector2 translation, nuint texture, double elapsedTime = 0)
        {
            CheckMesh(vertices, indices);
            ShaderDraws++;
        }

        private static void CheckMesh(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            Assert.False(vertices.IsEmpty);
            Assert.False(indices.IsEmpty);
            foreach (int index in indices) Assert.InRange(index, 0, vertices.Length - 1);
        }
    }
}
