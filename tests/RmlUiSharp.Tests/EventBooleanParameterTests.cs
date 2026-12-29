namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventBooleanParameterTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(0L, false)]
    [InlineData(-2, true)]
    [InlineData(0.5, true)]
    [InlineData("TrUe", true)]
    [InlineData("1", true)]
    [InlineData("FaLsE", false)]
    [InlineData("0", false)]
    [InlineData(" true", false)]
    [InlineData("true ", false)]
    [InlineData(null, false)]
    public void BooleanLookupMatchesNativeFocusDefaultActionAndSurvivesDisposal(object? value, bool expected)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("parameter-boolean", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var target = document["target"];
        bool? synchronous = null;
        var deferred = new List<RmlEvent>();
        using var intercept = target.Intercept("focus", e =>
        {
            synchronous = e.GetParameter("focus_visible");
            return RmlEventPropagation.Continue;
        });
        using var observe = target.Subscribe("focus", deferred.Add);

        Assert.True(target.DispatchEvent("focus", new Dictionary<string, object?> { ["focus_visible"] = value }));
        Assert.Equal(expected, synchronous);
        Assert.Equal(expected, target.HasPseudoClass("focus-visible"));

        var snapshot = Assert.Single(deferred);
        document.Close();
        ui.Dispose();
        Assert.Equal(expected, snapshot.GetParameter("focus_visible"));
    }

    [Fact]
    public void BooleanLookupUsesTheExplicitFallbackForAbsentAndUnsupportedSnapshotValues()
    {
        var snapshot = new RmlEvent("event", "", "")
        {
            Parameters = new Dictionary<string, object?>
            {
                ["blank"] = null, ["padding"] = "false ", ["unicode"] = "falſe",
                ["byte"] = (byte)0, ["signed-byte"] = (sbyte)0,
                ["uint"] = 1u, ["ulong"] = 0ul, ["float"] = 1f
            }
        };

        Assert.True(snapshot.GetParameter("absent", true));
        Assert.False(snapshot.GetParameter("UINT"));
        Assert.True(snapshot.GetParameter("blank", true));
        Assert.True(snapshot.GetParameter("padding", true));
        Assert.True(snapshot.GetParameter("unicode", true));
        Assert.True(snapshot.GetParameter("byte", true));
        Assert.True(snapshot.GetParameter("signed-byte", true));
        Assert.True(snapshot.GetParameter("uint"));
        Assert.False(snapshot.GetParameter("ulong", true));
        Assert.True(snapshot.GetParameter("float"));
        Assert.True(default(RmlEvent).GetParameter("absent", true));
    }
}
