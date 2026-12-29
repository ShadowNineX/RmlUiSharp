using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CompiledShaderRendererTests
{
    private const string Markup = """
        <rml><body style="margin:0"><shader-test style="position:absolute;left:6px;top:7px;width:20px;height:20px"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(1, 0), new(255, 0, 0)), new(new(0, 1), new(255, 0, 0))];
    private static readonly int[] Indices = [0, 1, 2];

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ShaderDrawUsesOptInHandleOrMeshAndPreservesCurrentDrawArguments(bool optIn, bool compile)
    {
        Recorder renderer = optIn ? new ShaderRecorder(compile) : new Recorder(compile);
        var clock = new Clock { Time = 3.25 };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var shader = Assert.IsType<RmlCompiledShader>(context.GetRenderManager().CompileShader("custom"));
        var mesh = new RmlElementGeometry(Triangle, Indices, "/sprite.tga");
        ui.RegisterElementInstancer("shader-test", _ => new Behavior(draw =>
        {
            draw.DrawWithShader(shader, mesh);
            draw.Draw(mesh);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render();
        clock.Time = 9.5;
        context.Render();

        Assert.Equal(1, renderer.Compiles);
        var geometry = optIn && compile ? Recorder.Geometry : 0;
        var translation = new Vector2(6, 7);
        Assert.Collection(renderer.ShaderDraws,
            first => Assert.Equal(new ShaderDraw(Recorder.Shader, geometry, translation, Recorder.Texture, 3.25), first),
            second => Assert.Equal(new ShaderDraw(Recorder.Shader, geometry, translation, Recorder.Texture, 9.5), second));
        var unshadedGeometry = compile ? Recorder.Geometry : (nuint)0;
        Assert.Equal(new[] { unshadedGeometry, unshadedGeometry }, renderer.UnshadedDraws);
        Assert.Empty(renderer.ReleasedGeometry);
        ui.ReleaseCompiledGeometry(renderer);
        if (compile) Assert.Equal(Recorder.Geometry, Assert.Single(renderer.ReleasedGeometry));
        else Assert.Empty(renderer.ReleasedGeometry);
        Assert.Empty(renderer.ReleasedShaders);
        shader.Dispose();
        Assert.Equal(Recorder.Shader, Assert.Single(renderer.ReleasedShaders));
    }

    [Fact]
    public void FailedCompiledShaderCallbackReleasesTemporaryGeometryWithoutRepeatingTheDraw()
    {
        var renderer = new ShaderRecorder(compile: true) { FailDraw = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var shader = Assert.IsType<RmlCompiledShader>(context.GetRenderManager().CompileShader("custom"));
        ui.RegisterElementInstancer("shader-test", _ => new Behavior(draw => draw.DrawWithShader(shader, Triangle, Indices)));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update();
        Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        var draw = Assert.Single(renderer.ShaderDraws);
        Assert.Equal(Recorder.Geometry, draw.Geometry);
        Assert.Equal((nuint)0, draw.Texture);
        Assert.Equal(Recorder.Geometry, Assert.Single(renderer.ReleasedGeometry));
        Assert.Empty(renderer.ReleasedShaders);

        renderer.FailDraw = false;
        context.Render();
        Assert.Equal(2, renderer.Compiles);
        Assert.Equal(2, renderer.ShaderDraws.Count);
        Assert.Equal(2, renderer.ReleasedGeometry.Count);
    }

    private delegate void DrawCallback(RmlElementRenderContext draw);

    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Clock : IRmlSystemInterface
    {
        public double Time { get; set; }
        public double? GetElapsedTime() => Time;
    }

    private readonly record struct ShaderDraw(nuint Shader, nuint Geometry, Vector2 Translation, nuint Texture, double ElapsedTime);

    private class Recorder(bool compile) : IRmlCompiledGeometryRenderer
    {
        public static nuint Shader => 71;
        public static nuint Geometry => 72;
        public static nuint Texture => 73;
        protected bool GeometryActive { get; private set; }
        public int Compiles { get; private set; }
        public List<ShaderDraw> ShaderDraws { get; } = [];
        public List<nuint> UnshadedDraws { get; } = [];
        public List<nuint> ReleasedGeometry { get; } = [];
        public List<nuint> ReleasedShaders { get; } = [];

        public nuint CompileShader(string name, RmlShaderParameters parameters) => name == "custom" ? Shader : 0;
        public void ReleaseShader(nuint shader) => ReleasedShaders.Add(shader);
        public RmlTexture LoadTexture(string source) => new(Texture, 2, 2);

        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            CheckMesh(vertices, indices);
            Assert.False(GeometryActive);
            Compiles++;
            GeometryActive = compile;
            return compile ? Geometry : 0;
        }

        public void ReleaseGeometry(nuint geometry)
        {
            Assert.True(GeometryActive);
            Assert.Equal(Geometry, geometry);
            GeometryActive = false;
            ReleasedGeometry.Add(geometry);
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            CheckMesh(vertices, indices);
            UnshadedDraws.Add(0);
        }

        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
        {
            Assert.True(GeometryActive);
            UnshadedDraws.Add(geometry);
        }

        public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation,
            nuint texture, double elapsedTime)
        {
            CheckMesh(vertices, indices);
            ShaderDraws.Add(new(shader, 0, translation, texture, elapsedTime));
        }

        private static void CheckMesh(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            Assert.Equal(Triangle, vertices.ToArray());
            Assert.Equal(Indices, indices.ToArray());
        }
    }

    private sealed class ShaderRecorder(bool compile) : Recorder(compile), IRmlCompiledShaderRenderer
    {
        public bool FailDraw { get; set; }
        public InvalidOperationException Error { get; } = new("The compiled shader draw failed.");

        public void RenderCompiledShader(nuint shader, nuint geometry, Vector2 translation, nuint texture, double elapsedTime)
        {
            Assert.True(GeometryActive);
            Assert.Equal(Geometry, geometry);
            ShaderDraws.Add(new(shader, geometry, translation, texture, elapsedTime));
            if (FailDraw) throw Error;
        }
    }
}
