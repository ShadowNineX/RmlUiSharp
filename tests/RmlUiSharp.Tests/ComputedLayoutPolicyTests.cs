namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ComputedLayoutPolicyTests
{
    [Fact]
    public void FlexSnapshotsKeepNativeKeywordsAndUnitsAcrossLocalChanges()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-flex", 240, 180).SetScale(2);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #container {
                display: inline-flex; flex-direction: column-reverse; flex-wrap: wrap-reverse;
                align-content: space-between; align-items: baseline; justify-content: space-evenly;
                gap: 7% 3dp;
              }
              #item { align-self: flex-end; flex: 2.5 0.25 31%; }
            </style></head><body><div id="container"><div id="item"/></div></body></rml>
            """).Show();
        var container = document["container"];
        var item = document["item"];
        context.Update();

        var initialContainer = container.GetComputedStyle();
        var initialItem = item.GetComputedStyle();
        Assert.Equal(RmlDisplay.InlineFlex, initialContainer.Display);
        Assert.Equal(("column-reverse", "wrap-reverse", "space-between", "baseline", "space-evenly"),
            (initialContainer["flex-direction"].Text, initialContainer["flex-wrap"].Text,
                initialContainer["align-content"].Text, initialContainer["align-items"].Text,
                initialContainer["justify-content"].Text));
        Assert.Equal((Percent(7), Pixels(6)),
            (initialContainer.GetLength("row-gap"), initialContainer.GetLength("column-gap")));
        Assert.Equal("flex-end", initialItem["align-self"].Text);
        Assert.Equal((2.5f, 0.25f, Percent(31)),
            (initialItem.GetNumber("flex-grow"), initialItem.GetNumber("flex-shrink"), initialItem.GetLength("flex-basis")));

        container.SetStyle("display", "flex").SetStyle("flex-direction", "row-reverse").SetStyle("flex-wrap", "wrap")
            .SetStyle("align-content", "flex-end").SetStyle("align-items", "center").SetStyle("justify-content", "space-around")
            .SetStyle("gap", "4dp 11%");
        item.SetStyle("align-self", "baseline").SetStyle("flex", "1.25 2.75 5dp");
        context.Update();

        var updatedContainer = container.GetComputedStyle();
        var updatedItem = item.GetComputedStyle();
        Assert.Equal(RmlDisplay.Flex, updatedContainer.Display);
        Assert.Equal(("row-reverse", "wrap", "flex-end", "center", "space-around"),
            (updatedContainer["flex-direction"].Text, updatedContainer["flex-wrap"].Text,
                updatedContainer["align-content"].Text, updatedContainer["align-items"].Text,
                updatedContainer["justify-content"].Text));
        Assert.Equal((Pixels(8), Percent(11)),
            (updatedContainer.GetLength("row-gap"), updatedContainer.GetLength("column-gap")));
        Assert.Equal("baseline", updatedItem["align-self"].Text);
        Assert.Equal((1.25f, 2.75f, Pixels(10)),
            (updatedItem.GetNumber("flex-grow"), updatedItem.GetNumber("flex-shrink"), updatedItem.GetLength("flex-basis")));

        item.SetStyle("flex-basis", "auto");
        context.Update();
        Assert.Equal(Auto, item.GetComputedStyle().GetLength("flex-basis"));
        Assert.Equal(Percent(31), initialItem.GetLength("flex-basis"));
        Assert.Equal(Percent(7), initialContainer.GetLength("row-gap"));
    }

    [Fact]
    public void PositionedSnapshotKeepsIndependentInsetsAndOverflowPolicy()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-position", 240, 180).SetScale(2);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #probe {
                display: flow-root; position: absolute; box-sizing: border-box;
                top: 5%; right: 3dp; bottom: 10px; left: -4px;
                float: right; clear: both; overflow-x: hidden; overflow-y: scroll;
                visibility: hidden; overscroll-behavior: contain; scrollbar-margin: 1.75dp;
              }
            </style></head><body><div id="probe"/></body></rml>
            """).Show();
        var probe = document["probe"];
        context.Update();

        var initial = probe.GetComputedStyle();
        Assert.Equal((RmlDisplay.FlowRoot, RmlPosition.Absolute), (initial.Display, initial.Position));
        Assert.Equal((Percent(5), Pixels(6), Pixels(10), Pixels(-4)),
            (initial.GetLength("top"), initial.GetLength("right"), initial.GetLength("bottom"), initial.GetLength("left")));
        Assert.Equal(RmlFloat.Right, initial.GetKeyword<RmlFloat>("float"));
        Assert.Equal(("border-box", "both", "hidden", "scroll", "hidden", "contain"),
            (initial["box-sizing"].Text, initial["clear"].Text, initial["overflow-x"].Text,
                initial["overflow-y"].Text, initial["visibility"].Text, initial["overscroll-behavior"].Text));
        Assert.Equal(Pixels(3.5f), initial.GetLength("scrollbar-margin"));

        probe.SetStyle("position", "fixed").SetStyle("bottom", "auto").SetStyle("left", "12%")
            .SetStyle("overflow-x", "scroll").SetStyle("overflow-y", "hidden").SetStyle("visibility", "visible")
            .SetStyle("overscroll-behavior", "auto").SetStyle("scrollbar-margin", "6px");
        context.Update();

        var updated = probe.GetComputedStyle();
        Assert.Equal(RmlPosition.Fixed, updated.Position);
        Assert.Equal((Percent(5), Pixels(6), Auto, Percent(12)),
            (updated.GetLength("top"), updated.GetLength("right"), updated.GetLength("bottom"), updated.GetLength("left")));
        Assert.Equal(("scroll", "hidden", "visible", "auto"),
            (updated["overflow-x"].Text, updated["overflow-y"].Text, updated["visibility"].Text,
                updated["overscroll-behavior"].Text));
        Assert.Equal(Pixels(6), updated.GetLength("scrollbar-margin"));
        Assert.Equal(Pixels(10), initial.GetLength("bottom"));
        Assert.Equal("hidden", initial["overflow-x"].Text);
    }

    private static RmlComputedLength Auto => new(RmlComputedLengthUnit.Auto, 0);
    private static RmlComputedLength Pixels(float value) => new(RmlComputedLengthUnit.Pixels, value);
    private static RmlComputedLength Percent(float value) => new(RmlComputedLengthUnit.Percentage, value);
}
