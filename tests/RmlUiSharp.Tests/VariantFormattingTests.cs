using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class VariantFormattingTests
{
    [Fact]
    public void ScalarFormattingPreservesIntegerWidthsAndNativeCharacterAndFloatRules()
    {
        using var ui = RmlUi.Create();
        Assert.Equal("1", ui.FormatVariant(true));
        Assert.Equal("0", ui.FormatVariant(false));
        Assert.Equal("255", ui.FormatVariant(byte.MaxValue));
        Assert.Equal("A", ui.FormatVariant((sbyte)65));
        Assert.Equal("\u007f", ui.FormatVariant(sbyte.MaxValue));
        Assert.Equal("-2147483648", ui.FormatVariant(int.MinValue));
        Assert.Equal("4294967295", ui.FormatVariant(uint.MaxValue));
        Assert.Equal("-9223372036854775808", ui.FormatVariant(long.MinValue));
        Assert.Equal("18446744073709551615", ui.FormatVariant(ulong.MaxValue));
        Assert.Equal("-1.25", ui.FormatVariant(-1.25f));
        Assert.Equal("1.235", ui.FormatVariant(1.2346d));
        Assert.Equal("42", ui.FormatVariant(42d));
        Assert.Equal("", ui.FormatVariant(""));
        Assert.Equal("  航空 🚀  ", ui.FormatVariant("  航空 🚀  "));
    }

    [Fact]
    public void VectorAndColorFormattingUsesNativeSeparatorsAndHexAlphaRules()
    {
        using var ui = RmlUi.Create();
        Assert.Equal("1.5, -2", ui.FormatVariant(new Vector2(1.5f, -2)));
        Assert.Equal("0, 1, 2", ui.FormatVariant(new Vector3(0, 1, 2)));
        Assert.Equal("3, 2, 1, 0.125", ui.FormatVariant(new Vector4(3, 2, 1, .125f)));
        Assert.Equal("2, -1, 0.5, 1", ui.FormatVariant(new RmlColorF(2, -1, .5f)));
        Assert.Equal("#01abff", ui.FormatVariant(new RmlColor(1, 171, 255)));
        Assert.Equal("#01abff08", ui.FormatVariant(new RmlColor(1, 171, 255, 8)));
    }

    [Fact]
    public void DecorationFormattingRestoresStraightColorsAndRespectsOptionalUnits()
    {
        using var ui = RmlUi.Create();
        var (stops, shadows) = Decorations();
        Assert.Equal("#ff000080 25%, #0000ff, #00000000", ui.FormatVariant(stops));
        Assert.Equal("#00ff0080 2dp -3px 0.5em 4px inset, #010203 0 2px", ui.FormatVariant(shadows));
        Assert.Equal("", ui.FormatVariant(new RmlColorStopList([])));
        Assert.Equal("", ui.FormatVariant(new RmlBoxShadowList([])));
    }

    [Fact]
    public void OwnedDecorationListsFormatWithoutASession()
    {
        var (stops, shadows) = Decorations();
        Assert.True(RmlVariant.TryConvert(stops, out string? stopText));
        Assert.True(RmlVariant.TryConvert(shadows, out string? shadowText));
        Assert.Equal("#ff000080 25%, #0000ff, #00000000", stopText);
        Assert.Equal("#00ff0080 2dp -3px 0.5em 4px inset, #010203 0 2px", shadowText);
        Assert.True(RmlVariant.TryConvert(new RmlColorStopList([]), out string? emptyStops));
        Assert.True(RmlVariant.TryConvert(new RmlBoxShadowList([]), out string? emptyShadows));
        Assert.Equal("", emptyStops);
        Assert.Equal("", emptyShadows);

        Assert.True(RmlVariant.TryConvert(stops, out RmlColorStopList? sameStops));
        Assert.Same(stops, sameStops);
        Assert.False(RmlVariant.TryConvert(shadows, out RmlColorStopList? _));
        Assert.False(RmlVariant.TryConvert(stopText, out RmlColorStopList? _));
        Assert.False(RmlVariant.TryConvert(shadowText, out RmlBoxShadowList? _));
        Assert.False(RmlVariant.TryConvert(stops, out int _));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlColorStopList([new(new(float.NaN, RmlUnit.Unknown), default)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlBoxShadowList([new(default, default, default, default,
            new(float.PositiveInfinity, RmlUnit.Px))]));
    }

    [Fact]
    public void OwnedDecorationEventValuesFormatDuringDispatchAndAfterShutdown()
    {
        var (stops, shadows) = Decorations();
        RmlEvent snapshot = default;
        string expectedStops;
        string expectedShadows;
        using (var ui = RmlUi.Create())
        {
            expectedStops = ui.FormatVariant(stops);
            expectedShadows = ui.FormatVariant(shadows);
            using var context = ui.CreateContext("owned-decoration-event", 100, 50);
            using var document = context.LoadDocumentFromMemory("<rml><body><button id='target'/></body></rml>");
            var target = document["target"];
            using var listener = target.Intercept("decoration", data =>
            {
                Assert.Throws<InvalidOperationException>(() => ui.FormatVariant(stops));
                Assert.NotSame(stops, data.Parameters["stops"]);
                Assert.NotSame(shadows, data.Parameters["shadows"]);
                Assert.Equal(expectedStops, data.GetConvertedParameter("stops", "missing"));
                Assert.Equal(expectedShadows, data.GetConvertedParameter("shadows", "missing"));
                snapshot = data;
                return RmlEventPropagation.Continue;
            });
            Assert.True(target.DispatchEvent("decoration", new Dictionary<string, object?> { ["stops"] = stops, ["shadows"] = shadows }));
        }

        Assert.Equal(expectedStops, snapshot.GetConvertedParameter("stops", "missing"));
        Assert.Equal(expectedShadows, snapshot.GetConvertedParameter("shadows", "missing"));
    }

    private static (RmlColorStopList Stops, RmlBoxShadowList Shadows) Decorations() =>
        (new([
            new(new(25, RmlUnit.Percent), new(128, 0, 0, 128)),
            new(default, new(0, 0, 255)),
            new(new(3, RmlUnit.Rad), default)
        ]), new([
            new(new(0, 128, 0, 128), new(2, RmlUnit.Dp), new(-3, RmlUnit.Px), new(.5f, RmlUnit.Em), new(4, RmlUnit.Px), true),
            new(new(1, 2, 3), new(0, RmlUnit.Number), new(2, RmlUnit.Px), default, default)
        ]));

    [Fact]
    public void InvalidInputCannotTruncateTextOrPoisonTheNextCall()
    {
        using var ui = RmlUi.Create();
        Assert.Throws<ArgumentNullException>(() => ui.FormatVariant(null!));
        Assert.Throws<ArgumentException>(() => ui.FormatVariant("left\0right"));
        Assert.Throws<EncoderFallbackException>(() => ui.FormatVariant("\ud800"));
        object[] invalid = [(sbyte)0, (sbyte)-1, double.PositiveInfinity, float.NaN,
            new Vector2(0, float.NaN), new Vector3(0, 1, float.NegativeInfinity),
            new Vector4(1, 2, 3, float.NaN), new RmlColorF(0, 0, float.NaN)];
        foreach (var value in invalid)
            Assert.Throws<ArgumentOutOfRangeException>(() => ui.FormatVariant(value));
        Assert.Throws<NotSupportedException>(() => ui.FormatVariant(1m));
        Assert.Equal("ok", ui.FormatVariant("ok"));
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ui.FormatVariant("after disposal"));
    }
}
