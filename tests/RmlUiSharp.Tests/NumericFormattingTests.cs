using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class NumericFormattingTests
{
    [Fact]
    public void UnitFormattingDistinguishesTheEmptyNumericSuffixFromFallback()
    {
        using var ui = RmlUi.Create();
        (RmlUnit Unit, string Suffix)[] units = [
            (RmlUnit.Number, ""), (RmlUnit.Percent, "%"), (RmlUnit.Px, "px"), (RmlUnit.Dp, "dp"),
            (RmlUnit.Vw, "vw"), (RmlUnit.Vh, "vh"), (RmlUnit.X, "x"), (RmlUnit.Em, "em"),
            (RmlUnit.Rem, "rem"), (RmlUnit.Inch, "in"), (RmlUnit.Cm, "cm"), (RmlUnit.Mm, "mm"),
            (RmlUnit.Pt, "pt"), (RmlUnit.Pc, "pc"), (RmlUnit.Deg, "deg"), (RmlUnit.Rad, "rad")
        ];
        foreach (var (unit, suffix) in units)
            Assert.Equal(suffix, ui.FormatUnit(unit, "unknown"));
        Assert.Equal("", ui.FormatUnit(RmlUnit.Unknown));
        foreach (var unit in new[] { RmlUnit.Unknown, RmlUnit.Keyword, RmlUnit.Angle, RmlUnit.Numeric, (RmlUnit)(-1) })
            Assert.Equal("不明 🚀", ui.FormatUnit(unit, "不明 🚀"));
    }

    [Fact]
    public void StandalonePropertyFormattingCombinesNativeRoundingAndUnitSuffixes()
    {
        using var ui = RmlUi.Create();
        Assert.Equal("0", ui.FormatNumericValue(default));
        Assert.Equal("2.5", ui.FormatNumericValue(new(2.5f, RmlUnit.Unknown)));
        Assert.Equal("3", ui.FormatNumericValue(new(3, RmlUnit.Number)));
        Assert.Equal("12.5%", ui.FormatNumericValue(new(12.5f, RmlUnit.Percent)));
        Assert.Equal("-3.126rem", ui.FormatNumericValue(new(-3.1256f, RmlUnit.Rem)));
        Assert.Equal("0px", ui.FormatNumericValue(new(0, RmlUnit.Px)));
        Assert.Equal("2x", ui.FormatNumericValue(new(2, RmlUnit.X)));
        Assert.Equal("90deg", ui.FormatNumericValue(new(90, RmlUnit.Deg)));
    }

    [Fact]
    public void InvalidNumericPropertiesAndMalformedFallbacksAreRejected()
    {
        using var ui = RmlUi.Create();
        Assert.Throws<ArgumentNullException>(() => ui.FormatUnit(RmlUnit.Unknown, null!));
        Assert.Throws<ArgumentException>(() => ui.FormatUnit(RmlUnit.Unknown, "x\0y"));
        Assert.Throws<EncoderFallbackException>(() => ui.FormatUnit(RmlUnit.Unknown, "\ud800"));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.FormatNumericValue(new(float.NaN, RmlUnit.Px)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.FormatNumericValue(new(1, RmlUnit.Color)));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.FormatNumericValue(new(1, RmlUnit.Px | RmlUnit.Dp)));
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ui.FormatUnit(RmlUnit.Px));
        Assert.Throws<ObjectDisposedException>(() => ui.FormatNumericValue(default));
    }
}
