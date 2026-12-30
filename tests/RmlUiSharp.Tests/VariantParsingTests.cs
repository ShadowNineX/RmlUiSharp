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
    public void IntegerConversionsReadDecimalPrefixesAndRetainTheFullWidth()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseVariant(" \t+0255px", out byte channel));
        Assert.Equal(byte.MaxValue, channel);
        Assert.True(ui.TryParseVariant("-2147483648.9", out int signed));
        Assert.Equal(int.MinValue, signed);
        Assert.True(ui.TryParseVariant("0x10", out signed));
        Assert.Equal(0, signed);
        Assert.True(ui.TryParseVariant("2147483647e9", out signed));
        Assert.Equal(int.MaxValue, signed);
        Assert.True(ui.TryParseVariant("4294967295 trailing", out uint unsigned));
        Assert.Equal(uint.MaxValue, unsigned);
        Assert.True(ui.TryParseVariant("\r\n-000tail", out unsigned));
        Assert.Equal(0U, unsigned);
        Assert.True(ui.TryParseVariant("-9223372036854775808", out long minimum));
        Assert.Equal(long.MinValue, minimum);
        Assert.True(ui.TryParseVariant("+9223372036854775807", out long maximum));
        Assert.Equal(long.MaxValue, maximum);
        Assert.True(ui.TryParseVariant("18446744073709551615!", out ulong wide));
        Assert.Equal(ulong.MaxValue, wide);
    }

    [Fact]
    public void IntegerConversionsRejectMissingDigitsOverflowAndNegativeUnsignedValues()
    {
        using var ui = RmlUi.Create();
        void Reject<T>(string text) where T : struct
        {
            Assert.False(ui.TryParseVariant(text, out T value));
            Assert.Equal(default(T), value);
        }

        foreach (var text in new[] { "", " \t", "+", " - 1", "x12", ".5", "++1" })
        {
            Reject<int>(text);
            Reject<ulong>(text);
        }
        Reject<byte>("256px");
        Reject<byte>("-1");
        Reject<int>("-2147483649");
        Reject<int>("2147483648");
        Reject<uint>(" \t-1");
        Reject<uint>("4294967296");
        Reject<long>("-9223372036854775809");
        Reject<long>("9223372036854775808");
        Reject<ulong>("-18446744073709551615");
        Reject<ulong>("18446744073709551616");
        Reject<ulong>(new string('9', 4096));
        Assert.True(ui.TryParseVariant("42", out int next));
        Assert.Equal(42, next);
    }

    [Fact]
    public void EnumConversionUsesNativeDecimalPrefixesAndCheckedIntegerWidths()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseVariant(" \t-128tail", out SignedMode signed));
        Assert.Equal(SignedMode.Minimum, signed);
        Assert.True(ui.TryParseVariant("+255ms", out ByteMode small));
        Assert.Equal(ByteMode.Maximum, small);
        Assert.True(ui.TryParseVariant("0x10", out small));
        Assert.Equal(default, small);
        Assert.True(ui.TryParseVariant("9007199254740993 trailing", out WideMode wide));
        Assert.Equal(WideMode.Exact, wide);
        Assert.True(ui.TryParseVariant("9223372036854775807", out wide));
        Assert.Equal((WideMode)long.MaxValue, wide);

        Assert.False(ui.TryParseVariant("-129", out signed));
        Assert.Equal(default, signed);
        Assert.False(ui.TryParseVariant("256", out small));
        Assert.Equal(default, small);
        Assert.False(ui.TryParseVariant("-1", out small));
        Assert.Equal(default, small);
        Assert.False(ui.TryParseVariant("9223372036854775808", out wide));
        Assert.Equal(default, wide);
        Assert.False(ui.TryParseVariant("Maximum", out small));
        Assert.Equal(default, small);

        Assert.Throws<ArgumentException>(() => ui.TryParseVariant<ByteMode>("255\0x", out _));
        Assert.Throws<EncoderFallbackException>(() => ui.TryParseVariant<ByteMode>("\ud800", out _));
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ui.TryParseVariant<ByteMode>("255", out _));
    }

    private enum SignedMode : sbyte { Minimum = sbyte.MinValue }
    private enum ByteMode : byte { Maximum = byte.MaxValue }
    private enum WideMode : ulong { Exact = 9007199254740993 }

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

    [Theory]
    [InlineData("ReD", 255, 0, 0, 255)]
    [InlineData("#1234", 17, 34, 51, 68)]
    [InlineData("#12345678", 18, 52, 86, 120)]
    [InlineData("rgba(10,20,30,128)", 10, 20, 30, 128)]
    [InlineData("rgba(10,20,30,50%)", 10, 20, 30, 127)]
    [InlineData("rgba(10,20,30,0.5)", 10, 20, 30, 0)]
    [InlineData("rgb(2147483648, -2147483649, 50%)", 255, 0, 127, 255)]
    [InlineData("hsl(0,100%,50%)", 255, 0, 0, 255)]
    [InlineData("oklab(0 0 0 / 1e1000)", 0, 0, 0, 255)]
    public void ByteColorConversionUsesTheNativeRcssConverter(string text, int red, int green, int blue, int alpha)
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseVariant(text, out RmlColor color));
        Assert.Equal(new RmlColor((byte)red, (byte)green, (byte)blue, (byte)alpha), color);
        Assert.True(ui.TryParseVariant(ui.FormatVariant(color), out RmlColor roundTrip));
        Assert.Equal(color, roundTrip);
    }

    [Fact]
    public void ByteAndFloatColorConversionsKeepTheirOwnNativeSyntax()
    {
        using var ui = RmlUi.Create();
        foreach (var text in new[] { "", " red ", "RGB(255,0,0)", "#xyz", "255,0,0,255", "rgb(255,0,nan%)" })
        {
            Assert.False(ui.TryParseVariant(text, out RmlColor invalid));
            Assert.Equal(default(RmlColor), invalid);
        }

        Assert.False(ui.TryParseVariant("#ff0000", out RmlColorF invalidFloat));
        Assert.Equal(default(RmlColorF), invalidFloat);
        Assert.True(ui.TryParseVariant("1,0,0,1", out RmlColorF floatColor));
        Assert.Equal(new RmlColorF(1, 0, 0, 1), floatColor);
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
        Assert.Throws<NotSupportedException>(() => ui.TryParseVariant<sbyte>("1", out _));
        Assert.Throws<ArgumentException>(() => ui.TryParseVariant<RmlColor>("#fff\0", out _));
        Assert.Throws<ArgumentNullException>(() => ui.TryParseVariant<bool>(null!, out _));
        Assert.Throws<ArgumentException>(() => ui.TryParseVariant<double>("1\0x", out _));
        Assert.Throws<EncoderFallbackException>(() => ui.TryParseVariant<double>("\ud800", out _));
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ui.TryParseVariant<bool>("true", out _));
    }
}
