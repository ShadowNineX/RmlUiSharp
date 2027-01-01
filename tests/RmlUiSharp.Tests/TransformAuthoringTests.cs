using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class TransformAuthoringTests
{
    [Fact]
    public void ParsedTransformSnapshotsKeepNativeOrderAndUnitsBeforeAndAfterApplication()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("parsed-transform", 160, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box' style='display:block;width:40px'/></body></rml>").Show();
        var box = document["box"];
        Assert.True(ui.TryParseProperty(RmlPropertyId.Transform, "translateX(25%) translateY(3em) rotate(90deg)", out var property));
        using var parsed = property;
        Assert.True(parsed.TryGetTransform(out var primitives));
        Assert.Empty(box.GetComputedStyle().Transform);
        box.SetStyle(parsed);
        context.Update();

        var computed = box.GetComputedStyle().Transform;
        Assert.Equal(computed.Select(primitive => primitive.Kind), primitives.Select(primitive => primitive.Kind));
        for (int i = 0; i < primitives.Count; i++)
            Assert.Equal(computed[i].Operands.ToArray(), primitives[i].Operands.ToArray());

        parsed.Dispose();
        Assert.Throws<ObjectDisposedException>(() => parsed.TryGetTransform(out _));
        ui.Dispose();
        Assert.Collection(primitives,
            primitive =>
            {
                Assert.Equal(RmlTransformPrimitiveKind.TranslateX, primitive.Kind);
                Assert.Equal(new RmlNumericValue(25, RmlUnit.Percent), Assert.Single(primitive.Operands));
            },
            primitive =>
            {
                Assert.Equal(RmlTransformPrimitiveKind.TranslateY, primitive.Kind);
                Assert.Equal(new RmlNumericValue(3, RmlUnit.Em), Assert.Single(primitive.Operands));
            },
            primitive =>
            {
                Assert.Equal(RmlTransformPrimitiveKind.Rotate2D, primitive.Kind);
                var angle = Assert.Single(primitive.Operands);
                Assert.Equal(RmlUnit.Rad, angle.Unit);
                Assert.Equal(MathF.PI / 2, angle.Number, tolerance: .000001f);
            });
    }

    [Fact]
    public void ParsedTransformReadbackDistinguishesAnEmptyListFromNoTransform()
    {
        using var ui = RmlUi.Create();
        using var empty = new RmlTransformBuilder().Build(ui);
        Assert.True(empty.TryGetTransform(out var primitives));
        Assert.Empty(primitives);

        Assert.True(ui.TryParseProperty(RmlPropertyId.Transform, "none", out var noTransform));
        using var none = noTransform;
        Assert.False(none.TryGetTransform(out var unavailable));
        Assert.Null(unavailable);

        Assert.True(ui.TryParseProperty(RmlPropertyId.Width, "20px", out var parsedWidth));
        using var width = parsedWidth;
        Assert.False(width.TryGetTransform(out unavailable));
        Assert.Null(unavailable);
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => empty.TryGetTransform(out _));
    }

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
    [InlineData(false)]
    [InlineData(true)]
    public void ManagedMatrixKeepsAllNativePrimitiveCoefficientsAndRendererLayout(bool applyDirectly)
    {
        var renderer = new TransformRecorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("authored-matrix", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #box { display: block; width: 20px; height: 12px; background-color: red; transform-origin: 0px 0px; }
            </style></head><body><div id="box"/></body></rml>
            """).Show();
        var matrix = new Matrix4x4(
            2, 0.25f, 0, 0.00390625f,
            -0.5f, 3, 0, -0.0078125f,
            0.125f, -0.25f, 4, -0.015625f,
            17, 13, 5, 1);
        var box = document["box"];
        if (applyDirectly)
        {
            Assert.Same(box, box.SetTransform(matrix));
            Assert.Throws<ArgumentOutOfRangeException>("matrix", () => box.SetTransform(matrix with { M42 = float.NaN }));
        }
        else
        {
            var builder = new RmlTransformBuilder();
            Assert.Same(builder, builder.AddMatrix(matrix));
            using var property = builder.Build(ui);
            box.SetStyle(property);
            builder.Clear();
        }
        context.Update().Render();

        var primitive = Assert.Single(box.GetComputedStyle().Transform);
        Assert.Equal(RmlTransformPrimitiveKind.Matrix3D, primitive.Kind);
        float[] nativeColumns =
        [
            2, 0.25f, 0, 0.00390625f, -0.5f, 3, 0, -0.0078125f,
            0.125f, -0.25f, 4, -0.015625f, 17, 13, 5, 1
        ];
        Assert.Equal(nativeColumns.Select(value => new RmlNumericValue(value, RmlUnit.Number)), primitive.Operands);
        Assert.Equal(matrix, Assert.Single(renderer.DrawTransforms));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void AddingANonfiniteMatrixLeavesExistingPrimitivesUntouched(float coefficient)
    {
        var builder = new RmlTransformBuilder().AddMatrix(Matrix4x4.Identity);
        var invalid = Matrix4x4.Identity with { M43 = coefficient };

        Assert.Throws<ArgumentOutOfRangeException>("matrix", () => builder.AddMatrix(invalid));
        Assert.Equal(1, builder.Count);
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
        var matrix = RenderPerspective((_, _, box) => box.SetStyle("transform", transform), out _);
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
        }, out _);
        AssertPerspectiveMatrix(matrix, coefficient);
    }

    [Theory]
    [InlineData("1e-40px", "0px 0px", 0f)]
    [InlineData("1e-38px", "40px 30px", 0f)]
    [InlineData("100px", "0px 0px", -.01f)]
    public void RcssPerspectivePropertyChecksDepthAndOrigin(string depth, string origin, float coefficient)
    {
        var matrix = RenderPerspective((_, parent, _) => parent.SetStyle("perspective", depth).SetStyle("perspective-origin", origin), out _);
        AssertPerspectiveMatrix(matrix, coefficient);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OverflowingPerspectiveCompositionKeepsParentTranslation(bool typed)
    {
        var matrix = RenderPerspective((ui, parent, box) =>
        {
            parent.SetStyle("transform", "translate(7px,11px)");
            box.SetStyle("transform-origin", "40px 30px");
            if (typed)
            {
                using var property = new RmlTransformBuilder()
                    .Add(RmlTransformPrimitiveKind.Perspective, new RmlNumericValue(1e-37f, RmlUnit.Px)).Build(ui);
                box.SetStyle(property);
            }
            else box.SetStyle("transform", "perspective(1e-37px)");
        }, out var pixels);

        Assert.Equal(Matrix4x4.CreateTranslation(7, 11, 0), matrix);
        Assert.Contains(new Vector2(7, 11), pixels);
        Assert.Contains(new Vector2(57, 31), pixels);
        Assert.All(pixels, pixel => Assert.True(float.IsFinite(pixel.X) && float.IsFinite(pixel.Y)));
    }

    [Fact]
    public void OverflowingScaleCompositionWithoutParentRendersAtOriginalCoordinates()
    {
        var matrix = RenderPerspective((_, _, box) => box.SetStyle("transform", "scale(1e20) scale(1e20)"), out var pixels);

        Assert.Equal(Matrix4x4.Identity, matrix);
        Assert.Contains(Vector2.Zero, pixels);
        Assert.Contains(new Vector2(50, 20), pixels);
        Assert.All(pixels, pixel => Assert.True(float.IsFinite(pixel.X) && float.IsFinite(pixel.Y)));
    }

    private static Matrix4x4 RenderPerspective(Action<RmlUi, RmlElement, RmlElement> configure, out IReadOnlyList<Vector2> pixels)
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
        pixels = renderer.DrawPixels;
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
    public void EditingAComputedCopyPreservesSharedNativeTransformsAndOperandOrder()
    {
        var renderer = new TransformRecorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("edit-transform-copy", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; }
                .box { position: absolute; left: 0; top: 0; width: 40px; height: 20px;
                       background-color: red; transform-origin: 0px 0px; }
            </style></head><body><div class="box" id="edited"/><div class="box" id="original"/></body></rml>
            """).Show();
        Assert.True(ui.TryParseProperty(RmlPropertyId.Transform, "translateX(25%) scaleY(3)", out var property));
        using var originalProperty = property;
        var target = document["edited"].SetStyle(originalProperty);
        var other = document["original"].SetStyle(originalProperty);
        context.Update();

        var snapshot = target.GetComputedStyle();
        var builder = RmlTransformBuilder.FromComputedStyle(snapshot);
        Assert.Equal(2, builder.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            builder.ReplaceAt(0, RmlTransformPrimitiveKind.TranslateX, new RmlNumericValue(float.NaN, RmlUnit.Percent)));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.RemoveAt(2));
        Assert.Same(builder, builder.ReplaceAt(0, RmlTransformPrimitiveKind.TranslateX, new RmlNumericValue(50, RmlUnit.Percent))
            .Insert(0, RmlTransformPrimitiveKind.ScaleX, new RmlNumericValue(2, RmlUnit.Number)).RemoveAt(2));

        using var edited = builder.Build(ui);
        builder.Clear();
        Assert.Equal(0, builder.Count);
        target.SetStyle(edited);
        context.Update().Render();

        var changed = target.GetComputedStyle().Transform;
        Assert.Equal([RmlTransformPrimitiveKind.ScaleX, RmlTransformPrimitiveKind.TranslateX], changed.Select(primitive => primitive.Kind));
        Assert.Equal(new RmlNumericValue(50, RmlUnit.Percent), Assert.Single(changed[1].Operands));
        var unchanged = other.GetComputedStyle().Transform;
        Assert.Equal([RmlTransformPrimitiveKind.TranslateX, RmlTransformPrimitiveKind.ScaleY], unchanged.Select(primitive => primitive.Kind));
        Assert.Equal(new RmlNumericValue(25, RmlUnit.Percent), Assert.Single(unchanged[0].Operands));
        Assert.Equal(new RmlNumericValue(25, RmlUnit.Percent), Assert.Single(snapshot.Transform[0].Operands));
        Assert.Equal(2, renderer.DrawTransforms.Count);
        Assert.Contains(Matrix4x4.CreateScale(1, 3, 1) * Matrix4x4.CreateTranslation(10, 0, 0), renderer.DrawTransforms);
        Assert.Contains(Matrix4x4.CreateTranslation(20, 0, 0) * Matrix4x4.CreateScale(2, 1, 1), renderer.DrawTransforms);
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
        public List<Vector2> DrawPixels { get; } = [];
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Transform;

        public void SetTransform(Matrix4x4 transform) => _current = transform;

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (vertices.IsEmpty || vertices[0].Color != new RmlColor(255, 0, 0, 255)) return;
            DrawTransforms.Add(_current);
            foreach (var vertex in vertices)
            {
                var projected = Vector4.Transform(new Vector4(vertex.Position + translation, 0, 1), _current);
                DrawPixels.Add(new Vector2(projected.X, projected.Y) / projected.W);
            }
        }
    }
}
