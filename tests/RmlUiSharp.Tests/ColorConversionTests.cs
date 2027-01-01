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
