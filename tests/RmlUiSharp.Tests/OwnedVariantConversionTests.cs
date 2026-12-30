using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class OwnedVariantConversionTests
{
    private enum SignedCode : sbyte { None, Minimum = sbyte.MinValue }
    private enum SignedShortCode : short { Minimum = short.MinValue }
    private enum UnsignedShortCode : ushort { Maximum = ushort.MaxValue }
    private enum SignedIntCode { Minimum = int.MinValue }
    private enum UnsignedIntCode : uint { Maximum = uint.MaxValue }
    private enum SignedWideCode : long { Minimum = long.MinValue, Maximum = long.MaxValue }
    private enum WideCode : ulong { None, LargestConvertible = long.MaxValue }
    [Flags]
    private enum UnsignedFlags : uint { First = 1 }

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

    [Fact]
    public void BoxedEnumsConvertAsExactSignedIntegerVariants()
    {
        object signed = SignedCode.Minimum;
        Assert.True(RmlVariant.TryConvert(signed, out long minimum));
        Assert.Equal((long)sbyte.MinValue, minimum);
        Assert.False(RmlVariant.TryConvert(signed, out uint _));
        Assert.True(RmlVariant.TryConvert(signed, out SignedShortCode narrowed));
        Assert.Equal((SignedShortCode)sbyte.MinValue, narrowed);

        var unnamed = UnsignedFlags.First | (UnsignedFlags)(1U << 31);
        Assert.True(RmlVariant.TryConvert(unnamed, out long flags));
        Assert.Equal(2_147_483_649L, flags);
        Assert.True(RmlVariant.TryConvert(unnamed, out string? text));
        Assert.Equal("2147483649", text);
        Assert.True(RmlVariant.TryConvert(unnamed, out UnsignedIntCode unnamedDestination));
        Assert.Equal((UnsignedIntCode)2_147_483_649U, unnamedDestination);

        Assert.True(RmlVariant.TryConvert(SignedWideCode.Minimum, out long signedMin));
        Assert.Equal(long.MinValue, signedMin);
        Assert.True(RmlVariant.TryConvert(SignedWideCode.Maximum, out long signedMax));
        Assert.Equal(long.MaxValue, signedMax);
        Assert.True(RmlVariant.TryConvert(WideCode.LargestConvertible, out long wide));
        Assert.Equal(long.MaxValue, wide);
    }

    [Fact]
    public void BoxedEnumConversionRejectsOversizeSourcesAndDestinations()
    {
        object outside = (WideCode)((ulong)long.MaxValue + 1);
        Assert.False(RmlVariant.TryConvert(outside, out long signed));
        Assert.Equal(0L, signed);
        Assert.False(RmlVariant.TryConvert(outside, out ulong unsigned));
        Assert.Equal(0UL, unsigned);
        Assert.False(RmlVariant.TryConvert(outside, out WideCode enumResult));
        Assert.Equal(WideCode.None, enumResult);
        Assert.False(RmlVariant.TryConvert(outside, out string? formatted));
        Assert.Null(formatted);

        Assert.False(RmlVariant.TryConvert(UnsignedIntCode.Maximum, out SignedCode narrow));
        Assert.Equal(SignedCode.None, narrow);
        Assert.True(RmlVariant.TryConvert(ulong.MaxValue, out unsigned));
        Assert.Equal(ulong.MaxValue, unsigned);
    }

    [Fact]
    public void EventVariantEnumsConvertThroughACheckedSignedIntegralValue()
    {
        const string keyParameter = "key_identifier";
        RmlEvent snapshot;
        using (var ui = RmlUi.Create())
        {
            using var context = ui.CreateContext("variant-enum", 160, 100);
            using var document = context.LoadDocumentFromMemory("<rml><body><button id='target'/></body></rml>");
            var button = document["target"];
            RmlEvent observed = default;
            using var listener = button.Intercept("variant-enum", e =>
            {
                Assert.Equal(RmlKey.A, e.GetConvertedParameter(keyParameter, RmlKey.Unknown));
                Assert.Equal(SignedCode.Minimum, e.GetConvertedParameter("signed", SignedCode.None));
                Assert.Equal(RmlKey.Unknown, e.GetConvertedParameter("overflow", RmlKey.Unknown));
                Assert.Throws<NotSupportedException>(() => e.GetParameter(keyParameter, RmlKey.Unknown));
                observed = e;
                return RmlEventPropagation.Continue;
            });
            Assert.True(button.DispatchEvent("variant-enum", new Dictionary<string, object?>
            {
                [keyParameter] = (int)RmlKey.A,
                ["signed"] = "-128 trailing",
                ["overflow"] = 256
            }));
            snapshot = observed;
        }

        Assert.Equal(SignedCode.Minimum, snapshot.GetConvertedParameter("signed", SignedCode.None));
        Assert.True(RmlVariant.TryConvert(long.MaxValue, out WideCode wide));
        Assert.Equal(WideCode.LargestConvertible, wide);
        Assert.False(RmlVariant.TryConvert(ulong.MaxValue, out wide));
        Assert.Equal(WideCode.None, wide);
        Assert.False(RmlVariant.TryConvert(-1L, out WideCode _));
        Assert.True(RmlVariant.TryConvert(255, out RmlKey unnamed));
        Assert.Equal((RmlKey)255, unnamed);
    }

    [Fact]
    public void StandaloneEnumReadsRespectEveryUnderlyingIntegerWidth()
    {
        Assert.True(RmlVariant.TryConvert((int)short.MinValue, out SignedShortCode signed16));
        Assert.Equal(SignedShortCode.Minimum, signed16);
        Assert.False(RmlVariant.TryConvert((int)short.MinValue - 1, out signed16));
        Assert.True(RmlVariant.TryConvert((int)ushort.MaxValue, out UnsignedShortCode unsigned16));
        Assert.Equal(UnsignedShortCode.Maximum, unsigned16);
        Assert.False(RmlVariant.TryConvert((int)ushort.MaxValue + 1, out unsigned16));
        Assert.True(RmlVariant.TryConvert(int.MinValue, out SignedIntCode signed32));
        Assert.Equal(SignedIntCode.Minimum, signed32);
        Assert.False(RmlVariant.TryConvert((long)int.MinValue - 1, out signed32));
        Assert.True(RmlVariant.TryConvert(uint.MaxValue, out UnsignedIntCode unsigned32));
        Assert.Equal(UnsignedIntCode.Maximum, unsigned32);
        Assert.False(RmlVariant.TryConvert((long)uint.MaxValue + 1, out unsigned32));
        Assert.True(RmlVariant.TryConvert(long.MinValue, out SignedWideCode signed64));
        Assert.Equal(SignedWideCode.Minimum, signed64);
    }

    [Fact]
    public void ExactColorAndDecorationSnapshotsSurviveDeferredDeliveryAndShutdown()
    {
        const string colorParameter = "color";
        const string stopParameter = "stops";
        const string shadowParameter = "shadows";
        var fallback = new RmlColor(0, 0, 0);
        var expectedColor = new RmlColor(255, 0, 0);
        var expectedStop = new RmlStyleColorStop(new(25, RmlUnit.Percent), expectedColor);
        var expectedShadow = new RmlBoxShadow(expectedColor, new(1, RmlUnit.Px), new(2, RmlUnit.Px), default, default);
        RmlEvent snapshot;
        using (var ui = RmlUi.Create())
        {
            using var context = ui.CreateContext("variant-color", 160, 100);
            using var document = context.LoadDocumentFromMemory("<rml><body><button id='target'/></body></rml>");
            var button = document["target"];
            RmlEvent observed = default;
            using var listener = button.Subscribe("variant-color", e =>
            {
                Assert.Equal(fallback, e.GetConvertedParameter(colorParameter, fallback));
                var name = e.GetConvertedParameter(colorParameter, "missing");
                Assert.True(ui.TryParseVariant(name, out RmlColor color));
                Assert.Equal(expectedColor, color);
                Assert.Equal("#ff0000", ui.FormatVariant(color));
                Assert.Equal(color, e.GetConvertedParameter("typed-color", fallback));
                observed = e;
            });
            Assert.True(button.DispatchEvent("variant-color", new Dictionary<string, object?>
            {
                [colorParameter] = "ReD",
                ["typed-color"] = expectedColor,
                [stopParameter] = new RmlColorStopList([expectedStop]),
                [shadowParameter] = new RmlBoxShadowList([expectedShadow])
            }));
            snapshot = observed;
        }

        var emptyStops = new RmlColorStopList([]);
        var emptyShadows = new RmlBoxShadowList([]);
        Assert.Equal(expectedStop, Assert.Single(snapshot.GetConvertedParameter(stopParameter, emptyStops)));
        Assert.Equal(expectedShadow, Assert.Single(snapshot.GetConvertedParameter(shadowParameter, emptyShadows)));
        Assert.Same(emptyShadows, snapshot.GetConvertedParameter(stopParameter, emptyShadows));
        Assert.Same(emptyStops, snapshot.GetConvertedParameter(colorParameter, emptyStops));
    }
}
