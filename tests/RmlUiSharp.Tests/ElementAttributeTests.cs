using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementAttributeTests
{
    private enum WideAttribute : long { Minimum = long.MinValue, Exact = 9_007_199_254_740_993L }
    private enum UnsignedAttribute : ulong { Fallback = ulong.MaxValue }
    private enum SmallAttribute : byte { Fallback = 17 }

    [Fact]
    public void MalformedAttributeKeysCannotReadOrChangeAReplacementCharacterKey()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attribute-key-encoding", 100, 50);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];
        const string genuine = "key-\ufffd";
        const string malformed = "key-\ud800";
        element.SetAttribute(genuine, "17");

        Assert.Throws<EncoderFallbackException>(() => element.HasAttribute(malformed));
        Assert.Throws<EncoderFallbackException>(() => element.GetAttribute(malformed));
        Assert.Throws<EncoderFallbackException>(() => element.GetAttribute(malformed, -1));
        Assert.Throws<EncoderFallbackException>(() => element.SetAttribute(malformed, "changed"));
        Assert.Throws<EncoderFallbackException>(() => element.SetAttribute(malformed, 29));
        Assert.Throws<EncoderFallbackException>(() => element.RemoveAttribute(malformed));
        Assert.Throws<EncoderFallbackException>(() => element.SetAttributes(new Dictionary<string, object?>
        {
            ["unpublished"] = 1,
            [malformed] = 31
        }));

        Assert.True(element.HasAttribute(genuine));
        Assert.Equal("17", element.GetAttribute(genuine));
        Assert.Equal(17, element.GetAttribute(genuine, -1));
        Assert.False(element.HasAttribute("unpublished"));
        Assert.Null(element.GetAttribute("missing"));
        Assert.Equal(-1, element.GetAttribute("missing", -1));

        element.SetAttributes(new Dictionary<string, object?> { [genuine] = 23 });
        Assert.Equal(23, element.GetAttribute(genuine, -1));
        element.SetAttribute(genuine, "\ud800");
        Assert.Equal("\ufffd", element.GetAttribute(genuine));
        element.RemoveAttribute(genuine);
        Assert.False(element.HasAttribute(genuine));
    }

    [Fact]
    public void MalformedIdentityAttributesCannotShadowAnExistingElementOrClass()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attribute-identity-encoding", 100, 50);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target' data-owner='first'/><div id='ready-\ufffd' data-owner='second'/></body></rml>");
        var target = document["target"];

        Assert.Throws<EncoderFallbackException>(() => target.SetAttribute("id", "ready-\ud800"));
        Assert.Throws<EncoderFallbackException>(() => target.SetAttribute("class", "ready-\ud800"));
        Assert.Throws<EncoderFallbackException>(() => target.SetAttributes(new Dictionary<string, object?>
        {
            ["title"] = "Unpublished",
            ["id"] = "ready-\ud800"
        }));
        Assert.Throws<EncoderFallbackException>(() => target.SetAttributes(new Dictionary<string, object?>
        {
            ["class"] = "ready-\ud800"
        }));

        Assert.Equal("first", document["target"].GetAttribute("data-owner"));
        Assert.Equal("second", document["ready-\ufffd"].GetAttribute("data-owner"));
        Assert.False(target.HasClass("ready-\ufffd"));
        Assert.False(target.HasAttribute("title"));
        target.SetAttributes(new Dictionary<string, object?> { ["id"] = "moved-\U0001F680", ["class"] = "ready-\ufffd" });
        Assert.Equal("first", document["moved-\U0001F680"].GetAttribute("data-owner"));
        Assert.True(target.HasClass("ready-\ufffd"));
    }

    [Fact]
    public void TypedEnumsUseSignedNativeStorageAndKeepTheOriginalFallback()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attribute-enum", 100, 50);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];

        Assert.Same(element, element.SetAttribute("wide", WideAttribute.Exact));
        Assert.Equal((long)WideAttribute.Exact, element.GetAttributes()["wide"]);
        Assert.Equal(WideAttribute.Exact, element.GetAttribute("wide", WideAttribute.Minimum));
        element.SetAttribute("minimum", WideAttribute.Minimum)
            .SetAttribute("prefix", "9007199254740993ms")
            .SetAttribute("unnamed", 123)
            .SetAttribute("oversized", 256)
            .SetAttribute("too_wide", ulong.MaxValue)
            .SetAttribute("malformed", "four")
            .SetAttribute("incompatible", Vector2.One)
            .SetAttribute("nonfinite", double.NaN);

        Assert.Equal(WideAttribute.Minimum, element.GetAttribute("minimum", WideAttribute.Exact));
        Assert.Equal((long)WideAttribute.Minimum, element.GetAttributes()["minimum"]);
        Assert.Equal(WideAttribute.Exact, element.GetAttribute("prefix", WideAttribute.Minimum));
        Assert.Equal((SmallAttribute)123, element.GetAttribute("unnamed", SmallAttribute.Fallback));
        Assert.Equal(SmallAttribute.Fallback, element.GetAttribute("oversized", SmallAttribute.Fallback));
        Assert.Equal((UnsignedAttribute)(ulong)WideAttribute.Exact, element.GetAttribute("wide", UnsignedAttribute.Fallback));
        foreach (var name in new[] { "minimum", "too_wide", "malformed", "incompatible", "nonfinite", "missing" })
            Assert.Equal(UnsignedAttribute.Fallback, element.GetAttribute(name, UnsignedAttribute.Fallback));
        Assert.Throws<OverflowException>(() => element.SetAttribute("wide", UnsignedAttribute.Fallback));
        Assert.Equal(WideAttribute.Exact, element.GetAttribute("wide", WideAttribute.Minimum));
    }

    [Fact]
    public void TypedAndBulkValuesRoundTripAsIndependentSnapshots()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attributes-types", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var element = document["target"];
        var values = new Dictionary<string, object?>
        {
            ["flag"] = true, ["byte"] = (byte)250, ["sbyte"] = (sbyte)-5,
            ["int"] = -123, ["long"] = long.MinValue, ["uint"] = uint.MaxValue, ["ulong"] = ulong.MaxValue,
            ["float"] = 1.25f, ["double"] = 2.5, ["text"] = "Míles 🦊", ["empty"] = null,
            ["v2"] = new Vector2(1, 2), ["v3"] = new Vector3(3, 4, 5), ["v4"] = new Vector4(6, 7, 8, 9),
            ["color"] = new RmlColor(1, 2, 3, 4), ["colorf"] = new RmlColorF(.1f, .2f, .3f, .4f)
        };
        Assert.Same(element, element.SetAttributes(values));
        var snapshot = element.GetAttributes();
        foreach (var pair in values) Assert.Equal(pair.Value, snapshot[pair.Key]);
        Assert.Equal("target", snapshot["id"]);
        Assert.Equal(new Vector2(1, 2), element.GetAttribute("v2", Vector2.Zero));
        Assert.Equal(new Vector3(3, 4, 5), element.GetAttribute("v3", Vector3.Zero));
        Assert.Equal(new Vector4(6, 7, 8, 9), element.GetAttribute("v4", Vector4.Zero));
        Assert.Equal(new RmlColor(1, 2, 3, 4), element.GetAttribute("color", default(RmlColor)));
        Assert.Equal(new RmlColorF(.1f, .2f, .3f, .4f), element.GetAttribute("colorf", default(RmlColorF)));
        Assert.Same(element, element.SetAttribute("single_bool", true));
        element.SetAttribute("single_byte", (byte)7).SetAttribute("single_sbyte", (sbyte)-7)
            .SetAttribute("single_long", -9L).SetAttribute("single_uint", 10u).SetAttribute("single_ulong", 11UL)
            .SetAttribute("single_float", 1.5f).SetAttribute("single_double", 2.5d)
            .SetAttribute("single_v3", new Vector3(1, 2, 3)).SetAttribute("single_v4", new Vector4(1, 2, 3, 4))
            .SetAttribute("single_color", new RmlColor(10, 20, 30, 40)).SetAttribute("single_colorf", new RmlColorF(.1f, .2f, .3f, .4f));
        var singles = element.GetAttributes();
        Assert.Equal(true, singles["single_bool"]);
        Assert.Equal((byte)7, singles["single_byte"]);
        Assert.Equal((sbyte)-7, singles["single_sbyte"]);
        Assert.Equal(-9L, singles["single_long"]);
        Assert.Equal(10u, singles["single_uint"]);
        Assert.Equal(11UL, singles["single_ulong"]);
        Assert.Equal(1.5f, singles["single_float"]);
        Assert.Equal(2.5d, singles["single_double"]);
        Assert.Equal(new Vector3(1, 2, 3), singles["single_v3"]);
        Assert.Equal(new Vector4(1, 2, 3, 4), singles["single_v4"]);
        Assert.Equal(new RmlColor(10, 20, 30, 40), singles["single_color"]);
        Assert.Equal(new RmlColorF(.1f, .2f, .3f, .4f), singles["single_colorf"]);
        element.SetAttribute("int", 42).SetAttribute("v2", new Vector2(9, 8));
        element.SetAttribute("text", "changed");
        Assert.Equal(-123, snapshot["int"]);
        Assert.Equal(new Vector2(1, 2), snapshot["v2"]);
        Assert.Equal("Míles 🦊", snapshot["text"]);
        Assert.Equal(42, element.GetAttribute("int", 0));
        Assert.Equal(new Vector2(9, 8), element.GetAttribute("v2", Vector2.Zero));
        Assert.Equal("changed", element.GetAttribute("text"));
        if (snapshot is IDictionary<string, object?> dictionary)
            Assert.Throws<NotSupportedException>(() => dictionary.Add("x", 1));
    }

    [Fact]
    public void NativeConversionsAndFallbacksArePreserved()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attributes-conversion", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];
        element.SetAttribute("fraction", 3.75).SetAttribute("zero", 0).SetAttribute("number", "12rest")
            .SetAttribute("bad", "not-a-number").SetAttribute("truth", "TrUe");
        Assert.Equal(3, element.GetAttribute("fraction", -1));
        Assert.False(element.GetAttribute("zero", true));
        Assert.True(element.GetAttribute("fraction", false));
        Assert.Equal(12, element.GetAttribute("number", -1));
        Assert.Equal(19, element.GetAttribute("bad", 19));
        Assert.Equal(0d, element.GetAttribute("bad", 19d));
        Assert.True(element.GetAttribute("truth", false));
        Assert.True(element.GetAttribute("bad", true));
        Assert.Equal("fallback", element.GetAttribute("missing", "fallback"));
        Assert.Equal(new Vector2(7, 8), element.GetAttribute("fraction", new Vector2(7, 8)));
        Assert.Equal((byte)240, element.GetAttribute("missing", (byte)240));
        Assert.Equal((sbyte)-100, element.GetAttribute("missing", (sbyte)-100));
        Assert.Equal(42UL, element.GetAttribute("missing", 42UL));
        Assert.Equal(3.75f, element.GetAttribute("fraction", -1f));
        Assert.Equal(3L, element.GetAttribute("fraction", -1L));
        Assert.Equal(3u, element.GetAttribute("fraction", 5u));
        Assert.Equal(3UL, element.GetAttribute("fraction", 5UL));
    }

    [Fact]
    public void TypedAttributeReadRejectsNumericValuesOutsideTheDestinationRange()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attribute-numeric-range", 100, 50);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];
        element.SetAttribute("oversized_int", "2147483648suffix")
            .SetAttribute("oversized_unsigned", "18446744073709551616")
            .SetAttribute("negative_text", "-1")
            .SetAttribute("wide_number", ulong.MaxValue)
            .SetAttribute("huge_number", double.MaxValue)
            .SetAttribute("negative_number", -2.0);

        Assert.Equal(17, element.GetAttribute("oversized_int", 17));
        Assert.Equal(17UL, element.GetAttribute("oversized_unsigned", 17UL));
        Assert.Equal(17u, element.GetAttribute("negative_text", 17u));
        Assert.Equal(17L, element.GetAttribute("wide_number", 17L));
        Assert.Equal(17, element.GetAttribute("huge_number", 17));
        Assert.Equal(17f, element.GetAttribute("huge_number", 17f));
        Assert.Equal(17UL, element.GetAttribute("negative_number", 17UL));
        Assert.Equal(ulong.MaxValue, element.GetAttribute("wide_number", 17UL));

        element.SetAttribute("prefix", " \t+0255px")
            .SetAttribute("wide_prefix", "9007199254740993ms")
            .SetAttribute("fraction", 2147483647.9d)
            .SetAttribute("negative_fraction", -2147483648.9d)
            .SetAttribute("rounds_to_zero", -.9d);
        Assert.Equal(byte.MaxValue, element.GetAttribute("prefix", (byte)17));
        Assert.Equal(9_007_199_254_740_993UL, element.GetAttribute("wide_prefix", 17UL));
        Assert.Equal(int.MaxValue, element.GetAttribute("fraction", 17));
        Assert.Equal(int.MinValue, element.GetAttribute("negative_fraction", 17));
        Assert.Equal(0UL, element.GetAttribute("rounds_to_zero", 17UL));
    }

    [Fact]
    public void TypedAttributeReadRejectsNonfiniteNumbersAndComponentsWithoutMutatingAttributes()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attribute-numeric-finite", 100, 50);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];
        element.SetAttribute("stored_nan", double.NaN)
            .SetAttribute("bad_number", "1e9999")
            .SetAttribute("bad_vector", "1, 2, NaN")
            .SetAttribute("stored_color", new RmlColorF(1, 0, float.PositiveInfinity, 1));

        Assert.Equal(18d, element.GetAttribute("stored_nan", 18d));
        Assert.Equal(18, element.GetAttribute("stored_nan", 18));
        Assert.Equal(18d, element.GetAttribute("bad_number", 18d));
        Assert.Equal(Vector3.One, element.GetAttribute("bad_vector", Vector3.One));
        var tint = new RmlColorF(0, 0, 0, 1);
        Assert.Equal(tint, element.GetAttribute("stored_color", tint));
        Assert.True(double.IsNaN(Assert.IsType<double>(element.GetAttributes()["stored_nan"])));
        Assert.Equal("1e9999", element.GetAttribute("bad_number"));

        element.SetAttribute("quoted_vector", "'1,7', 2, 3 trailing")
            .SetAttribute("floating_prefix", " -1.25e1px")
            .SetAttribute("missing_prefix", "garbage")
            .SetAttribute("trailing_field", "1, -2, Infinity");
        Assert.Equal(new Vector3(1, 2, 3), element.GetAttribute("quoted_vector", Vector3.Zero));
        Assert.Equal(-12.5f, element.GetAttribute("floating_prefix", 18f));
        Assert.Equal(0d, element.GetAttribute("missing_prefix", 18d));
        Assert.Equal(new Vector2(1, -2), element.GetAttribute("trailing_field", Vector2.Zero));
    }

    [Fact]
    public void TypedByteColorAttributesKeepTheFallbackWhenTheNativeParserRejectsText()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attribute-color-fallback", 100, 50);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];
        var fallback = new RmlColor(1, 2, 3, 4);
        var expected = new RmlColor(10, 20, 30, 128);
        element.SetAttribute("invalid", "not-a-color")
            .SetAttribute("valid", "#0a141e80")
            .SetAttribute("typed", expected);

        Assert.Equal(fallback, element.GetAttribute("invalid", fallback));
        Assert.Equal(expected, element.GetAttribute("valid", fallback));
        Assert.Equal(expected, element.GetAttribute("typed", fallback));
    }

    [Fact]
    public void EmptyAndSingleAttributeSnapshotsAreDictionaries()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attributes-single", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var element = document.CreateElement("div");
        Assert.Empty(element.GetAttributes());
        element.SetAttribute("score", 10);
        Assert.Equal(new KeyValuePair<string, object?>("score", 10), Assert.Single(element.GetAttributes()));
        Assert.Throws<NotSupportedException>(() => element.SetAttribute("score", DateTime.UnixEpoch));
        Assert.Throws<NotSupportedException>(() => element.GetAttribute("score", DateTime.UnixEpoch));
        Assert.Throws<NotSupportedException>(() => element.GetAttribute<object>("score", "fallback"));
        Assert.Throws<ArgumentNullException>(() => element.GetAttribute<string>("score", null!));
        Assert.Equal(10, element.GetAttribute("score", 0));
    }

    [Fact]
    public void BulkValidationIsAtomicAndIdAndClassUpdateNormally()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("attributes-validation", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='old' class='before'/></body></rml>").Show();
        var element = document["old"];
        element.SetAttribute("keep", "original");
        Assert.Throws<ArgumentNullException>(() => element.SetAttributes(null!));
        Assert.Throws<NotSupportedException>(() => element.SetAttributes(new Dictionary<string, object?> { ["keep"] = "changed", ["bad"] = DateTime.UnixEpoch }));
        Assert.Throws<ArgumentException>(() => element.SetAttributes(new Dictionary<string, object?> { ["keep"] = "changed", [""] = 1 }));
        Assert.Throws<ArgumentException>(() => element.SetAttributes(new Dictionary<string, object?> { ["keep"] = "changed", ["bad\0name"] = 1 }));
        Assert.Throws<ArgumentException>(() => element.SetAttributes(new Dictionary<string, object?> { ["keep"] = "changed", ["bad"] = "bad\0value" }));
        Assert.Equal("original", element.GetAttribute("keep"));
        Assert.False(element.HasAttribute("bad"));
        element.SetAttributes(new Dictionary<string, object?> { ["id"] = "new", ["class"] = "after second" });
        Assert.Equal("new", element.ElementId);
        Assert.Null(document.GetById("old"));
        Assert.NotNull(document.GetById("new"));
        Assert.True(element.HasClass("after"));
        Assert.True(element.HasClass("second"));
        Assert.False(element.HasClass("before"));
        Assert.Equal("original", element.GetAttribute("keep"));
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => element.GetAttributes());
        Assert.Throws<ObjectDisposedException>(() => element.SetAttributes(new Dictionary<string, object?>()));
        Assert.Throws<ObjectDisposedException>(() => element.GetAttribute("missing", 0));
        Assert.Throws<ObjectDisposedException>(() => element.SetAttribute("number", 1));
    }

    [Fact]
    public void EventParametersPreserveBothNativeColorTypes()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("colors", true, true);
        using var context = ui.CreateContext("attributes-colors", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var target = document["target"];
        RmlEvent? received = null;
        using var listener = target.Subscribe("colors", value => received = value);
        var color = new RmlColor(10, 20, 30, 40);
        var colorf = new RmlColorF(.25f, .5f, .75f, 1);
        Assert.True(target.DispatchEvent("colors", new Dictionary<string, object?> { ["byte_color"] = color, ["float_color"] = colorf }));
        Assert.True(received.HasValue);
        var snapshot = received.GetValueOrDefault();
        Assert.Equal(color, snapshot.Parameters["byte_color"]);
        Assert.Equal(colorf, snapshot.Parameters["float_color"]);
        document.Dispose();
        Assert.Equal(color, snapshot.Parameters["byte_color"]);
    }
}
