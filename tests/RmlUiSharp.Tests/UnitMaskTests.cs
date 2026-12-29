namespace RmlUiSharp.Tests;

public sealed class UnitMaskTests
{
    [Theory]
    [InlineData(RmlUnit.PhysicalLength, 0x3e000)]
    [InlineData(RmlUnit.Length, 0x3fbc0)]
    [InlineData(RmlUnit.LengthOrPercent, 0x3fbe0)]
    [InlineData(RmlUnit.NumberOrPercent, 0x30)]
    [InlineData(RmlUnit.NumberOrLengthOrPercent, 0x3fbf0)]
    [InlineData(RmlUnit.DensityScalableLength, 0x3e080)]
    [InlineData(RmlUnit.Angle, 0xc0000)]
    [InlineData(RmlUnit.Numeric, 0xffff0)]
    public void UnitMasksUseThePinnedBitPatterns(RmlUnit mask, int expected)
    {
        Assert.Equal(expected, (int)mask);
        Assert.True(mask.Any());
    }

    [Fact]
    public void UnitMasksMatchByIntersectionAndParserValuesRequireOneUnit()
    {
        var candidates = RmlUnit.Percent | RmlUnit.Pt | RmlUnit.Vw;
        Assert.Equal(RmlUnit.Pt | RmlUnit.Vw, candidates & RmlUnit.Length);
        Assert.False((candidates & RmlUnit.Angle).Any());
        Assert.False(RmlUnit.Unknown.Any());
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlParserValue.FromNumber(10, candidates));
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlParserValue.FromNumber(10, RmlUnit.Numeric));
    }
}
