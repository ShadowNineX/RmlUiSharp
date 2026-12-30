using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class MatrixTests
{
    [Fact]
    public void ScalarDivisionPreservesCoefficientOrderAndSigns()
    {
        var matrix = new Matrix4x4(2, -4, 6, -8, 10, -12, 14, -16, 18, -20, 22, -24, 26, -28, 30, -32);
        var expected = new Matrix4x4(-1, 2, -3, 4, -5, 6, -7, 8, -9, 10, -11, 12, -13, 14, -15, 16);

        Assert.Equal(expected, RmlMatrix.Divide(matrix, -2f));
    }

    [Fact]
    public void ScalarDivisionKeepsFiniteQuotientsWhenTheReciprocalWouldOverflow()
    {
        const float tiny = float.Epsilon;
        var matrix = Matrix4x4.Identity with { M11 = tiny, M12 = -tiny, M13 = 2 * tiny };

        var quotient = RmlMatrix.Divide(matrix, tiny);

        Assert.Equal(1f, quotient.M11);
        Assert.Equal(-1f, quotient.M12);
        Assert.Equal(2f, quotient.M13);
        Assert.Equal(0f, quotient.M14);
        Assert.True(float.IsPositiveInfinity(quotient.M22));
    }

    [Fact]
    public void ScalarDivisionFollowsIeeeRulesForZeroAndNonFiniteDivisors()
    {
        var matrix = Matrix4x4.Identity with { M12 = -2f };

        var dividedByZero = RmlMatrix.Divide(matrix, -0f);
        Assert.True(float.IsNegativeInfinity(dividedByZero.M11));
        Assert.True(float.IsPositiveInfinity(dividedByZero.M12));
        Assert.True(float.IsNaN(dividedByZero.M13));

        var dividedByInfinity = RmlMatrix.Divide(matrix, float.PositiveInfinity);
        Assert.Equal(0, BitConverter.SingleToInt32Bits(dividedByInfinity.M11));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(dividedByInfinity.M12));
        Assert.True(float.IsNaN(RmlMatrix.Divide(matrix, float.NaN).M11));
    }

    [Fact]
    public void PinnedInverseRoundTripsAnAsymmetricHomogeneousTransform()
    {
        var matrix = RmlMatrix.FromRows(new(2, 1, 0, 3), new(0, 1, 2, -1), new(1, 0, 1, 4), new(1, 2, 0, -4));
        var expected = RmlMatrix.FromRows(new(-3.5f, -2.5f, 5, 3), new(4.25f, 2.75f, -5.5f, -3),
            new(-1.5f, -.5f, 2, 1), new(1.25f, .75f, -1.5f, -1));

        Assert.Equal(-4f, RmlMatrix.GetDeterminant(matrix));
        Assert.True(RmlMatrix.TryInvert(matrix, out var inverse));
        Assert.Equal(expected, inverse);
        var point = new Vector4(2, -1, 3, 1);
        Assert.Equal(point, Vector4.Transform(Vector4.Transform(point, matrix), inverse));
    }

    [Fact]
    public void PinnedCofactorOrderPreservesMixedScaleDeterminantAndInverse()
    {
        float large = MathF.ScaleB(1f, 60), small = MathF.ScaleB(1f, -80);
        var matrix = RmlMatrix.CreateDiagonal(large, large, small, small);

        Assert.Equal(MathF.ScaleB(1f, -40), RmlMatrix.GetDeterminant(matrix));
        Assert.True(RmlMatrix.TryInvert(matrix, out var inverse));
        Assert.Equal(RmlMatrix.CreateDiagonal(1f / large, 1f / large, 1f / small, 1f / small), inverse);
    }

    [Fact]
    public void PinnedInversionPreservesSingularInputAndPropagatesNonfiniteValues()
    {
        var singular = RmlMatrix.FromRows(new(2, 1, 0, 3), new(0, 1, 2, -1), new(1, 0, 1, 4), new(2, 1, 0, 3));
        Assert.Equal(0f, RmlMatrix.GetDeterminant(singular));
        var matrix = singular;
        Assert.False(RmlMatrix.TryInvert(matrix, out matrix));
        Assert.Equal(singular, matrix);

        var nonfinite = Matrix4x4.Identity with { M11 = float.NaN };
        Assert.True(float.IsNaN(RmlMatrix.GetDeterminant(nonfinite)));
        Assert.True(RmlMatrix.TryInvert(nonfinite, out var inverse));
        Assert.True(float.IsNaN(inverse.M11));
    }

    [Fact]
    public void MatrixLayoutFactoriesAndCopiesPreserveNativeRowsAndColumns()
    {
        float[] rows = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 0, 0, 0, 1];
        float[] columns = [1, 5, 9, 0, 2, 6, 10, 0, 3, 7, 11, 0, 4, 8, 12, 1];
        var matrix = RmlMatrix.FromRows(new(1, 2, 3, 4), new(5, 6, 7, 8), new(9, 10, 11, 12), Vector4.UnitW);

        Assert.Equal(matrix, RmlMatrix.FromColumns(new(1, 5, 9, 0), new(2, 6, 10, 0), new(3, 7, 11, 0), new(4, 8, 12, 1)));
        Assert.Equal(matrix, RmlMatrix.FromRowMajor(rows));
        Assert.Equal(matrix, RmlMatrix.FromColumnMajor(columns));
        Assert.Equal(new Vector4(4, 8, 12, 1), Vector4.Transform(Vector4.UnitW, matrix));
        Assert.Equal(new Vector4(2, 6, 10, 0), Vector4.Transform(Vector4.UnitY, matrix));

        var destination = new float[17];
        destination[^1] = -1;
        RmlMatrix.CopyToRowMajor(matrix, destination);
        Assert.Equal(rows, destination[..16]);
        RmlMatrix.CopyToColumnMajor(matrix, destination);
        Assert.Equal(columns, destination[..16]);
        Assert.Equal(-1f, destination[^1]);
        Assert.Equal(matrix, RmlMatrix.FromColumnMajor(destination));
        Assert.Throws<ArgumentException>(() => RmlMatrix.FromRowMajor(rows.AsSpan(1)));
        Assert.Throws<ArgumentException>(() => RmlMatrix.FromColumnMajor(columns.AsSpan(1)));
        Assert.Throws<ArgumentException>(() => RmlMatrix.CopyToRowMajor(matrix, destination.AsSpan(2)));
        Assert.Throws<ArgumentException>(() => RmlMatrix.CopyToColumnMajor(matrix, destination.AsSpan(2)));
    }

    [Fact]
    public void MatrixRowAndColumnReplacementsPreserveTheOriginalValue()
    {
        var matrix = RmlMatrix.FromRows(new(1, 2, 3, 4), new(5, 6, 7, 8), new(9, 10, 11, 12), Vector4.UnitW);

        Assert.Equal(new Vector4(5, 6, 7, 8), RmlMatrix.GetRow(matrix, 1));
        Assert.Equal(new Vector4(2, 6, 10, 0), RmlMatrix.GetColumn(matrix, 1));
        var newRow = RmlMatrix.WithRow(matrix, 1, new(80, 90, 100, 110));
        var newColumn = RmlMatrix.WithColumn(matrix, 1, new(10, 20, 30, 40));

        Assert.Equal(new Vector4(5, 6, 7, 8), RmlMatrix.GetRow(matrix, 1));
        Assert.Equal(new Vector4(80, 90, 100, 110), RmlMatrix.GetRow(newRow, 1));
        Assert.Equal(new Vector4(2, 90, 10, 0), RmlMatrix.GetColumn(newRow, 1));
        Assert.Equal(new Vector4(10, 20, 30, 40), RmlMatrix.GetColumn(newColumn, 1));
        Assert.Equal(new Vector4(5, 20, 7, 8), RmlMatrix.GetRow(newColumn, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlMatrix.GetRow(matrix, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlMatrix.WithColumn(matrix, -1, Vector4.Zero));
    }

    [Fact]
    public void DiagonalTranslationAndScaleFollowTheHomogeneousAxes()
    {
        var point = new Vector4(2, 3, 5, 1);
        Assert.Equal(new Vector4(4, 9, 20, 7), Vector4.Transform(point, RmlMatrix.CreateDiagonal(2, 3, 4, 7)));
        Assert.Equal(new Vector4(3, 5, 8, 1), Vector4.Transform(point, RmlMatrix.CreateTranslation(new Vector3(1, 2, 3))));
        Assert.Equal(RmlMatrix.CreateTranslation(1, 2, 3),
            RmlMatrix.CreateTranslationX(1) * RmlMatrix.CreateTranslationY(2) * RmlMatrix.CreateTranslationZ(3));
        Assert.Equal(RmlMatrix.CreateScale(2, 3, 4),
            RmlMatrix.CreateScaleX(2) * RmlMatrix.CreateScaleY(3) * RmlMatrix.CreateScaleZ(4));
        Assert.Equal(new Vector4(4, 9, 20, 1), Vector4.Transform(point, RmlMatrix.CreateScale(2, 3, 4)));
    }

    [Fact]
    public void RotationNormalizesAxesAndSkewUsesTheOriginalCoordinates()
    {
        const float quarter = MathF.PI / 2;
        AssertClose(new(0, 0, 1, 1), Vector4.Transform(new Vector4(0, 1, 0, 1), RmlMatrix.CreateRotationX(quarter)));
        AssertClose(new(1, 0, 0, 1), Vector4.Transform(new Vector4(0, 0, 1, 1), RmlMatrix.CreateRotationY(quarter)));
        AssertClose(new(0, 1, 0, 1), Vector4.Transform(new Vector4(1, 0, 0, 1), RmlMatrix.CreateRotationZ(quarter)));
        AssertClose(new(0, 1, 0, 1), Vector4.Transform(new Vector4(1, 0, 0, 1),
            RmlMatrix.CreateFromAxisAngle(new Vector3(0, 0, 3), quarter)));

        var point = new Vector4(2, 3, 5, 1);
        AssertClose(new(5, 5, 5, 1), Vector4.Transform(point, RmlMatrix.CreateSkew(MathF.PI / 4, MathF.PI / 4)));
        AssertClose(new(5, 3, 5, 1), Vector4.Transform(point, RmlMatrix.CreateSkewX(MathF.PI / 4)));
        AssertClose(new(2, 5, 5, 1), Vector4.Transform(point, RmlMatrix.CreateSkewY(MathF.PI / 4)));
    }

    [Fact]
    public void RotationUsesThePinnedFormulaForDegenerateAxes()
    {
        const float radians = MathF.PI / 3;
        float cos = RmlMath.Cos(radians);
        Assert.Equal(RmlMatrix.CreateDiagonal(cos, cos, cos), RmlMatrix.CreateFromAxisAngle(Vector3.Zero, radians));

        const float shortAxisLength = 0.00005f;
        var shortAxis = RmlMatrix.CreateFromAxisAngle(new Vector3(shortAxisLength, 0, 0), radians);
        Assert.Equal(shortAxisLength * RmlMath.Sin(radians), shortAxis.M23);
        var atThreshold = RmlMatrix.CreateFromAxisAngle(new Vector3(0.0001f, 0, 0), radians);
        Assert.Equal(RmlMath.Sin(radians), atThreshold.M23);
    }

    [Fact]
    public void NativeProjectionDepthAndCssPerspectiveMatchThePinnedMatrices()
    {
        var ortho = RmlMatrix.CreateOrthographicOffCenter(-2, 6, -1, 3, 2, 10);
        AssertClose(new(-1, -1, -1, 1), Vector4.Transform(new Vector4(-2, -1, 2, 1), ortho));
        AssertClose(new(1, 1, 1, 1), Vector4.Transform(new Vector4(6, 3, 10, 1), ortho));

        var frustum = RmlMatrix.CreatePerspectiveOffCenter(-2, 6, -1, 3, 2, 10);
        var near = Vector4.Transform(new Vector4(-2, -1, -2, 1), frustum);
        var far = Vector4.Transform(new Vector4(30, 15, -10, 1), frustum);
        AssertClose(new(-1, -1, -1, 1), near / near.W);
        AssertClose(new(1, 1, 1, 1), far / far.W);

        AssertClose(new(2, 3, 5, 0.5f),
            Vector4.Transform(new Vector4(2, 3, 5, 1), RmlMatrix.CreatePerspective(10)));
        Assert.Equal(float.NegativeInfinity, RmlMatrix.CreatePerspective(0).M34);
        Assert.Equal(float.PositiveInfinity, RmlMatrix.CreateOrthographicOffCenter(1, 1, -1, 3, 2, 10).M11);
        Assert.Equal(float.PositiveInfinity, RmlMatrix.CreatePerspectiveOffCenter(-2, 6, 1, 1, 2, 10).M22);
    }

    [Fact]
    public void CompositionUsesRawSkewAndAppliesPerspectiveAfterTranslation()
    {
        var components = new RmlDecomposedTransform(new(0.1f, 0.2f, 0.3f, 1),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2), new(3, 4, 5), new(2, 3, 4), new(0.5f, 0.25f, 0.125f));
        var matrix = RmlMatrix.Compose(components);
        AssertClose(new(-4.5f, 12, 17, 8.05f), Vector4.Transform(new Vector4(1, 2, 3, 1), matrix));
    }

    [Theory]
    [InlineData(0, 6)]
    [InlineData(5, 3)]
    public void CompositionReusesTheYzShearWhenTheXzShearIsZero(float xz, float expectedYz)
    {
        var matrix = RmlMatrix.Compose(Vector3.Zero, Vector3.One, new(2, xz, 3), Vector4.UnitW, Quaternion.Identity);

        Assert.Equal(new Vector4(2, 1, 0, 0), Vector4.Transform(Vector4.UnitY, matrix));
        Assert.Equal(new Vector4(xz, expectedYz, 1, 0), Vector4.Transform(Vector4.UnitZ, matrix));
    }

    [Fact]
    public void CompositionAccumulatesTranslationFromTheOriginalPerspectiveW()
    {
        var matrix = RmlMatrix.Compose(new(1e8f, -1e8f, 0), Vector3.One, Vector3.Zero, new(1, 1, 0, 1), Quaternion.Identity);
        Assert.Equal(new Vector4(1e8f, -1e8f, 0, 0), Vector4.Transform(Vector4.UnitW, matrix));
    }

    [Fact]
    public void CompositionUsesQuaternionComponentsWithoutNormalizing()
    {
        var matrix = RmlMatrix.Compose(Vector3.Zero, Vector3.One, Vector3.Zero, Vector4.UnitW, new(1, 2, -1, 3));
        Assert.Equal(new Vector4(2, -31, -57, 1), Vector4.Transform(new Vector4(2, -1, 3, 1), matrix));
    }

    [Fact]
    public void NativeRcssOrderAndCustomDrawUseTheSameRendererMatrixLayout()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("native-matrix", 120, 80);
        var expected = RmlMatrix.CreateScale(2, 3, 1) * RmlMatrix.CreateSkewX(MathF.PI / 4)
            * RmlMatrix.CreateRotationZ(MathF.PI / 2) * RmlMatrix.CreateTranslation(7, 11, 0);
        var point = new Vector4(2, 1, 0, 1);
        var mapped = new Vector4(4, 18, 0, 1);
        AssertClose(mapped, Vector4.Transform(point, expected));
        var drawStates = new List<Matrix4x4>();
        ui.RegisterElementInstancer("matrix-test", _ => new Behavior(draw =>
        {
            drawStates.Add(draw.State.Transform);
            draw.Draw(Triangle, [0, 1, 2]);
            draw.SetTransform(expected);
            drawStates.Add(draw.State.Transform);
            draw.Draw(Triangle, [0, 1, 2]);
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; }
              matrix-test {
                display: block; width: 20px; height: 20px; transform-origin: 0 0;
                transform: translate(7px, 11px) rotate(90deg) skewX(45deg) scale(2, 3);
              }
            </style></head><body><matrix-test/></body></rml>
            """).Show();
        context.Update().Render();

        Assert.Equal(2, drawStates.Count);
        AssertClose(mapped, Vector4.Transform(point, drawStates[0]));
        Assert.Equal(expected, drawStates[1]);
        Assert.Equal(2, renderer.Draws.Count);
        AssertClose(mapped, Vector4.Transform(point, renderer.Draws[0]));
        Assert.Equal(expected, renderer.Draws[1]);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
    }

    private static void AssertClose(Vector4 expected, Vector4 actual)
    {
        Assert.Equal(expected.X, actual.X, 4);
        Assert.Equal(expected.Y, actual.Y, 4);
        Assert.Equal(expected.Z, actual.Z, 4);
        Assert.Equal(expected.W, actual.W, 4);
    }

    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(16, 0), new(255, 0, 0)), new(new(0, 16), new(255, 0, 0))];

    private delegate void DrawCallback(RmlElementRenderContext context);
    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlRenderer
    {
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public List<Matrix4x4> Draws { get; } = [];
        public void SetTransform(Matrix4x4 transform) => Transform = transform;
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) => Draws.Add(Transform);
    }
}
