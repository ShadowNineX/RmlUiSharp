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
