namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FlexShorthandTests
{
    [Theory]
    [InlineData("none")]
    [InlineData("2")]
    [InlineData("15px")]
    [InlineData("2 3 4px")]
    public void CustomFlexMatchesPinnedBuiltInExpansion(string value)
    {
        using var ui = RmlUi.Create();
        var id = ui.RegisterStyleShorthand("flight-flex", ["flex-grow", "flex-shrink", "flex-basis"], RmlShorthandType.Flex);
        Assert.Equal(RmlShorthandType.Flex, ui.GetShorthandDefinition(id)!.Type);
        Assert.True(ui.TryParsePropertyDeclaration("flex", value, out var builtIn));
        Assert.True(ui.TryParsePropertyDeclaration("flight-flex", value, out var custom));
        Assert.Equal(builtIn.OrderBy(p => p.Name).Select(p => (p.Name, p.Unit, p.Value)),
            custom.OrderBy(p => p.Name).Select(p => (p.Name, p.Unit, p.Value)));
    }

    [Fact]
    public void InvalidFlexMembersDoNotConsumeLocalNameOrExplicitId()
    {
        using var ui = RmlUi.Create();
        var local = ui.CreatePropertySpecification("flex-local")
            .RegisterProperty("grow", "0", "number")
            .RegisterProperty("shrink", "1", "number")
            .RegisterProperty("bad-basis", "0", "number")
            .RegisterProperty("basis", "auto", [new("keyword", "auto"), new("length_percent")]);

        Assert.Throws<ArgumentException>(() => local.RegisterShorthand(42, "custom-flex", ["grow", "basis"], RmlShorthandType.Flex));
        Assert.Throws<ArgumentException>(() => local.RegisterShorthand(42, "custom-flex", ["grow?", "shrink", "basis"], RmlShorthandType.Flex));
        Assert.Throws<RmlException>(() => local.RegisterShorthand(42, "custom-flex", ["grow", "grow", "basis"], RmlShorthandType.Flex));
        Assert.Throws<RmlException>(() => local.RegisterShorthand(42, "custom-flex", ["grow", "shrink", "bad-basis"], RmlShorthandType.Flex));
        Assert.Null(local.View.GetShorthandId("custom-flex"));
        Assert.Null(local.View.GetShorthandDefinition(42));

        local.RegisterShorthand(42, "custom-flex", ["grow", "shrink", "basis"], RmlShorthandType.Flex);
        Assert.Equal((byte)42, local.View.GetShorthandId("custom-flex"));
        Assert.True(local.View.TryParseShorthand(42, "none", out var declaration));
        Assert.Equal(3, declaration.Properties.Count);
        Assert.True(local.View.TryParseShorthand(42, "2", out var withDefaults));
        Assert.Equal(new RmlNumericValue(1, RmlUnit.Number), withDefaults.Properties[local.View.GetPropertyId("shrink")!.Value].NumericValue);
    }

    [Fact]
    public void ParserExceptionDoesNotRegisterOrApplyAFlexShorthandEvenWithFallback()
    {
        using var ui = RmlUi.Create();
        var fail = false;
        ui.RegisterStyleParser("flex-probe", (value, _) =>
        {
            if (value == "1" && fail) throw new InvalidOperationException("Flex probe failed.");
            return null;
        });
        var grow = ui.RegisterStylePropertyWithParsers("flight-grow", "0", [new("flex-probe"), new("number")]);
        string[] members = ["flight-grow", "flex-shrink", "flex-basis"];
        fail = true;
        Assert.Throws<InvalidOperationException>(() => ui.RegisterStyleShorthand("flight-flex", members, RmlShorthandType.Flex));
        Assert.Equal(RmlShorthandId.Invalid, ui.GetShorthandId("flight-flex"));

        fail = false;
        var id = ui.RegisterStyleShorthand("flight-flex", members, RmlShorthandType.Flex);
        using var context = ui.CreateContext("flight-flex-test", 160, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        var element = document["target"].SetStyle(grow, "9");

        fail = true;
        Assert.Throws<InvalidOperationException>(() => element.SetStyle(id, "2"));
        Assert.Equal(new RmlNumericValue(9, RmlUnit.Number), element.GetLocalStyleProperty(grow)?.NumericValue);

        fail = false;
        element.SetStyle(id, "2");
        Assert.Equal(new RmlNumericValue(2, RmlUnit.Number), element.GetLocalStyleProperty(grow)?.NumericValue);
    }

    [Fact]
    public void RejectedFlexDeclarationLeavesEarlierStylesIntact()
    {
        using var ui = RmlUi.Create();
        ui.RegisterStyleShorthand("flight-flex", ["flex-grow", "flex-shrink", "flex-basis"], RmlShorthandType.Flex);
        using var context = ui.CreateContext("flight-flex-invalid", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="target" style="flex-grow: 9; flex-shrink: 4; flight-flex: 2 invalid"/></body></rml>
            """).Show();
        var target = document["target"];
        Assert.Equal(new RmlNumericValue(9, RmlUnit.Number), target.GetLocalStyleProperty(RmlPropertyId.FlexGrow)?.NumericValue);
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Number), target.GetLocalStyleProperty(RmlPropertyId.FlexShrink)?.NumericValue);
        Assert.Null(target.GetLocalStyleProperty(RmlPropertyId.FlexBasis));
    }
}
