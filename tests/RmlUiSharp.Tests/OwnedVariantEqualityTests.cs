using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class OwnedVariantEqualityTests
{
    [Fact]
    public void ComparesIndependentNativeListSnapshotsAfterDisposal()
    {
        RmlColorStopList stops, sameStops, changedUnits, changedColor, reorderedStops;
        RmlBoxShadowList shadows, sameShadows, changedInset, reorderedShadows, emptyShadows, sameEmptyShadows;
        using (var ui = RmlUi.Create())
        {
            var stopsProperty = ui.RegisterStyleProperty("compare-stops", "red", "color_stop_list");
            stops = Snapshot<RmlColorStopList>(ui, stopsProperty, "#ff000080 25%, blue");
            sameStops = Snapshot<RmlColorStopList>(ui, stopsProperty, "#ff000080 25%, blue");
            changedUnits = Snapshot<RmlColorStopList>(ui, stopsProperty, "#ff000080 25px, blue");
            changedColor = Snapshot<RmlColorStopList>(ui, stopsProperty, "#ff000040 25%, blue");
            reorderedStops = Snapshot<RmlColorStopList>(ui, stopsProperty, "blue, #ff000080 25%");
            shadows = Snapshot<RmlBoxShadowList>(ui, RmlPropertyId.BoxShadow, "1dp -2px #ff000080, inset 5px 6px blue");
            sameShadows = Snapshot<RmlBoxShadowList>(ui, RmlPropertyId.BoxShadow, "1dp -2px #ff000080, inset 5px 6px blue");
            changedInset = Snapshot<RmlBoxShadowList>(ui, RmlPropertyId.BoxShadow, "1dp -2px #ff000080, 5px 6px blue");
            reorderedShadows = Snapshot<RmlBoxShadowList>(ui, RmlPropertyId.BoxShadow, "inset 5px 6px blue, 1dp -2px #ff000080");
            emptyShadows = Snapshot<RmlBoxShadowList>(ui, RmlPropertyId.BoxShadow, "none");
            sameEmptyShadows = Snapshot<RmlBoxShadowList>(ui, RmlPropertyId.BoxShadow, "none");
        }

        Assert.False(object.Equals(stops, sameStops));
        Assert.False(object.Equals(shadows, sameShadows));
        Assert.True(RmlVariant.ContentEquals(stops, sameStops));
        Assert.True(RmlVariant.ContentEquals(shadows, sameShadows));
        Assert.True(RmlVariant.ContentEquals(emptyShadows, sameEmptyShadows));
        Assert.False(RmlVariant.ContentEquals(stops, changedUnits));
        Assert.False(RmlVariant.ContentEquals(stops, changedColor));
        Assert.False(RmlVariant.ContentEquals(stops, reorderedStops));
        Assert.False(RmlVariant.ContentEquals(shadows, changedInset));
        Assert.False(RmlVariant.ContentEquals(shadows, reorderedShadows));
        Assert.False(RmlVariant.ContentEquals(shadows, emptyShadows));
        Assert.False(RmlVariant.ContentEquals(stops, shadows));
    }

    [Fact]
    public void RequiresExactStorageTypesAndPreservesIntegerPrecision()
    {
        object[] ones = [true, (byte)1, (sbyte)1, 1, 1u, 1L, 1UL, 1f, 1d, "1"];
        for (int i = 0; i < ones.Length; i++)
        {
            for (int j = 0; j < ones.Length; j++)
                Assert.Equal(i == j, RmlVariant.ContentEquals(ones[i], ones[j]));
        }

        Assert.True(RmlVariant.ContentEquals(null, null));
        Assert.False(RmlVariant.ContentEquals(null, ""));
        Assert.True(RmlVariant.ContentEquals((sbyte)-128, sbyte.MinValue));
        Assert.True(RmlVariant.ContentEquals(ulong.MaxValue, ulong.MaxValue));
        Assert.False(RmlVariant.ContentEquals(ulong.MaxValue, ulong.MaxValue - 1));
        Assert.False(RmlVariant.ContentEquals(9007199254740992L, 9007199254740993L));
        Assert.True(RmlVariant.ContentEquals("départ 🛩", new string("départ 🛩".ToCharArray())));
        Assert.False(RmlVariant.ContentEquals("é", "e\u0301"));
    }

    [Fact]
    public void UsesIeeeComponentEqualityEvenForTheSameBox()
    {
        object[] nanValues =
        [
            float.NaN, double.NaN, new Vector2(1f, float.NaN), new Vector3(1f, 2f, float.NaN),
            new Vector4(1f, 2f, 3f, float.NaN), new RmlColorF(1f, 1f, 1f, float.NaN)
        ];
        foreach (var value in nanValues)
            Assert.False(RmlVariant.ContentEquals(value, value));

        Assert.True(RmlVariant.ContentEquals(-0f, 0f));
        Assert.True(RmlVariant.ContentEquals(-0d, 0d));
        Assert.True(RmlVariant.ContentEquals(float.PositiveInfinity, float.PositiveInfinity));
        Assert.False(RmlVariant.ContentEquals(double.PositiveInfinity, double.NegativeInfinity));
        Assert.True(RmlVariant.ContentEquals(new Vector2(-0f, float.NegativeInfinity), new Vector2(0f, float.NegativeInfinity)));
        Assert.False(RmlVariant.ContentEquals(new Vector3(1f, 2f, 3f), new Vector3(1f, 2f, 4f)));
        Assert.False(RmlVariant.ContentEquals(new Vector4(1f, 2f, 3f, 4f), new Vector4(1f, 2f, 3f, 5f)));
        Assert.True(RmlVariant.ContentEquals(new RmlColorF(-0f, 1f, 1f), new RmlColorF(0f, 1f, 1f)));
        Assert.False(RmlVariant.ContentEquals(new RmlColor(1, 2, 3, 4), new RmlColor(1, 2, 3, 5)));
        Assert.False(RmlVariant.ContentEquals(new RmlColor(1, 1, 1, 1), new RmlColorF(1, 1, 1, 1)));
    }

    [Fact]
    public void RejectsUnrepresentableTextAndOpaqueSnapshots()
    {
        Assert.Throws<ArgumentException>(() => RmlVariant.ContentEquals("a\0b", null));
        Assert.Throws<EncoderFallbackException>(() => RmlVariant.ContentEquals(null, "\ud800"));
        Assert.Throws<NotSupportedException>(() => RmlVariant.ContentEquals(DayOfWeek.Monday, 1));

        IReadOnlyList<RmlDecoratorDeclaration> decorators;
        using (var ui = RmlUi.Create())
            decorators = Snapshot<IReadOnlyList<RmlDecoratorDeclaration>>(ui, RmlPropertyId.Decorator, "linear-gradient(to right, red, blue)");

        Assert.Throws<NotSupportedException>(() => RmlVariant.ContentEquals(decorators, decorators));
    }

    private static T Snapshot<T>(RmlUi ui, RmlPropertyId property, string source)
    {
        Assert.True(ui.TryParseProperty(property, source, out var parsed));
        using (parsed)
            return Assert.IsAssignableFrom<T>(parsed.Value.Value);
    }
}
