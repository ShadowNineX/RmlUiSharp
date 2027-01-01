using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LegacyRendererAdapterTests
{
    private const string Markup = """
        <rml><body style="margin:0"><legacy-paint style="display:block;width:8px;height:8px;clip:none"/></body></rml>
        """;
    private static readonly int[] Indices = [0, 3, 1, 1, 3, 2];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedMeshCompilesPerTextureAndEvictsVariantsBeforeRecyclingTheHostTexture(bool native)
    {
        var host = new Recorder();
        var owner = new RmlLegacyRendererAdapter(host);
        var renderer = native ? owner.GetAdaptedInterface(compileGeometry: true) : owner;
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("legacy-cache", 8, 8);
        var manager = context.GetRenderManager();
        var a = manager.GetTexture(new("?first"));
        var b = manager.GetTexture(new("?second"));
        var vertices = Quad(new(64, 32, 16, 128));
        vertices[1] = vertices[1] with { Color = default };
        vertices[2] = vertices[2] with { Color = new(7, 9, 11) };
        using var geometry = manager.MakeGeometry(new(vertices, Indices));
        ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw =>
        {
            Assert.True(draw.DrawWithFileTexture(a, geometry));
            Assert.True(draw.DrawWithFileTexture(b, geometry));
            draw.Draw(geometry);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render().Render();

        Assert.Equal([7u, 8u, 0u, 7u], host.CompileAttempts);
        Assert.Equal([7u], host.ImmediateTextures);
        Assert.Equal([11u, 12u, 13u, 11u, 12u], host.CompiledDraws);
        var converted = Assert.IsType<RmlLegacyVertex[]>(host.LastVertices);
        Assert.Equal(new RmlColor(127, 63, 31, 128), converted[0].Color);
        Assert.Equal(new RmlColor(255, 255, 255, 0), converted[1].Color);
        Assert.Equal(new RmlColor(7, 9, 11), converted[2].Color);
        Assert.Equal(vertices.Select(vertex => vertex.TexCoord), converted.Select(vertex => vertex.TexCoord));
        Assert.Equal(Indices, host.LastIndices);

        Assert.True(ui.ReleaseTexture("?first", renderer));
        Assert.Equal(["geometry:13", "texture:7"], host.Events);
        context.Render();
        Assert.Equal([7u, 8u, 0u, 7u, 7u], host.CompileAttempts);
        Assert.Equal([14u, 11u, 12u], host.CompiledDraws.TakeLast(3));
        Assert.Equal(["?first", "?second", "?first"], host.Loads);

        var error = new InvalidOperationException("Host geometry release failed.");
        host.ReleaseError = error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => geometry.Dispose()));
        geometry.Dispose();
        Assert.Equal(new[] { "geometry:11", "geometry:12", "geometry:14" }, host.Events.Skip(2).Order());
        ui.ReleaseTextures(renderer);
        Assert.Equal(new[] { "texture:7", "texture:8" }, host.Events.TakeLast(2).Order());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextureEvictionReleasesAllDependentMeshesEvenWhenTheHostThrows(bool native)
    {
        var host = new Recorder { DeclineFirstCompile = false };
        var owner = new RmlLegacyRendererAdapter(host);
        var renderer = native ? owner.GetAdaptedInterface(compileGeometry: true) : owner;
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("legacy-texture-eviction", 8, 8);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
                <img src="?first" style="display:block;width:4px;height:4px"/>
                <img src="?first" style="display:block;width:4px;height:4px"/>
            </body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal([7u, 7u], host.CompileAttempts);
        Assert.Equal([11u, 12u], host.CompiledDraws);

        var error = new InvalidOperationException("The first dependent geometry could not be released.");
        host.ReleaseError = error;
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => ui.ReleaseTexture("?first", renderer)));
        Assert.Equal(["geometry:11", "geometry:12"], host.Events.Take(2).Order());
        Assert.Equal("texture:7", host.Events[2]);

        context.Render();
        Assert.Equal([7u, 7u, 7u, 7u], host.CompileAttempts);
        Assert.Equal([11u, 12u, 13u, 14u], host.CompiledDraws);
        Assert.Equal(["?first", "?first"], host.Loads);
    }

    [Fact]
    public void NativeCompiledBackendReleasesEachAcquisitionEvenWithIdenticalHostHandles()
    {
        var host = new Recorder { DeclineFirstCompile = false, SharedGeometry = 42 };
        var owner = new RmlLegacyRendererAdapter(host);
        var backend = owner.GetAdaptedInterface(compileGeometry: true);
        Assert.Same(owner.GetAdaptedInterface(), owner.GetAdaptedInterface(false));
        Assert.NotSame(owner.GetAdaptedInterface(), backend);
        Assert.Same(backend, owner.GetAdaptedInterface(true));
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-compiled", 8, 8, backend);
        using var shared = ui.CreateContext("native-compiled-shared", 8, 8, owner.GetAdaptedInterface(true));
        using var immediate = ui.CreateContext("native-immediate", 8, 8, owner.GetAdaptedInterface());
        using var managed = ui.CreateContext("managed-compiled", 8, 8, owner);
        var manager = context.GetRenderManager();
        Assert.Same(backend, manager.Renderer);
        Assert.True(manager.SharesResourcesWith(shared.GetRenderManager()));
        Assert.False(manager.SharesResourcesWith(immediate.GetRenderManager()));
        Assert.False(manager.SharesResourcesWith(managed.GetRenderManager()));

        using var geometry = manager.MakeGeometry(new(Quad(new(64, 32, 16, 128)), Indices));
        using var first = manager.MakeCallbackTexture(renderer =>
        {
            Assert.Same(backend, renderer);
            return owner.LoadTexture("?first");
        });
        using var second = manager.MakeCallbackTexture(_ => owner.LoadTexture("?first"));
        bool drawFirst = true;
        ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw =>
        {
            if (drawFirst) Assert.True(draw.DrawAt(geometry, new(1, 2), texture: first));
            Assert.True(draw.DrawAt(geometry, new(3, 4), texture: second));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render().Render();
        Assert.Equal([7u, 7u], host.CompileAttempts);
        Assert.Equal([42u, 42u, 42u, 42u], host.CompiledDraws);
        Assert.Equal([new Vector2(1, 2), new(3, 4), new(1, 2), new(3, 4)], host.Translations);
        Assert.Empty(host.ImmediateTextures);

        drawFirst = false;
        first.Dispose();
        Assert.Equal(["geometry:42", "texture:7"], host.Events);
        context.Render();
        Assert.Equal([7u, 7u], host.CompileAttempts);
        ui.ReleaseCompiledGeometry(backend);
        Assert.Equal(["geometry:42", "texture:7", "geometry:42"], host.Events);
        context.Render();
        Assert.Equal([7u, 7u, 7u], host.CompileAttempts);
        Assert.Equal(["?first", "?first"], host.Loads);
        geometry.Dispose();
        second.Dispose();
        Assert.Equal(["geometry:42", "texture:7", "geometry:42", "geometry:42", "texture:7"], host.Events);
    }

    [Fact]
    public void NativeCompileExceptionSkipsFallbackAndCompiledDrawFailureKeepsTheAcquisition()
    {
        var compileError = new InvalidOperationException("Failed native compilation.");
        var drawError = new InvalidOperationException("Failed native compiled draw.");
        var host = new Recorder { DeclineFirstCompile = false, CompileError = compileError, CompiledDrawError = drawError };
        var backend = new RmlLegacyRendererAdapter(host).GetAdaptedInterface(compileGeometry: true);
        using var ui = RmlUi.CreateBuilder().WithRenderer(backend).Build();
        using var context = ui.CreateContext("native-compiled-failure", 8, 8);
        using var geometry = context.GetRenderManager().MakeGeometry(new(Quad(new(255, 255, 255)), Indices));
        ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw => draw.Draw(geometry)));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(compileError, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Empty(host.ImmediateTextures);
        Assert.Empty(host.CompiledDraws);
        Assert.Empty(host.Events);
        Assert.Same(drawError, Assert.Throws<InvalidOperationException>(() => context.Render()));
        context.Render();
        Assert.Equal([0u, 0u], host.CompileAttempts);
        Assert.Equal([11u, 11u], host.CompiledDraws);
        Assert.Empty(host.ImmediateTextures);
        geometry.Dispose();
        Assert.Equal(["geometry:11"], host.Events);
    }

    [Fact]
    public void NativeAdaptedInterfaceSharesItsManagerAndConvertsRetainedDrawsExactlyOnce()
    {
        var host = new Recorder { DeclineFirstCompile = false };
        var owner = new RmlLegacyRendererAdapter(host);
        var backend = owner.GetAdaptedInterface();
        Assert.Same(backend, owner.GetAdaptedInterface());
        using (var ui = RmlUi.CreateBuilder().WithRenderer(backend).Build())
        {
            using var context = ui.CreateContext("legacy-native", 8, 8);
            using var shared = ui.CreateContext("legacy-shared", 8, 8, owner.GetAdaptedInterface());
            using var other = ui.CreateContext("legacy-other", 8, 8, owner);
            var manager = context.GetRenderManager();
            Assert.Same(backend, manager.Renderer);
            Assert.True(manager.SharesResourcesWith(shared.GetRenderManager()));
            Assert.False(manager.SharesResourcesWith(other.GetRenderManager()));

            var vertices = Quad(new(64, 32, 16, 128));
            vertices[1] = vertices[1] with { Color = default };
            using var geometry = manager.MakeGeometry(new(vertices, Indices));
            var image = manager.GetTexture(new("?first"));
            ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw =>
                Assert.True(draw.DrawWithFileTexture(image, geometry))));
            using var document = context.LoadDocumentFromMemory(Markup).Show();
            context.Update().Render().Render();

            var converted = Assert.IsType<RmlLegacyVertex[]>(host.LastVertices);
            Assert.Equal(new RmlColor(127, 63, 31, 128), converted[0].Color);
            Assert.Equal(new RmlColor(255, 255, 255, 0), converted[1].Color);
            Assert.Equal(vertices.Select(v => v.TexCoord), converted.Select(v => v.TexCoord));
            Assert.Equal(Indices, host.LastIndices);
            Assert.True(ui.ReleaseTexture("?first", backend));
            Assert.Equal(["texture:7"], host.Events);
            context.Render();
            Assert.Equal([7u, 7u, 7u], host.ImmediateTextures);
            Assert.Equal(["?first", "?first"], host.Loads);
            Assert.Empty(host.CompileAttempts);
        }
        Assert.Equal(["texture:7", "texture:7"], host.Events);
    }

    [Fact]
    public void NativeAdaptedContextPropagatesDrawFailureAndReleasesFactoryTexture()
    {
        var failure = new InvalidOperationException("Failed immediate draw");
        var host = new Recorder { DrawError = failure };
        var owner = new RmlLegacyRendererAdapter(host);
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-legacy-context", 8, 8, owner.GetAdaptedInterface());
        using var texture = context.GetRenderManager().MakeCallbackTexture(backend =>
        {
            Assert.Same(owner.GetAdaptedInterface(), backend);
            return owner.LoadTexture("?second");
        });
        ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw =>
            draw.DrawWithTexture(texture, Quad(new(255, 255, 255)), Indices)));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        context.Render();
        Assert.Equal([8u, 8u], host.ImmediateTextures);
        Assert.Empty(host.CompileAttempts);
        texture.Dispose();
        Assert.Equal(["texture:8"], host.Events);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LiveCallbackUploadAndDrawReachStraightAlphaPixels(bool native)
    {
        var host = new PixelHost();
        var renderer = new RmlLegacyRendererAdapter(host);
        using var ui = RmlUi.CreateBuilder().WithRenderer(native ? renderer.GetAdaptedInterface() : renderer).Build();
        using var context = ui.CreateContext("legacy-pixels", 8, 8);
        using var texture = context.GetRenderManager().MakeCallbackTexture([64, 0, 0, 128, 0, 0, 0, 0], 2, 1);
        ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw =>
        {
            draw.SetScissor(new(3, 0, 2, 4));
            draw.SetTransform(Matrix4x4.CreateTranslation(2, 0, 0));
            Assert.True(draw.DrawWithTexture(texture, Quad(new(255, 255, 255)), Indices));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        Assert.Equal(new byte[] { 127, 0, 0, 128, 255, 255, 255, 0 }, host.Pixels);
        Assert.Equal(new RmlColor(64, 0, 127), host.Result[3, 1]);
        Assert.Equal(new RmlColor(0, 0, 255), host.Result[4, 1]);
        Assert.Equal(new RmlColor(0, 0, 255), host.Result[2, 1]);
        Assert.Null(host.Scissor);
        Assert.Equal(Matrix4x4.Identity, host.Transform);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LiveMaskDrawUsesTranslatedAllVertexBoundsAndKeepsThemForInverse(bool native)
    {
        var host = new PixelHost();
        var renderer = new RmlLegacyRendererAdapter(host);
        var backend = native ? renderer.GetAdaptedInterface() : renderer;
        using var ui = RmlUi.CreateBuilder().WithRenderer(backend).Build();
        using var context = ui.CreateContext("legacy-mask-pixels", 8, 8);
        using var texture = context.GetRenderManager().MakeCallbackTexture([64, 0, 0, 128, 64, 0, 0, 128], 2, 1);
        var mask = Quad(new(255, 255, 255));
        mask[1] = mask[1] with { Position = new(1, 0) };
        mask[2] = mask[2] with { Position = new(0, 1) };
        mask[3] = mask[3] with { Position = new(3.75f, 3.75f) };
        var quad = Quad(new(255, 255, 255));
        ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw =>
        {
            draw.ApplyClipMask(RmlClipMaskOperation.Set, mask.AsSpan(0, 3), [0, 1, 2]);
            Assert.True(draw.DrawWithTexture(texture, quad, Indices));
            draw.ApplyClipMask(RmlClipMaskOperation.Intersect, mask, [0, 1, 2], new(2, 1));
            Assert.True(draw.DrawWithTexture(texture, quad, Indices));
            draw.ApplyClipMask(RmlClipMaskOperation.SetInverse, quad, Indices);
            Assert.True(draw.DrawWithTexture(texture, quad, Indices));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        Assert.False(backend.Capabilities.HasFlag(RmlRendererCapabilities.ClipMask));
        Assert.Equal([new RmlClip(0, 0, 1, 1), new RmlClip(2, 1, 3, 3), new RmlClip(2, 1, 3, 3)], host.DrawScissors);
        Assert.Equal(new RmlColor(64, 0, 127), host.Result[3, 2]);
        Assert.Equal(new RmlColor(0, 0, 255), host.Result[1, 2]);
        Assert.Equal(new RmlColor(0, 0, 255), host.Result[3, 0]);
        Assert.Null(host.Scissor);
    }

    [Fact]
    public void NativeAdaptedMaskSaturatesCoordinatesAndWideSpans()
    {
        var host = new Recorder();
        var backend = new RmlLegacyRendererAdapter(host).GetAdaptedInterface();
        using var ui = RmlUi.CreateBuilder().WithRenderer(backend).Build();
        using var context = ui.CreateContext("native-legacy-mask", 8, 8);
        RmlVertex[] mask =
        [
            new(new(-3e9f, -1.5e9f), default), new(new(3e9f, -1.5e9f), default),
            new(new(3e9f, 1.5e9f), default), new(new(-3e9f, 1.5e9f), default)
        ];
        var quad = Quad(new(255, 255, 255));
        ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw =>
        {
            draw.ApplyClipMask(RmlClipMaskOperation.Set, mask, Indices);
            draw.Draw(quad, Indices);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        Assert.Equal(new RmlClip(int.MinValue, -1_500_000_000, int.MaxValue, int.MaxValue),
            Assert.Single(host.DrawScissors));
        Assert.Null(host.Scissor);
    }

    [Fact]
    public void DirectLegacyMaskClosesTheScissorWhenAnyVertexIsNonfinite()
    {
        var host = new Recorder();
        var renderer = new RmlLegacyRendererAdapter(host);
        renderer.SetScissor(new(0, 0, 8, 8));
        renderer.EnableClipMask(true);
        var mask = Quad(new(255, 255, 255));
        mask[1] = mask[1] with { Position = new(float.NaN, 0) };

        renderer.RenderToClipMask(RmlClipMaskOperation.Set, mask, Indices, Vector2.One);

        Assert.Equal(default(RmlClip), host.Scissor);
    }

    [Fact]
    public void NormalBoundsUpdatesDoNotToggleScissoringAfterMaskDisable()
    {
        var host = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(new RmlLegacyRendererAdapter(host)).Build();
        using var context = ui.CreateContext("legacy-scissor-state", 8, 8);
        var quad = Quad(new(255, 255, 255));
        ui.RegisterElementInstancer("legacy-paint", _ => new Painter(draw =>
        {
            draw.SetScissor(new(0, 0, 3, 3));
            draw.Draw(quad, Indices);
            draw.ApplyClipMask(RmlClipMaskOperation.Set, quad, Indices, new(1, 1));
            draw.Draw(quad, Indices);
            draw.SetScissor(new(0, 0, 2, 2));
            draw.Draw(quad, Indices);

            draw.DisableClipMask();
            draw.SetScissor(new(0, 0, 6, 6));
            draw.Draw(quad, Indices);
            draw.SetScissor(null);
            draw.SetScissor(new(0, 0, 7, 7));
            draw.Draw(quad, Indices);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        Assert.Equal([new RmlClip(0, 0, 3, 3), new RmlClip(1, 1, 4, 4), new RmlClip(0, 0, 2, 2),
            null, new RmlClip(0, 0, 7, 7)], host.DrawScissors);
        Assert.Null(host.Scissor);
    }

    [Fact]
    public void TextureProxiesAreDistinctAcrossAdaptersAndAfterHostHandleReuse()
    {
        var firstHost = new Recorder();
        var first = new RmlLegacyRendererAdapter(firstHost);
        var second = new RmlLegacyRendererAdapter(new Recorder());
        var before = first.LoadTexture("?first");
        var foreign = second.LoadTexture("?first");
        first.ReleaseTexture(before.Handle);
        var replacement = first.LoadTexture("?first");
        try
        {
            Assert.NotEqual(before.Handle, replacement.Handle);
            Assert.NotEqual(foreign.Handle, replacement.Handle);
            Assert.Throws<ArgumentException>(() => first.Draw([], [], default, before.Handle));
            Assert.Throws<ArgumentException>(() => first.Draw([], [], default, foreign.Handle));
        }
        finally
        {
            first.ReleaseTexture(replacement.Handle);
            second.ReleaseTexture(foreign.Handle);
        }
        Assert.Equal(["texture:7", "texture:7"], firstHost.Events);
    }

    private static RmlVertex[] Quad(RmlColor color) =>
    [
        new(new(0, 0), color, new(0, 0)), new(new(4, 0), color, new(1, 0)),
        new(new(4, 4), color, new(1, 1)), new(new(0, 4), color, new(0, 1))
    ];

    private delegate void Paint(RmlElementRenderContext draw);

    private sealed class Painter(Paint paint) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => paint(context);
    }

    private sealed class Recorder : IRmlLegacyRenderer
    {
        private nuint _nextGeometry = 10;
        public List<nuint> CompileAttempts { get; } = [];
        public List<nuint> CompiledDraws { get; } = [];
        public List<Vector2> Translations { get; } = [];
        public List<nuint> ImmediateTextures { get; } = [];
        public List<RmlClip?> DrawScissors { get; } = [];
        public List<string> Loads { get; } = [];
        public List<string> Events { get; } = [];
        public RmlLegacyVertex[]? LastVertices { get; private set; }
        public int[]? LastIndices { get; private set; }
        public Exception? ReleaseError { get; set; }
        public Exception? DrawError { get; set; }
        public Exception? CompileError { get; set; }
        public Exception? CompiledDrawError { get; set; }
        public nuint? SharedGeometry { get; init; }
        public bool DeclineFirstCompile { get; init; } = true;
        public RmlClip? Scissor { get; private set; }

        public nuint CompileGeometry(ReadOnlySpan<RmlLegacyVertex> vertices, ReadOnlySpan<int> indices, nuint texture)
        {
            CompileAttempts.Add(texture);
            LastVertices = vertices.ToArray();
            LastIndices = indices.ToArray();
            if (CompileError is { } error)
            {
                CompileError = null;
                throw error;
            }
            return DeclineFirstCompile && CompileAttempts.Count == 1 ? 0 : SharedGeometry ?? ++_nextGeometry;
        }

        public void DrawCompiledGeometry(nuint geometry, Vector2 translation)
        {
            CompiledDraws.Add(geometry);
            Translations.Add(translation);
            DrawScissors.Add(Scissor);
            if (CompiledDrawError is { } error)
            {
                CompiledDrawError = null;
                throw error;
            }
        }

        public void ReleaseCompiledGeometry(nuint geometry)
        {
            Events.Add($"geometry:{geometry}");
            if (ReleaseError is { } error)
            {
                ReleaseError = null;
                throw error;
            }
        }

        public RmlTexture LoadTexture(string source)
        {
            Loads.Add(source);
            return new(source == "?first" ? 7u : 8u, 1, 1);
        }

        public void ReleaseTexture(nuint texture) => Events.Add($"texture:{texture}");

        public void SetScissor(RmlClip? region) => Scissor = region;

        public void Draw(ReadOnlySpan<RmlLegacyVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            ImmediateTextures.Add(texture);
            DrawScissors.Add(Scissor);
            LastVertices = vertices.ToArray();
            LastIndices = indices.ToArray();
            if (DrawError is { } error)
            {
                DrawError = null;
                throw error;
            }
        }
    }

    // Samples a single axis-aligned quad with nearest texture sampling and straight-alpha source-over.
    private sealed class PixelHost : IRmlLegacyRenderer
    {
        public RmlRendererCapabilities Capabilities =>
            RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform;
        public byte[]? Pixels { get; private set; }
        public RmlColor[,] Result { get; } = new RmlColor[8, 4];
        public List<RmlClip?> DrawScissors { get; } = [];
        public RmlClip? Scissor { get; private set; }
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Assert.Equal((2, 1), (width, height));
            Pixels = pixels.ToArray();
            return 9;
        }

        public void SetScissor(RmlClip? region) => Scissor = region;
        public void SetTransform(Matrix4x4 transform) => Transform = transform;

        public void Draw(ReadOnlySpan<RmlLegacyVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            Assert.Equal(9u, texture);
            Assert.Equal(4, vertices.Length);
            var start = Vector2.Transform(vertices[0].Position + translation, Transform);
            var end = Vector2.Transform(vertices[2].Position + translation, Transform);
            var clip = Assert.IsType<RmlClip>(Scissor);
            DrawScissors.Add(clip);
            var pixels = Assert.IsType<byte[]>(Pixels);
            for (int x = 0; x < Result.GetLength(0); x++)
            for (int y = 0; y < Result.GetLength(1); y++)
            {
                var background = new RmlColor(0, 0, 255);
                Result[x, y] = background;
                if (x + .5f < start.X || x + .5f >= end.X || y + .5f < start.Y || y + .5f >= end.Y ||
                    x < clip.X || x >= clip.X + clip.Width || y < clip.Y || y >= clip.Y + clip.Height)
                    continue;
                int texel = (int)(2 * (x + .5f - start.X) / (end.X - start.X)) * 4;
                int alpha = pixels[texel + 3];
                byte Blend(int channel, byte destination) =>
                    (byte)((pixels[texel + channel] * alpha + destination * (255 - alpha) + 127) / 255);
                Result[x, y] = new(Blend(0, background.Red), Blend(1, background.Green), Blend(2, background.Blue));
            }
        }
    }
}
