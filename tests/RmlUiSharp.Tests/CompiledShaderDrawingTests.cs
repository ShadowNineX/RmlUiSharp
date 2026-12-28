using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CompiledShaderDrawingTests
{
    [Fact]
    public void ShaderDrawSharesRetainedGeometryAndKeepsTheNativeParametersAndTexture()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("paint", 120, 80);
        using var shared = ui.CreateContext("shared", 120, 80, renderer);
        var manager = shared.GetRenderManager();
        using var shader = Assert.IsType<RmlCompiledShader>(manager.CompileShader("custom",
            new Dictionary<string, object?> { ["enabled"] = true, ["amount"] = 2.5f }));
        Assert.Null(manager.CompileShader("unsupported"));
        Assert.Throws<RmlException>(() => manager.CompileShader("linear-gradient"));
        Assert.True(Assert.IsType<bool>(renderer.Parameters!["enabled"]));
        Assert.Equal(2.5f, Assert.IsType<float>(renderer.Parameters!["amount"]));
        var geometry = new RmlElementGeometry(Triangle, [0, 1, 2], "/paint.tga");
        ui.RegisterElementInstancer("shader-draw", _ => new Behavior(draw =>
        {
            draw.DrawWithShader(shader, geometry);
            draw.Draw(geometry);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render().Render();
        Assert.Equal(1, renderer.Compiles);
        Assert.Equal(2, renderer.UnshadedDraws);
        Assert.Equal(2, renderer.ShaderDraws.Count);
        Assert.All(renderer.ShaderDraws, call =>
        {
            Assert.Equal((nuint)71, call.Shader);
            Assert.Equal((nuint)73, call.Texture);
            Assert.Equal(Triangle, call.Vertices);
            Assert.Equal([0, 1, 2], call.Indices);
        });
        Assert.Empty(renderer.ReleasedGeometry);
        shader.Dispose();
        shader.Dispose();
        Assert.Equal((nuint)71, Assert.Single(renderer.ReleasedShaders));
    }

    [Fact]
    public void DirectGradientCompilationRejectsUnsafeAxesAndStopPeriods()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("paint", 120, 80);
        var manager = context.GetRenderManager();
        Assert.Throws<RmlException>(() => manager.CompileShader("linear-gradient", Linear(Vector2.Zero, false, [0, 1])));
        Assert.Throws<RmlException>(() => manager.CompileShader("linear-gradient", Linear(new(1e-30f, 0), false, [0, 1])));
        Assert.Throws<RmlException>(() => manager.CompileShader("linear-gradient", Linear(new(float.MaxValue, 0), false, [0, 1])));
        Assert.Throws<RmlException>(() => manager.CompileShader("linear-gradient", Linear(Vector2.UnitX, false, [1, 0])));
        Assert.Throws<RmlException>(() => manager.CompileShader("linear-gradient", Linear(Vector2.UnitX, true, [0, 0])));
        Assert.Throws<RmlException>(() => manager.CompileShader("linear-gradient",
            Linear(Vector2.UnitX, true, [.. new float[16], 1])));

        // The mock backend declines built-ins. Equal adjacent stops remain valid for a hard transition.
        Assert.Null(manager.CompileShader("linear-gradient", Linear(Vector2.UnitX, true, [0, 0, 1])));
        using var custom = Assert.IsType<RmlCompiledShader>(manager.CompileShader("custom",
            Linear(Vector2.Zero, true, [1, 0])));
        Assert.True(Assert.IsType<bool>(renderer.Parameters!["repeating"]));
    }

    private static Dictionary<string, object?> Linear(Vector2 end, bool repeating, float[] positions) => new()
    {
        ["p0"] = Vector2.Zero,
        ["p1"] = end,
        ["repeating"] = repeating,
        ["color_stop_list"] = new RmlColorStopList(positions.Select(position =>
            new RmlStyleColorStop(new(position, RmlUnit.Number), new(255, 0, 0))))
    };

    [Fact]
    public void TemporaryShaderGeometryAndManagerRetirementReleaseEachResource()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("paint", 120, 80);
        using var shader = Assert.IsType<RmlCompiledShader>(context.GetRenderManager().CompileShader("custom"));
        ui.RegisterElementInstancer("shader-draw", _ => new Behavior(draw => draw.DrawWithShader(shader, Triangle, [0, 1, 2])));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal((nuint)0, Assert.Single(renderer.ShaderDraws).Texture);
        Assert.Equal((nuint)72, Assert.Single(renderer.ReleasedGeometry));
        context.Dispose();
        ui.ReleaseRenderManagers();
        Assert.Equal((nuint)71, Assert.Single(renderer.ReleasedShaders));
        shader.Dispose();
        Assert.Single(renderer.ReleasedShaders);
    }

    [Fact]
    public void RejectsForeignAndDisposedShadersBeforeDrawing()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("paint", 120, 80);
        using var foreign = ui.CreateContext("foreign", 120, 80, new Recorder());
        using var shader = Assert.IsType<RmlCompiledShader>(foreign.GetRenderManager().CompileShader("custom"));
        var geometry = new RmlElementGeometry(Triangle, [0, 1, 2]);
        ui.RegisterElementInstancer("shader-draw", _ => new Behavior(draw => draw.DrawWithShader(shader, geometry)));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Throws<RmlException>(() => context.Render());
        Assert.Equal(0, renderer.Compiles);
        Assert.Empty(renderer.ShaderDraws);
        shader.Dispose();
        Assert.Throws<ObjectDisposedException>(() => context.Render());
        Assert.Empty(renderer.ShaderDraws);
    }

    private const string Markup = """
        <rml><body><shader-draw style="display:block;width:20px;height:20px"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(1, 0), new(255, 0, 0)), new(new(0, 1), new(255, 0, 0))];

    private delegate void DrawCallback(RmlElementRenderContext context);
    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlShaderParameterRenderer, IRmlCompiledGeometryRenderer
    {
        public IReadOnlyDictionary<string, object?>? Parameters { get; private set; }
        public int Compiles { get; private set; }
        public int UnshadedDraws { get; private set; }
        public List<nuint> ReleasedShaders { get; } = [];
        public List<nuint> ReleasedGeometry { get; } = [];
        public List<(nuint Shader, nuint Texture, RmlVertex[] Vertices, int[] Indices)> ShaderDraws { get; } = [];

        public RmlTexture LoadTexture(string source) => new(73, 2, 2);

        public nuint CompileShaderWithParameters(string name, RmlShaderParameters projected, IReadOnlyDictionary<string, object?> parameters)
        {
            if (name != "custom") return 0;
            Parameters = parameters;
            return 71;
        }

        public void ReleaseShader(nuint shader) => ReleasedShaders.Add(shader);
        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            Compiles++;
            return 72;
        }
        public void ReleaseGeometry(nuint geometry) => ReleasedGeometry.Add(geometry);
        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture) => UnshadedDraws++;
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
        public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation,
            nuint texture, double elapsedTime) => ShaderDraws.Add((shader, texture, vertices.ToArray(), indices.ToArray()));
    }
}
