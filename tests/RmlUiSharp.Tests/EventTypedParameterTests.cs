using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventTypedParameterTests
{
    [Fact]
    public void TypedLookupMatchesNativeValueConversionsDuringDeliveryAndAfterDisposal()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("event-typed", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var target = document["target"];
        var parameters = new Dictionary<string, object?>
        {
            ["token"] = 9007199254740993UL, ["delta"] = -2.75d, ["flag"] = true,
            ["amount"] = 21u, ["scale"] = 1.125d, ["text"] = "TrUe",
            ["point"] = new Vector2(4, 5), ["tint"] = new RmlColor(1, 2, 3, 4)
        };
        target.SetAttributes(parameters);
        var token = target.GetAttribute("token", -1L);
        var delta = target.GetAttribute("delta", 0);
        var flag = target.GetAttribute("flag", 0u);
        var amount = target.GetAttribute("amount", 0UL);
        var scale = target.GetAttribute("scale", 0f);
        Assert.Equal(9007199254740993L, token);
        Assert.Equal(-2, delta);

        void Check(RmlEvent e)
        {
            Assert.Equal(token, e.GetParameter("token", -1L));
            Assert.Equal(delta, e.GetParameter("delta", 0));
            Assert.Equal(flag, e.GetParameter("flag", 0u));
            Assert.Equal(amount, e.GetParameter("amount", 0UL));
            Assert.Equal(scale, e.GetParameter("scale", 0f));
            Assert.Equal(21d, e.GetParameter("amount", 0d));
            Assert.True(e.GetParameter<bool>("text", false));
            Assert.Equal("TrUe", e.GetParameter("text", ""));
            Assert.Equal(new Vector2(4, 5), e.GetParameter("point", Vector2.Zero));
            Assert.Equal(new RmlColor(1, 2, 3, 4), e.GetParameter("tint", default(RmlColor)));
        }

        var delivered = new List<RmlEvent>();
        var synchronousCalls = 0;
        using var intercept = target.Intercept("typed", e =>
        {
            synchronousCalls++;
            Check(e);
            return RmlEventPropagation.Continue;
        });
        using var deferred = target.Subscribe("typed", delivered.Add);
        Assert.True(target.DispatchEvent("typed", parameters));
        Assert.Equal(1, synchronousCalls);
        var snapshot = Assert.Single(delivered);
        document.Close();
        ui.Dispose();
        Check(snapshot);
    }

    [Fact]
    public void TypedLookupChecksRangesAndDoesNotConvertThroughText()
    {
        var e = new RmlEvent("typed", "", "")
        {
            Parameters = new Dictionary<string, object?>
            {
                ["large"] = ulong.MaxValue, ["negative"] = -1, ["huge"] = double.MaxValue,
                ["rounded"] = (double)ulong.MaxValue, ["nan"] = double.NaN,
                ["small"] = -2.25f, ["wide"] = uint.MaxValue,
                ["text"] = "42", ["byte"] = (byte)42, ["character"] = (sbyte)-1, ["null"] = null
            }
        };

        Assert.Equal(ulong.MaxValue, e.GetParameter("large", 0UL));
        Assert.Equal(-2L, e.GetParameter("large", -2L));
        Assert.Equal(2u, e.GetParameter("negative", 2u));
        Assert.Equal(-1f, e.GetParameter("huge", -1f));
        Assert.Equal(7UL, e.GetParameter("rounded", 7UL));
        Assert.Equal(7, e.GetParameter("nan", 7));
        Assert.Equal(-2, e.GetParameter("small", 7));
        Assert.Equal(7, e.GetParameter("wide", 7));
        Assert.Equal(7, e.GetParameter("text", 7));
        Assert.Equal("missing", e.GetParameter("negative", "missing"));
        Assert.Equal(7, e.GetParameter("byte", 7));
        Assert.Equal((byte)42, e.GetParameter("byte", (byte)7));
        Assert.Equal((sbyte)-1, e.GetParameter("character", (sbyte)7));
        Assert.Equal(7, e.GetParameter("NEGATIVE", 7));
        Assert.Equal(7, e.GetParameter("null", 7));
        Assert.Equal(7, default(RmlEvent).GetParameter("missing", 7));
        Assert.Throws<ArgumentNullException>(() => e.GetParameter(null!, 0));
        Assert.Throws<ArgumentNullException>(() => e.GetParameter<string>("text", null!));
        Assert.Throws<NotSupportedException>(() => e.GetParameter("negative", 0m));
        Assert.Throws<NotSupportedException>(() => e.GetParameter<object>("negative", 0));
    }
}
