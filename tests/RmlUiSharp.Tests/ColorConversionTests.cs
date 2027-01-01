namespace RmlUiSharp.Tests;

public sealed class ColorConversionTests
{
    [Fact]
    public void GrayscaleConstructorsCopyTheChannelsAndDefaultToFullOpacity()
    {
        Assert.Equal(new RmlColor(42, 42, 42, 255), new RmlColor(42));
        Assert.Equal(new RmlColor(42, 42, 42, 32), new RmlColor(42, 32));
        Assert.Equal(new RmlColorF(0.25f, 0.25f, 0.25f, 1), new RmlColorF(0.25f));
        Assert.Equal(new RmlColorF(0.25f, 0.25f, 0.25f, 0.5f), new RmlColorF(0.25f, 0.5f));
    }

    [Fact]
    public void ByteAdditionAndSubtractionWrapAllFourChannels()
    {
        var left = new RmlColor(250, 1, 150, 0);
        var right = new RmlColor(10, 200, 150, 255);

        Assert.Equal(new RmlColor(4, 201, 44, 255), left.AddWrapping(right));
        Assert.Equal(new RmlColor(240, 57, 0, 1), left.SubtractWrapping(right));
    }

    [Fact]
    public void CheckedByteScalingTruncatesEveryRepresentableChannel()
    {
        var color = new RmlColor(255, 170, 3, 5);
        Assert.Equal(new RmlColor(127, 85, 1, 2), color.MultiplyChecked(0.5f));
        Assert.Equal(new RmlColor(127, 85, 1, 2), color.DivideChecked(2));
        Assert.Equal(color, color.MultiplyChecked(1.002f));
        Assert.Equal(default(RmlColor), color.MultiplyChecked(-0.002f));
        Assert.Equal(default(RmlColor), color.DivideChecked(float.PositiveInfinity));
    }

    [Fact]
    public void CheckedByteDirectDivisionKeepsChannelQuotientsDistinctFromReciprocalScaling()
    {
        var color = new RmlColor(41, 82, 0, 41);
        Assert.Equal(new RmlColor(1, 2, 0, 1), color.DivideChecked(41));
        Assert.Equal(new RmlColor(0, 1, 0, 0), color.MultiplyChecked(1f / 41));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(2f)]
    [InlineData(-1f)]
    public void CheckedByteMultiplicationRejectsNonfiniteOrOutOfRangeChannels(float scalar) =>
        Assert.Throws<OverflowException>(() => new RmlColor(0, 0, 0, 255).MultiplyChecked(scalar));

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(-1f)]
    public void CheckedByteDivisionRejectsNonfiniteOrOutOfRangeChannels(float scalar) =>
        Assert.Throws<OverflowException>(() => new RmlColor(0, 0, 0, 255).DivideChecked(scalar));

    [Fact]
    public void FloatArithmeticUsesAllChannelsInOrderWithoutClamping()
    {
        var left = new RmlColorF(.25f, -2, 3, .75f);
        var right = new RmlColorF(2, .5f, -5, .5f);

        Assert.Equal(new RmlColorF(2.25f, -1.5f, -2, 1.25f), left + right);
        Assert.Equal(new RmlColorF(-1.75f, -2.5f, 8, .25f), left - right);
        Assert.Equal(new RmlColorF(-.5f, 4, -6, -1.5f), left * -2);
        Assert.Equal(new RmlColorF(-.125f, 1, -1.5f, -.375f), left / -2);
    }

    [Fact]
    public void FloatDivisionPreservesFiniteQuotientsWhenTheReciprocalWouldOverflow()
    {
        var color = new RmlColorF(float.Epsilon, -float.Epsilon, 0, 2 * float.Epsilon);
        Assert.Equal(new RmlColorF(1, -1, 0, 2), color / float.Epsilon);
        color /= float.Epsilon;
        Assert.Equal(new RmlColorF(1, -1, 0, 2), color);
    }

    [Fact]
    public void FloatDivisionBySignedZeroUsesFloatingPointSemantics()
    {
        var result = new RmlColorF(1, -1, 0, .5f) / -0f;
        Assert.Equal(float.NegativeInfinity, result.Red);
        Assert.Equal(float.PositiveInfinity, result.Green);
        Assert.True(float.IsNaN(result.Blue));
        Assert.Equal(float.NegativeInfinity, result.Alpha);
    }

    [Fact]
    public void ByteConversionsTruncateLikeRmlUi()
    {
        var color = new RmlColor(255, 128, 1, 128);
        var vertex = color.ToPremultiplied();
        Assert.Equal(new RmlColor(128, 64, 0, 128), vertex);
        Assert.Equal(new RmlColor(255, 127, 0, 128), vertex.ToNonPremultiplied());
        Assert.Equal(default(RmlColor), new RmlColor(200, 30, 40, 0).ToNonPremultiplied());
    }

    [Fact]
    public void FractionalAlphaSurvivesUntilEachChannelIsConverted()
    {
        var color = new RmlColor(254, 170, 255, 3);
        Assert.Equal(new RmlColor(1, 1, 1, 1), color.ToPremultiplied(0.5f));
        Assert.Equal(default(RmlColor), color.ToPremultiplied(0));
        Assert.Equal(color.ToPremultiplied(), color.ToPremultiplied(1));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    public void InvalidOpacityIsRejected(float opacity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => default(RmlColor).ToPremultiplied(opacity));
}
