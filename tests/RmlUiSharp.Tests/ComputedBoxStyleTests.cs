namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ComputedBoxStyleTests
{
    private const string Markup = """
        <rml><head><style>
          body { opacity: 0.5; }
          #panel {
            display: block; position: relative; z-index: -2.5;
            width: 50%; height: 31dp; min-width: 20px; max-width: 80%; min-height: 12px; max-height: 90px;
            margin: 3px 4% 5dp auto; padding: 6% 7px 8% 9dp;
            border-width: 0.25px 1dp 3px 2.6dp;
            border-color: #10203040 #50607080 #90a0b0c0 #d0e0f010;
            border-radius: 2.25px 3dp 5.5px 7px;
            background-color: #23456789; opacity: 0.25; box-shadow: #123 1px 2px 0px 3px;
          }
        </style></head><body><div id="panel"><span id="child"/></div><div id="plain"/></body></rml>
        """;

    [Fact]
    public void ReadbackKeepsEachBoxSideAndCornerInItsNativeUnit()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-box", 240, 180).SetScale(2);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();

        var style = document["panel"].GetComputedStyle();
        var auto = new RmlComputedLength(RmlComputedLengthUnit.Auto, 0);
        Assert.Equal(Percent(50), style.Width);
        Assert.Equal(Pixels(62), style.Height);
        Assert.Equal(Pixels(20), style.GetLength("min-width"));
        Assert.Equal(Percent(80), style.GetLength("max-width"));
        Assert.Equal(Pixels(12), style.GetLength("min-height"));
        Assert.Equal(Pixels(90), style.GetLength("max-height"));
        Assert.Equal((Pixels(3), Percent(4), Pixels(10), auto),
            (style.GetLength("margin-top"), style.GetLength("margin-right"),
                style.GetLength("margin-bottom"), style.GetLength("margin-left")));
        Assert.Equal((Percent(6), Pixels(7), Percent(8), Pixels(18)),
            (style.GetLength("padding-top"), style.GetLength("padding-right"),
                style.GetLength("padding-bottom"), style.GetLength("padding-left")));
        Assert.Equal((Pixels(1), Pixels(2), Pixels(3), Pixels(5)),
            (style.GetLength("border-top-width"), style.GetLength("border-right-width"),
                style.GetLength("border-bottom-width"), style.GetLength("border-left-width")));
        // The native radius setters store whole pixels by truncating toward zero.
        Assert.Equal((Pixels(2), Pixels(6), Pixels(5), Pixels(7)),
            (style.GetLength("border-top-left-radius"), style.GetLength("border-top-right-radius"),
                style.GetLength("border-bottom-right-radius"), style.GetLength("border-bottom-left-radius")));
    }

    [Fact]
    public void ReadbackKeepsStraightColorsAndDistinguishesAutoFromZeroZIndex()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-ink", 240, 180);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();

        var panel = document["panel"];
        var style = panel.GetComputedStyle();
        var plain = document["plain"].GetComputedStyle();
        Assert.Equal((new RmlColor(0x10, 0x20, 0x30, 0x40), new RmlColor(0x50, 0x60, 0x70, 0x80),
                new RmlColor(0x90, 0xa0, 0xb0, 0xc0), new RmlColor(0xd0, 0xe0, 0xf0, 0x10)),
            (style.GetColor("border-top-color"), style.GetColor("border-right-color"),
                style.GetColor("border-bottom-color"), style.GetColor("border-left-color")));
        Assert.Equal(new RmlColor(0x23, 0x45, 0x67, 0x89), style.BackgroundColor);
        Assert.Equal(new RmlColor(0, 0, 0, 0), plain.BackgroundColor);
        Assert.Equal(0.25f, style.Opacity);
        Assert.Equal(0.25f, document["child"].GetComputedStyle().Opacity);
        Assert.Equal(0.5f, plain.Opacity);
        Assert.Equal(-2.5f, style.ZIndex);
        Assert.Null(plain.ZIndex);
        Assert.True(style.HasBoxShadow);
        Assert.False(plain.HasBoxShadow);

        panel.SetStyle("z-index", "0").SetStyle("opacity", "0").SetStyle("box-shadow", "none");
        context.Update();
        var updated = panel.GetComputedStyle();
        Assert.Equal(0f, updated.ZIndex);
        Assert.Equal(0f, updated.Opacity);
        Assert.False(updated.HasBoxShadow);
        Assert.Equal(-2.5f, style.ZIndex);
        Assert.Equal(0.25f, style.Opacity);
        Assert.True(style.HasBoxShadow);
    }

    private static RmlComputedLength Pixels(float value) => new(RmlComputedLengthUnit.Pixels, value);
    private static RmlComputedLength Percent(float value) => new(RmlComputedLengthUnit.Percentage, value);
}
