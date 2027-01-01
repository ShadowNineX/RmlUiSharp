using System.Numerics;

namespace RmlUiSharp.Tests;

public sealed class MathTests
{
    [Theory]
    [InlineData(-2.5f, -2, -3)]
    [InlineData(-1.5f, -1, -2)]
    [InlineData(-0.5f, 0, -1)]
    [InlineData(0.5f, 1, 1)]
    [InlineData(2.5f, 3, 3)]
    public void FloatingAndIntegerRoundingUseDifferentNegativeTieRules(float value, int floating, int integer)
    {
        Assert.Equal((float)floating, RmlMath.Round(value));
        Assert.Equal((double)floating, RmlMath.Round((double)value));
        Assert.Equal(integer, RmlMath.RoundToInteger(value));
        Assert.Equal(floating, RmlMath.RoundUpToInteger(value));
        Assert.Equal(floating - 1, RmlMath.RoundDownToInteger(value));
        Assert.Equal((float)floating, RmlMath.RoundUp(value));
        Assert.Equal((float)(floating - 1), RmlMath.RoundDown(value));
    }

    [Fact]
    public void CheckedConversionsRejectUnrepresentableValues()
    {
        Assert.Throws<OverflowException>(() => RmlMath.Absolute(int.MinValue));
        Assert.Throws<OverflowException>(() => RmlMath.RoundToInteger(float.NaN));
        Assert.Throws<OverflowException>(() => RmlMath.RoundUpToInteger(float.PositiveInfinity));
        Assert.Throws<OverflowException>(() => RmlMath.RoundDownToInteger(2_147_483_648f));
        Assert.Equal(int.MinValue, RmlMath.RoundToInteger(int.MinValue));
        Assert.Equal(0, RmlMath.ToPowerOfTwo(0));
        Assert.Equal(8, RmlMath.ToPowerOfTwo(5));
        Assert.Equal(1 << 30, RmlMath.ToPowerOfTwo(1 << 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlMath.ToPowerOfTwo((1 << 30) + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlMath.ToPowerOfTwo(-1));
    }

    [Fact]
    public void OrderedComparisonsApplyToScalarAndVectorComponents()
    {
        Assert.Equal(2, RmlMath.Clamp(0, 2, 1));
        Assert.Equal(1, RmlMath.Clamp(3, 2, 1));
        Assert.Equal(2f, RmlMath.Max(float.NaN, 2f));
        Assert.True(float.IsNaN(RmlMath.Min(2f, float.NaN)));
        Assert.Equal(new Vector2(4, 3), RmlMath.Max(new Vector2(4, 2), new Vector2(0, 3)));
        Assert.Equal(new Vector2(0, 2), RmlMath.Min(new Vector2(4, 2), new Vector2(0, 3)));
        Assert.Equal(new Vector2(1, 4), RmlMath.Clamp(new Vector2(-4, 8), new Vector2(1, 1), new Vector2(2, 4)));
        Assert.Equal((4, 3), RmlMath.Max((4, 2), (0, 3)));
        Assert.Equal((0, 2), RmlMath.Min((4, 2), (0, 3)));
        Assert.Equal((1, 4), RmlMath.Clamp((-4, 8), (1, 1), (2, 4)));
    }

    [Fact]
    public void PixelOperationsRoundTheEdgesInsteadOfTheDimensions()
    {
        Assert.Equal((0f, 1f), RmlMath.SnapToPixelGrid(-0.25f, 0.75f));
        var position = new Vector2(-0.25f, -1.5f);
        var size = new Vector2(0.75f, 0.75f);
        Assert.Equal((new Vector2(0, -1), new Vector2(1, 0)), RmlMath.SnapToPixelGrid(position, size));
        Assert.Equal((new Vector2(-1, -2), new Vector2(2, 2)), RmlMath.ExpandToPixelGrid(position, size));
        var bounds = new RmlBounds(position.X, position.Y, size.X, size.Y);
        Assert.Equal(new RmlBounds(0, -1, 1, 0), RmlMath.SnapToPixelGrid(bounds));
        Assert.Equal(new RmlBounds(-1, -2, 2, 2), RmlMath.ExpandToPixelGrid(bounds));
    }

    [Fact]
    public void InterpolationUsesNativeWeightedSumAndPerChannelColorRounding()
    {
        Assert.Equal(2f, RmlMath.Lerp(2f, 0f, 1f));
        Assert.Equal(2.5d, RmlMath.Lerp(0.5f, 1d, 4d));
        Assert.Equal(-2, RmlMath.Lerp(0.5f, -1, -4));
        Assert.Equal(new Vector2(1, -2), RmlMath.Lerp(0.5f, Vector2.Zero, new Vector2(2, -4)));
        Assert.Equal(new Vector3(1, -2, 3), RmlMath.Lerp(0.5f, Vector3.Zero, new Vector3(2, -4, 6)));
        Assert.Equal(new Vector4(1, -2, 3, -4), RmlMath.Lerp(0.5f, Vector4.Zero, new Vector4(2, -4, 6, -8)));
        Assert.Equal(new RmlColorF(0.25f, 0.5f, 0.75f, 1),
            RmlMath.Lerp(0.5f, new RmlColorF(0, 0, 0, 1), new RmlColorF(0.5f, 1, 1.5f, 1)));
        Assert.Equal(new RmlColor(128, 1, 2, 128),
            RmlMath.RoundedLerp(0.5f, new RmlColor(0, 0, 0, 0), new RmlColor(255, 1, 3, 255)));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlMath.RoundedLerp(float.NaN, default, default));
    }

    [Fact]
    public void ScalarHelpersPreserveThresholdsAndSignedFractionalParts()
    {
        Assert.False(RmlMath.IsCloseToZero(-0.0001f));
        Assert.True(RmlMath.IsCloseToZero(-0.00009f));
        Assert.Equal(new Vector2(1, 2), RmlMath.Absolute(new Vector2(-1, -2)));
        Assert.Equal(17, RmlMath.Absolute(-17));
        Assert.Equal((-0.75f, -2f), RmlMath.DecomposeFractionalIntegral(-2.75f));
        var infinity = RmlMath.DecomposeFractionalIntegral(float.NegativeInfinity);
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(infinity.Fraction));
        Assert.Equal(float.NegativeInfinity, infinity.Integral);
        Assert.Equal(0, RmlMath.Log2(-16));
        Assert.Equal(3, RmlMath.Log2(15));
        Assert.Equal(10, RmlMath.HexToDecimal('a'));
        Assert.Equal(15, RmlMath.HexToDecimal('F'));
        Assert.Equal(9, RmlMath.HexToDecimal('9'));
        Assert.Equal(-1, RmlMath.HexToDecimal('Ａ'));
    }

