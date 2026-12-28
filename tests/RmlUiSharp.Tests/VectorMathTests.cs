using System.Numerics;

namespace RmlUiSharp.Tests;

public sealed class VectorMathTests
{
    [Fact]
    public void NormalizationPreservesNearZeroVectorsAndDividesAtTheThreshold()
    {
        Assert.Equal(Vector2.Zero, RmlMath.Normalize(Vector2.Zero));
        var small = new Vector2(0, -0.00009f);
        Assert.Equal(small, RmlMath.Normalize(small));
        Assert.Equal(new Vector2(0, -1), RmlMath.Normalize(new Vector2(0, -0.0001f)));
        Assert.Equal(new Vector3(0, 0, 0.00009f), RmlMath.Normalize(new Vector3(0, 0, 0.00009f)));
        Assert.Equal(new Vector4(0, 0, 0, 0.00009f), RmlMath.Normalize(new Vector4(0, 0, 0, 0.00009f)));
        Assert.Equal(new Vector3(0, 0.6f, -0.8f), RmlMath.Normalize(new Vector3(0, 3, -4)));
        Assert.Equal(new Vector4(0, 0, 0.6f, -0.8f), RmlMath.Normalize(new Vector4(0, 0, 3, -4)));
    }

    [Fact]
    public void LengthAndProductsUseAllComponentsInOrder()
    {
        Assert.Equal(5f, RmlMath.Magnitude(new Vector2(-3, 4)));
        Assert.Equal(5f, RmlMath.Magnitude(new Vector3(0, 3, -4)));
        Assert.Equal(5f, RmlMath.Magnitude(new Vector4(-3, 0, 0, 4)));
        Assert.Equal(5f, RmlMath.Magnitude((-3, 4)));
        Assert.Equal(5f, RmlMath.Magnitude((0, 3, -4)));
        Assert.Equal(5f, RmlMath.Magnitude((-3, 0, 0, 4)));
        Assert.Equal(5f, RmlMath.SquaredMagnitude(new Vector2(1, -2)));
        Assert.Equal(14f, RmlMath.SquaredMagnitude(new Vector3(1, -2, 3)));
        Assert.Equal(30f, RmlMath.SquaredMagnitude(new Vector4(1, -2, 3, -4)));
        Assert.Equal(5, RmlMath.SquaredMagnitude((1, -2)));
        Assert.Equal(14, RmlMath.SquaredMagnitude((1, -2, 3)));
        Assert.Equal(30, RmlMath.SquaredMagnitude((1, -2, 3, -4)));
        Assert.Equal(11f, RmlMath.DotProduct(new Vector2(1, 2), new Vector2(3, 4)));
        Assert.Equal(-6f, RmlMath.DotProduct(new Vector3(1, 2, -3), new Vector3(1, -2, 1)));
        Assert.Equal(3f, RmlMath.DotProduct(new Vector4(1e20f, 1, -1e20f, 3), Vector4.One));
        Assert.Equal(11, RmlMath.DotProduct((1, 2), (3, 4)));
        Assert.Equal(-6, RmlMath.DotProduct((1, 2, -3), (1, -2, 1)));
        Assert.Equal(4, RmlMath.DotProduct((1, -2, -3, 8), (1, 1, 1, 1)));
        Assert.Throws<OverflowException>(() => RmlMath.SquaredMagnitude((int.MaxValue, 0)));
        Assert.Throws<OverflowException>(() => RmlMath.DotProduct((int.MaxValue, 1, -1), (1, 1, 1)));
    }

    [Fact]
    public void TwoComponentRoundingAndRotationFollowThePinnedConventions()
    {
        Assert.Equal(new Vector2(-1, 2), RmlMath.Round(new Vector2(-1.5f, 1.5f)));
        Assert.Equal((int.MinValue, int.MaxValue), RmlMath.Round((int.MinValue, int.MaxValue)));
        Vector2 rotated = RmlMath.Rotate(Vector2.UnitX, RmlMath.Pi / 2);
        Assert.InRange(rotated.X, -0.000001f, 0.000001f);
        Assert.Equal(1, rotated.Y);
        Assert.Equal((2, -2), RmlMath.Rotate((4, 0), -RmlMath.Pi / 4));
        Assert.Throws<OverflowException>(() => RmlMath.Rotate((1, 0), float.NaN));
    }

    [Fact]
    public void CrossProductPreservesOperandOrderAndPerspectiveDivideUsesW()
    {
        Assert.Equal(Vector3.UnitZ, RmlMath.CrossProduct(Vector3.UnitX, Vector3.UnitY));
        Assert.Equal(-Vector3.UnitZ, RmlMath.CrossProduct(Vector3.UnitY, Vector3.UnitX));
        Assert.Equal((-3, 6, -3), RmlMath.CrossProduct((1, 2, 3), (4, 5, 6)));
        Assert.Throws<OverflowException>(() => RmlMath.CrossProduct((0, int.MaxValue, 0), (0, 0, 2)));
        Assert.Equal(new Vector3(-1, 2, -3), RmlMath.PerspectiveDivide(new Vector4(2, -4, 6, -2)));
        var dividedByZero = RmlMath.PerspectiveDivide(new Vector4(0, -1, 1, 0));
        Assert.True(float.IsNaN(dividedByZero.X));
        Assert.Equal(float.NegativeInfinity, dividedByZero.Y);
        Assert.Equal(float.PositiveInfinity, dividedByZero.Z);
        Assert.Equal((-1, 2, -3), RmlMath.PerspectiveDivide((3, -5, 7, -2)));
        Assert.Throws<DivideByZeroException>(() => RmlMath.PerspectiveDivide((1, 1, 1, 0)));
        Assert.Throws<OverflowException>(() => RmlMath.PerspectiveDivide((int.MinValue, 0, 0, -1)));
    }
}
