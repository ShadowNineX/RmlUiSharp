using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TransformAuthoringTests
{
    [Fact]
    public void AuthoredTransformUsesNativeOrderAndResolvesPercentForRendering()
    {
        var renderer = new TransformRecorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("authored-transform", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; }
                #box { position: absolute; left: 0; top: 0; width: 50px; height: 20px;
                       background-color: red; transform-origin: 0px 0px; }
            </style></head><body><div id="box"/></body></rml>
            """).Show();
        var box = document["box"];
        var builder = new RmlTransformBuilder()
            .Add(RmlTransformPrimitiveKind.TranslateX, new RmlNumericValue(20, RmlUnit.Percent))
            .Add(RmlTransformPrimitiveKind.Scale2D, new RmlNumericValue(2, RmlUnit.Number), new RmlNumericValue(3, RmlUnit.Number));
        using (var property = builder.Build(ui))
        {
            Assert.Equal(RmlPropertyId.Transform, property.Id);
            Assert.Equal(RmlUnit.Transform, property.Value.Unit);
            box.SetStyle(property);
        }
        builder.Clear();

        context.Update().Render();
        Assert.Equal([RmlTransformPrimitiveKind.TranslateX, RmlTransformPrimitiveKind.Scale2D],
            box.GetComputedStyle().Transform.Select(primitive => primitive.Kind));
        var matrix = Assert.Single(renderer.DrawTransforms);
        Assert.Equal(2, matrix.M11, tolerance: .001);
        Assert.Equal(3, matrix.M22, tolerance: .001);
        Assert.Equal(10, matrix.M41, tolerance: .001);

        using var identity = builder.Build(ui);
        box.SetStyle(identity);
        context.Update();
        Assert.Empty(box.GetComputedStyle().Transform);
    }

    [Theory]
    [InlineData(RmlTransformPrimitiveKind.TranslateZ, RmlUnit.Percent)]
    [InlineData(RmlTransformPrimitiveKind.ScaleX, RmlUnit.Px)]
    [InlineData(RmlTransformPrimitiveKind.Matrix3D, RmlUnit.Number)]
    public void BuildDeclinesIncompatibleTransformArguments(RmlTransformPrimitiveKind kind, RmlUnit unit)
    {
        using var ui = RmlUi.Create();
        var builder = new RmlTransformBuilder().Add(kind, new RmlNumericValue(10, unit));
        Assert.Throws<RmlException>(() => builder.Build(ui));
    }

    [Theory]
    [InlineData(0f, RmlUnit.Px)]
    [InlineData(0f, RmlUnit.Dp)]
    [InlineData(1e-40f, RmlUnit.Px)]
    public void BuildDeclinesPerspectiveWithoutFiniteReciprocal(float depth, RmlUnit unit)
    {
        using var ui = RmlUi.Create();
        var builder = new RmlTransformBuilder().Add(RmlTransformPrimitiveKind.Perspective, new RmlNumericValue(depth, unit));
        Assert.Throws<RmlException>(() => builder.Build(ui));
    }

    [Theory]
    [InlineData("perspective(0px)", 0f)]
    [InlineData("perspective(1e-40px)", 0f)]
    [InlineData("perspective(1e-6px)", -1e6f)]
    [InlineData("perspective(100px)", -.01f)]
    public void RcssTransformPerspectiveEmitsFiniteProjection(string transform, float coefficient)
    {
        var matrix = RenderPerspective((_, _, box) => box.SetStyle("transform", transform));
        AssertPerspectiveMatrix(matrix, coefficient);
    }

    [Theory]
    [InlineData(1e-40f, RmlUnit.Dp, 0f)]
    [InlineData(100f, RmlUnit.Px, -.01f)]
    public void AuthoredPerspectiveChecksRelativeDepthAtRenderTime(float depth, RmlUnit unit, float coefficient)
    {
        var matrix = RenderPerspective((ui, _, box) =>
        {
            using var property = new RmlTransformBuilder()
                .Add(RmlTransformPrimitiveKind.Perspective, new RmlNumericValue(depth, unit)).Build(ui);
            box.SetStyle(property);
        });
        AssertPerspectiveMatrix(matrix, coefficient);
    }

    [Theory]
    [InlineData("1e-40px", "0px 0px", 0f)]
    [InlineData("1e-38px", "40px 30px", 0f)]
    [InlineData("100px", "0px 0px", -.01f)]
    public void RcssPerspectivePropertyChecksDepthAndOrigin(string depth, string origin, float coefficient)
    {
        var matrix = RenderPerspective((_, parent, _) => parent.SetStyle("perspective", depth).SetStyle("perspective-origin", origin));
        AssertPerspectiveMatrix(matrix, coefficient);
    }

    private static Matrix4x4 RenderPerspective(Action<RmlUi, RmlElement, RmlElement> configure)
    {
        var renderer = new TransformRecorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("perspective-depth", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; }
                #parent, #box { position: absolute; left: 0; top: 0; width: 50px; height: 20px; }
                #box { background-color: red; transform-origin: 0px 0px; }
            </style></head><body><div id="parent"><div id="box"/></div></body></rml>
            """).Show();
        configure(ui, document["parent"], document["box"]);
        context.Update().Render();
        return Assert.Single(renderer.DrawTransforms);
    }

    private static void AssertPerspectiveMatrix(Matrix4x4 matrix, float coefficient)
    {
        Assert.True(float.IsFinite(matrix.M34));
        Assert.Equal(coefficient, matrix.M34, tolerance: Math.Max(.000001, Math.Abs(coefficient) * .000001));
        matrix.M34 = 0;
        Assert.Equal(Matrix4x4.Identity, matrix);
    }

    [Fact]
    public void BuilderDeclinesNonFiniteAndUnsupportedPrimitiveInputs()
    {
        var builder = new RmlTransformBuilder();
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add(RmlTransformPrimitiveKind.ScaleX, new RmlNumericValue(float.NaN, RmlUnit.Number)));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Add((RmlTransformPrimitiveKind)255));
        Assert.Throws<NotSupportedException>(() => builder.Add(RmlTransformPrimitiveKind.DecomposedMatrix4));
    }

    [Fact]
    public void BuilderCanGenerateIndependentValuesAcrossSessions()
    {
        var builder = new RmlTransformBuilder().Add(RmlTransformPrimitiveKind.Rotate2D, new RmlNumericValue(90, RmlUnit.Deg));
        using var first = RmlUi.Create();
        using var expired = builder.Build(first);
        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => expired.Value);
        Assert.Throws<ObjectDisposedException>(() => builder.Build(first));

        using var second = RmlUi.Create();
        using var context = second.CreateContext("transform-authoring-next", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        using var property = builder.Build(second);
        var box = document["box"].SetStyle(property);
        context.Update();
        var rotation = Assert.Single(box.GetComputedStyle().Transform);
        Assert.Equal(new RmlNumericValue(MathF.PI / 2, RmlUnit.Rad), Assert.Single(rotation.Operands));
    }

    private sealed class TransformRecorder : IRmlRenderer
    {
        private Matrix4x4 _current = Matrix4x4.Identity;
        public List<Matrix4x4> DrawTransforms { get; } = [];
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Transform;

        public void SetTransform(Matrix4x4 transform) => _current = transform;

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (!vertices.IsEmpty && vertices[0].Color == new RmlColor(255, 0, 0, 255))
                DrawTransforms.Add(_current);
        }
    }
}
