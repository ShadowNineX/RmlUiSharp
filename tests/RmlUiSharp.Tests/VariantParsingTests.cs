using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class VariantParsingTests
{
    [Fact]
    public void BooleanConversionDistinguishesFalseFromFailureWithoutTrimming()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseVariant("TrUe", out bool flag));
        Assert.True(flag);
        Assert.True(ui.TryParseVariant("1", out flag));
        Assert.True(flag);
        Assert.True(ui.TryParseVariant("FALSE", out flag));
        Assert.False(flag);
        Assert.True(ui.TryParseVariant("0", out flag));
        Assert.False(flag);
        foreach (var text in new[] { " true", "true ", "2", "", "yes" })
        {
            Assert.False(ui.TryParseVariant(text, out flag));
            Assert.False(flag);
        }
    }

    [Fact]
    public void FloatingConversionKeepsNativePrefixAndMissingNumberSemantics()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseVariant("  -1.25e1px", out float single));
        Assert.Equal(-12.5f, single);
        Assert.True(ui.TryParseVariant("no number", out single));
        Assert.Equal(0f, single);
        Assert.True(ui.TryParseVariant("", out double wide));
        Assert.Equal(0d, wide);
        Assert.True(ui.TryParseVariant("9007199254740991 trailing", out wide));
        Assert.Equal(9007199254740991d, wide);
        Assert.True(ui.TryParseVariant("1e39", out wide));
        Assert.True(wide > float.MaxValue);
        Assert.True(ui.TryParseVariant("4.9406564584124654e-324", out wide));
        Assert.Equal(double.Epsilon, wide);
        Assert.True(ui.TryParseVariant("1e-9999", out single));
        Assert.Equal(0f, single);
    }

    [Fact]
    public void VectorAndColorConversionChecksOnlyTheConsumedNativeFields()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseVariant("1px, -2, 1e9999", out Vector2 pair));
        Assert.Equal(new Vector2(1, -2), pair);
        Assert.True(ui.TryParseVariant("1,,bad", out Vector3 triple));
        Assert.Equal(new Vector3(1, 0, 0), triple);
        Assert.True(ui.TryParseVariant("'1,7', 2, 3, 4", out Vector4 quad));
        Assert.Equal(new Vector4(1, 2, 3, 4), quad);
        Assert.True(ui.TryParseVariant("2, -1, .5, 1", out RmlColorF color));
        Assert.Equal(new RmlColorF(2, -1, .5f, 1), color);
        Assert.False(ui.TryParseVariant("1,2,", out triple));
        Assert.Equal(Vector3.Zero, triple);
        Assert.False(ui.TryParseVariant("1,2,3", out color));
        Assert.Equal(default(RmlColorF), color);
    }

    [Fact]
    public void RangeFailuresDoNotExposePartialValuesOrAffectSubsequentCalls()
    {
        using var ui = RmlUi.Create();
        foreach (var text in new[] { "1e9999", "-1e9999", "NaN", "Infinity" })
        {
            Assert.False(ui.TryParseVariant(text, out double result));
            Assert.Equal(0d, result);
        }
        Assert.False(ui.TryParseVariant("-1e39tail", out float single));
        Assert.Equal(0f, single);
        Assert.False(ui.TryParseVariant("1,2,3,1e39", out Vector4 quad));
        Assert.Equal(Vector4.Zero, quad);
        Assert.False(ui.TryParseVariant("1,2,NaN,4", out RmlColorF color));
        Assert.Equal(default(RmlColorF), color);
        Assert.True(ui.TryParseVariant("3", out single));
        Assert.Equal(3f, single);
    }

    [Fact]
    public void UnsupportedTypesAndInvalidTextFailBeforeNativeConversion()
    {
        using var ui = RmlUi.Create();
        Assert.Throws<NotSupportedException>(() => ui.TryParseVariant<int>("1", out _));
        Assert.Throws<NotSupportedException>(() => ui.TryParseVariant<RmlColor>("#fff", out _));
        Assert.Throws<ArgumentNullException>(() => ui.TryParseVariant<bool>(null!, out _));
        Assert.Throws<ArgumentException>(() => ui.TryParseVariant<double>("1\0x", out _));
        Assert.Throws<EncoderFallbackException>(() => ui.TryParseVariant<double>("\ud800", out _));
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ui.TryParseVariant<bool>("true", out _));
    }
}
