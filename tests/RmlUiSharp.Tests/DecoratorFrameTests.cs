using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DecoratorFrameTests
{
    private static readonly RmlDecoratorProperty[] Schema = [new("tint", "red", "color")];
    private static readonly RmlClip Clip = new(2, 3, 20, 20);
    private static readonly RmlColor Red = new(255, 0, 0);
    private static readonly RmlColor Blue = new(0, 0, 255);

    [Fact]
    public void FrameCallbackReusesCachedGeometryAndRestoresStateBeforeDefaultReplay()
    {
        var renderer = new Recorder();
        var clock = new Clock { Time = 1.5 };
        var framed = new Quad(Red);
        var ordinary = new Quad(Blue);
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(clock).Build())
        {
            using var context = ui.CreateContext("canvas", 40, 30);
            var times = new List<double>();
            ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => framed.WithRenderCallback(draw =>
            {
                Assert.Equal(RmlBoxArea.Content, draw.Area);
                Assert.Equal(new Vector2(10, 8), draw.Size);
                Assert.Equal(1, draw.MeshCount);
                Assert.Equal(Matrix4x4.Identity, draw.Transform);
                Assert.Throws<InvalidOperationException>(() => context.Update());
                times.Add(draw.ElapsedTime);
                draw.SetTransform(Matrix4x4.CreateTranslation(times.Count, 4, 0)).IntersectScissor(Clip)
                    .DrawRetainedMesh(0, new(1.4f, 2.4f));
            }));
            ui.RegisterDecoratorInstancer("ordinary-quad", Schema, _ => ordinary);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                body { margin: 0; }
                #frame { position: absolute; left: 4px; top: 5px; width: 10px; height: 8px;
                         decorator: ordinary-quad(blue) content-box, frame-quad(red) content-box; }
                </style></head><body><div id="frame"/></body></rml>
                """).Show();

            context.Update().Render();
            int generations = framed.Generates;
            clock.Time = 2.75;
            context.Render();

            Assert.Equal(new[] { 1.5, 2.75 }, times);
            Assert.Equal(generations, framed.Generates);
            Assert.Equal(2, renderer.Compiles);
            var rendered = renderer.Draws.Where(call => call.Color == Red).ToArray();
            Assert.Equal(2, rendered.Length);
            Assert.Equal(rendered[0].Handle, rendered[1].Handle);
            Assert.All(rendered, call =>
            {
                Assert.Equal(new Vector2(5, 7), call.Translation);
                Assert.Equal(Clip, call.Scissor);
            });
            Assert.Equal(Matrix4x4.CreateTranslation(1, 4, 0), rendered[0].Transform);
            Assert.Equal(Matrix4x4.CreateTranslation(2, 4, 0), rendered[1].Transform);
            var replayed = renderer.Draws.Where(call => call.Color == Blue).ToArray();
            Assert.Equal(2, replayed.Length);
            Assert.All(replayed, call =>
            {
                Assert.Equal(new Vector2(4, 5), call.Translation);
                Assert.Equal(Matrix4x4.Identity, call.Transform);
                Assert.Null(call.Scissor);
            });
        }
        Assert.Equal(1, framed.Releases);
        Assert.Equal(1, ordinary.Releases);
        Assert.Equal(2, renderer.Releases);
    }

    [Fact]
    public void FailedResourceAwareFrameRestoresDrawingStateAndCanReuseTheSavedMeshes()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        var quad = new Quad(Red);
        var error = new InvalidOperationException("The decorator frame could not draw.");
        bool fail = true;
        ui.RegisterDecoratorInstancerWithResources("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            draw.SetTransform(Matrix4x4.CreateScale(2)).IntersectScissor(Clip);
            if (fail) throw error;
            draw.DrawRetainedGeometry();
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #frame { width: 10px; height: 8px; decorator: frame-quad(red) content-box; }
            </style></head><body><div id="frame"/></body></rml>
            """).Show();

        context.Update();
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Empty(renderer.Draws);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
        int generations = quad.Generates;

        fail = false;
        context.Render();
        Assert.Equal(generations, quad.Generates);
        Assert.Equal(Clip, Assert.Single(renderer.Draws).Scissor);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
    }

    [Fact]
    public void RetainedDecoratorMeshBorrowsAFileTextureWithoutChangingItsDefaultReplay()
    {
        var renderer = new Recorder();
        var otherRenderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(new Paths()).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var other = ui.CreateContext("other", 40, 30, otherRenderer);
        const string selectedPath = "theme/definition.rcss/atlas.tga";
        var declaration = new RmlTextureSource("atlas.tga", "theme/definition.rcss");
        var selected = context.GetRenderManager().GetTexture(declaration);
        var missing = context.GetRenderManager().GetTexture(new("?missing"));
        var texture = other.GetRenderManager().GetTexture(declaration);
        var quad = new Quad(Red, "?original");
        ui.RegisterDecoratorInstancer("frame-quad", Schema, _ => quad.WithRenderCallback(draw =>
        {
            Assert.Equal(ReferenceEquals(texture, selected), draw.DrawRetainedMeshWithFileTexture(0, texture, new(1.4f, 2.4f)));
            draw.DrawRetainedMesh(0);
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #frame { position: absolute; left: 4px; top: 5px; width: 10px; height: 8px;
                     decorator: frame-quad(red) content-box; }
            </style></head><body><div id="frame"/></body></rml>
            """, "drawing/page.rml").Show();

        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Empty(renderer.Draws);
        Assert.Empty(otherRenderer.Loads);
        Assert.Equal("?original", Assert.Single(renderer.Loads));

        texture = missing;
        context.Render();
        var original = Assert.Single(renderer.Draws);
        Assert.Equal((nuint)81, original.Texture);
        Assert.Equal(new Vector2(4, 5), original.Translation);

        texture = selected;
        context.Render();
        Assert.Equal(new[] { "?original", "?missing", selectedPath }, renderer.Loads);
        var overridden = renderer.Draws[1];
        Assert.Equal(new Vector2(5, 7), overridden.Translation);
        Assert.Equal((nuint)83, overridden.Texture);
        Assert.Equal(original, renderer.Draws[2]);

        Assert.True(ui.ReleaseTexture(selectedPath, renderer));
        context.Render();
        Assert.Equal((nuint)84, renderer.Draws[3].Texture);
        Assert.Equal(original, renderer.Draws[4]);
        Assert.All(renderer.Draws, draw => Assert.Equal(original.Handle, draw.Handle));
        Assert.Equal(1, renderer.Compiles);
    }

    private sealed class Paths : IRmlSystemInterface
    {
        public string? JoinPath(string document, string path) => $"{document}/{path}";
    }

    private sealed class Quad(RmlColor color, string? textureSource = null) : IRmlCustomDecorator
    {
        public int Generates { get; private set; }
        public int Releases { get; private set; }

        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            Generates++;
            context.AddMesh([new(Vector2.Zero, color), new(new(context.Size.X, 0), color), new(context.Size, color),
                new(new(0, context.Size.Y), color)], [0, 1, 2, 0, 2, 3], textureSource);
        }

        public void OnRelease() => Releases++;
    }

    private sealed class Clock : IRmlSystemInterface
    {
        public double Time { get; set; }
        public double? GetElapsedTime() => Time;
    }

    private readonly record struct DrawCall(nuint Handle, RmlColor Color, Vector2 Translation, Matrix4x4 Transform,
        RmlClip? Scissor, nuint Texture);

    private sealed class Recorder : IRmlCompiledGeometryRenderer
    {
        private readonly Dictionary<nuint, RmlColor> _colors = [];
        public int Compiles { get; private set; }
        public int Releases { get; private set; }
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public RmlClip? Scissor { get; private set; }
        public List<DrawCall> Draws { get; } = [];
        public List<string> Loads { get; } = [];

        public RmlTexture LoadTexture(string source)
        {
            Loads.Add(source);
            return source == "?missing" ? default : new((nuint)(80 + Loads.Count), 4, 4);
        }

        public void SetScissor(RmlClip? region) => Scissor = region;
        public void SetTransform(Matrix4x4 transform) => Transform = transform;

        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            var handle = (nuint)(++Compiles);
            _colors.Add(handle, vertices[0].Color);
            return handle;
        }

        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture) =>
            Draws.Add(new(geometry, _colors[geometry], translation, Transform, Scissor, texture));

        public void ReleaseGeometry(nuint geometry)
        {
            Assert.True(_colors.Remove(geometry));
            Releases++;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
