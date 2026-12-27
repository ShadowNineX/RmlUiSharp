using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementAttributeTests
{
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
