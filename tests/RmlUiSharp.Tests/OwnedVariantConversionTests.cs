using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class OwnedVariantConversionTests
{
    [Fact]
    public void EventConversionsMatchNativeTextRulesDuringDispatchAndAfterShutdown()
    {
        const string point = "'1,7', 2, 3, 4 trailing";
        RmlEvent snapshot;
        using (var ui = RmlUi.Create())
        {
            using var context = ui.CreateContext("variant-event", 160, 100);
            using var document = context.LoadDocumentFromMemory("<rml><body><button id='target'/></body></rml>");
            ui.RegisterEventType("variant", interruptible: true, bubbles: true);
            var button = document["target"];
            Assert.True(ui.TryParseVariant(point, out Vector4 nativePoint));
            var nativeVectorText = ui.FormatVariant(new Vector2(1.2346f, -2f));
            RmlEvent observed = default;
            using var listener = button.Intercept("variant", e =>
            {
                Assert.Throws<InvalidOperationException>(() => ui.TryParseVariant(point, out Vector4 _));
                Assert.Equal(nativePoint, e.GetConvertedParameter("point", Vector4.Zero));
                Assert.Equal(nativeVectorText, e.GetConvertedParameter("vector", "missing"));
                Assert.Equal(9007199254740993L, e.GetConvertedParameter("wide", 0L));
                Assert.Equal(0L, e.GetParameter("wide", 0L));
                Assert.Equal(Vector4.Zero, e.GetParameter("point", Vector4.Zero));
                Assert.Equal(-1, e.GetConvertedParameter("overflow", -1));
                Assert.Equal(0d, e.GetConvertedParameter("junk", -1d));
                observed = e;
                return RmlEventPropagation.Continue;
            });

            Assert.True(button.DispatchEvent("variant", new Dictionary<string, object?>
            {
                ["point"] = point,
                ["vector"] = new Vector2(1.2346f, -2f),
                ["wide"] = "9007199254740993 trailing",
                ["overflow"] = "2147483648",
                ["junk"] = "no number"
            }));
            snapshot = observed;
        }

        Assert.Equal(new Vector4(1, 2, 3, 4), snapshot.GetConvertedParameter("point", Vector4.Zero));
        Assert.Equal("1.235, -2", snapshot.GetConvertedParameter("vector", "missing"));
        Assert.Equal(9007199254740993L, snapshot.GetConvertedParameter("wide", 0L));
        Assert.Equal(17, snapshot.GetConvertedParameter("absent", 17));
    }

    [Fact]
    public void StandaloneConversionsKeepFullIntegerPrecisionAndRejectLossyRanges()
    {
        Assert.True(RmlVariant.TryConvert(" \t+0255px", out byte channel));
        Assert.Equal(byte.MaxValue, channel);
        Assert.True(RmlVariant.TryConvert("18446744073709551615!", out ulong big));
        Assert.Equal(ulong.MaxValue, big);
        Assert.True(RmlVariant.TryConvert(big, out string? formatted));
        Assert.Equal("18446744073709551615", formatted);
        Assert.True(RmlVariant.TryConvert("TrUe", out bool flag));
        Assert.True(flag);
        Assert.True(RmlVariant.TryConvert(-12.75d, out int truncated));
        Assert.Equal(-12, truncated);
        Assert.True(RmlVariant.TryConvert("1,,bad", out Vector3 vector));
        Assert.Equal(new Vector3(1, 0, 0), vector);

        Assert.False(RmlVariant.TryConvert("256", out channel));
        Assert.False(RmlVariant.TryConvert("-1", out uint _));
        Assert.False(RmlVariant.TryConvert(big, out long _));
        Assert.False(RmlVariant.TryConvert(-1L, out ulong _));
        Assert.False(RmlVariant.TryConvert(double.MaxValue, out float _));
        Assert.False(RmlVariant.TryConvert("1,2,1e39", out vector));
        Assert.False(RmlVariant.TryConvert("1,2,", out vector));
        Assert.False(RmlVariant.TryConvert(double.NaN, out bool _));
        Assert.False(RmlVariant.TryConvert(new Vector2(float.PositiveInfinity, 0), out string? _));
        Assert.False(RmlVariant.TryConvert("12\0x", out int _));
        Assert.False(RmlVariant.TryConvert("\ud800", out string? _));
        Assert.False(RmlVariant.TryConvert(new Vector3(1, 2, 3), out Vector2 _));
        Assert.False(RmlVariant.TryConvert(1, out byte _));
        Assert.Throws<NotSupportedException>(() => RmlVariant.TryConvert("1", out decimal _));
    }
}
