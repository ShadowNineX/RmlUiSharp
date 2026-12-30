using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LegacyRendererAdapterTests
{
    private const string Markup = """
        <rml><body style="margin:0"><legacy-paint style="display:block;width:8px;height:8px;clip:none"/></body></rml>
        """;
    private static readonly int[] Indices = [0, 3, 1, 1, 3, 2];

    [Fact]
    public void RetainedMeshCompilesPerTextureAndEvictsVariantsBeforeRecyclingTheHostTexture()
    {
        var host = new Recorder();
        var renderer = new RmlLegacyRendererAdapter(host);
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

    [Fact]
    public void TextureEvictionReleasesAllDependentMeshesEvenWhenTheHostThrows()
    {
        var host = new Recorder { DeclineFirstCompile = false };
        var renderer = new RmlLegacyRendererAdapter(host);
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
    public void LiveCallbackUploadAndDrawReachStraightAlphaPixels()
    {
        var host = new PixelHost();
        var renderer = new RmlLegacyRendererAdapter(host);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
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
        public List<nuint> ImmediateTextures { get; } = [];
        public List<string> Loads { get; } = [];
        public List<string> Events { get; } = [];
        public RmlLegacyVertex[]? LastVertices { get; private set; }
        public int[]? LastIndices { get; private set; }
        public Exception? ReleaseError { get; set; }
        public bool DeclineFirstCompile { get; init; } = true;

        public nuint CompileGeometry(ReadOnlySpan<RmlLegacyVertex> vertices, ReadOnlySpan<int> indices, nuint texture)
        {
            CompileAttempts.Add(texture);
            LastVertices = vertices.ToArray();
            LastIndices = indices.ToArray();
            return DeclineFirstCompile && CompileAttempts.Count == 1 ? 0 : ++_nextGeometry;
        }

        public void DrawCompiledGeometry(nuint geometry, Vector2 translation) => CompiledDraws.Add(geometry);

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

        public void Draw(ReadOnlySpan<RmlLegacyVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
            ImmediateTextures.Add(texture);
    }

    // Samples a single axis-aligned quad with nearest texture sampling and straight-alpha source-over.
    private sealed class PixelHost : IRmlLegacyRenderer
    {
        public RmlRendererCapabilities Capabilities =>
            RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform;
        public byte[]? Pixels { get; private set; }
        public RmlColor[,] Result { get; } = new RmlColor[8, 4];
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
