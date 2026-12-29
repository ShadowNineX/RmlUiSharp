namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventNumericParameterTests
{
    [Fact]
    public void NumericLookupMatchesNativeDoubleConversionsAndSurvivesDisposal()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("event-numeric", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var target = document["target"];
        var parameters = new Dictionary<string, object?>
        {
            ["true"] = true, ["false"] = false,
            ["int"] = int.MinValue, ["uint"] = uint.MaxValue,
            ["long"] = long.MinValue + 1, ["ulong"] = ulong.MaxValue,
            ["float"] = 0.1f, ["double"] = 1.125d,
        };
        target.SetAttributes(parameters);
        var expected = parameters.Keys.ToDictionary(key => key, key => target.GetAttribute(key, -99d), StringComparer.Ordinal);
        Assert.Equal(1d, expected["true"]);
        Assert.Equal(0d, expected["false"]);
        Assert.Equal((double)ulong.MaxValue, expected["ulong"]);

        var delivered = new List<RmlEvent>();
        var synchronousCalls = 0;
        using var intercept = target.Intercept("numeric", e =>
        {
            synchronousCalls++;
            foreach (var (key, value) in expected)
                Assert.Equal(value, e.GetNumericParameter(key, -99d));
            return RmlEventPropagation.Continue;
        });
        using var deferred = target.Subscribe("numeric", delivered.Add);
        Assert.True(target.DispatchEvent("numeric", parameters));
        Assert.Equal(1, synchronousCalls);

        var snapshot = Assert.Single(delivered);
        document.Close();
        ui.Dispose();
        foreach (var (key, value) in expected)
            Assert.Equal(value, snapshot.GetNumericParameter(key, -99d));
    }

    [Fact]
    public void NumericLookupFallsBackForUnsupportedTypesAndMissingKeys()
    {
        var e = new RmlEvent("numeric", "", "")
        {
            Parameters = new Dictionary<string, object?>
            {
                ["string"] = "42", ["byte"] = (byte)42, ["character"] = (sbyte)42,
                ["null"] = null, ["actual"] = 42
            }
        };

        Assert.Equal(42d, e.GetNumericParameter("actual", -1d));
        Assert.Equal(0d, e.GetNumericParameter("ACTUAL"));
        Assert.Equal(-1d, e.GetNumericParameter("string", -1d));
        Assert.Equal(-1d, e.GetNumericParameter("byte", -1d));
        Assert.Equal(-1d, e.GetNumericParameter("character", -1d));
        Assert.Equal(-1d, e.GetNumericParameter("null", -1d));
        Assert.Equal(1.25d, default(RmlEvent).GetNumericParameter("missing", 1.25d));
    }
}
