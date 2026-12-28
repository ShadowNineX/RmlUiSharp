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