    [Fact]
    public void FloatingAbsolutePreservesMagnitudeAndClearsNegativeZero()
    {
        Assert.Equal(2.75f, RmlMath.Absolute(-2.75f));
        Assert.Equal(2.75f, RmlMath.Absolute(2.75f));
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        Assert.Equal(0, BitConverter.SingleToInt32Bits(RmlMath.Absolute(negativeZero)));
        Assert.Equal(float.PositiveInfinity, RmlMath.Absolute(float.NegativeInfinity));
        Assert.True(float.IsNaN(RmlMath.Absolute(float.NaN)));
    }

    [Fact]
    public void TrigonometricHelpersUseRadiansAndNormalizeNegativeAngles()
    {
        Assert.Equal(1f, RmlMath.Cos(0));
        Assert.Equal(0f, RmlMath.ACos(1));
        Assert.Equal(0f, RmlMath.Sin(0));
        Assert.Equal(0f, RmlMath.ASin(0));
        Assert.Equal(0f, RmlMath.Tan(0));
        Assert.Equal(RmlMath.Pi / 2f, RmlMath.ATan2(1, 0));
        Assert.Equal(1f, RmlMath.Exp(0));
        Assert.Equal(3f, RmlMath.SquareRoot(9));
        Assert.Equal(RmlMath.Pi, RmlMath.DegreesToRadians(180), precision: 6);
        Assert.Equal(180f, RmlMath.RadiansToDegrees(RmlMath.Pi), precision: 4);
        Assert.Equal(RmlMath.Pi, RmlMath.NormaliseAngle(-RmlMath.Pi));
    }

    [Fact]
    public void NativeRandomHelpersHonorBoundsWithoutASession()
    {
        Assert.Equal(0f, RmlMath.RandomReal(0));
        Assert.Equal(0, RmlMath.RandomInteger(1));
        Assert.InRange(RmlMath.RandomReal(2.5f), 0f, 2.5f);
        Assert.InRange(RmlMath.RandomInteger(9), 0, 8);
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlMath.RandomReal(float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlMath.RandomReal(-1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlMath.RandomInteger(0));
    }

    [Fact]
    public void NativeRandomBoolProducesBothValuesWithoutASession()
    {
        var samples = new bool[256];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = RmlMath.RandomBool();

        Assert.Contains(false, samples);
        Assert.Contains(true, samples);
    }
}
