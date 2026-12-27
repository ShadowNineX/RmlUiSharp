namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ComputedStyleTests
{
    [Fact]
    public void NativeSnapshotResolvesInheritedAndRelativeValuesButPreservesPercentages()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed", 200, 200).SetScale(2);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body{margin:0;font-size:10px;font-family:Demo;color:red;}
            #parent{display:block;width:120px;} #child{display:flex;position:relative;width:50%;height:auto;
              margin-left:2dp;padding-top:1em;font-size:2em;line-height:1.5;opacity:0.5;background-color:blue;
              flex-direction:column;justify-content:center;row-gap:3px;letter-spacing:1dp;transform:translate(1px,2px);filter:opacity(0.5);}
            </style></head><body><div id="parent"><div id="child"></div></div></body></rml>
            """).Show();
        context.Update();
        var element = doc["child"];
        var style = element.GetComputedStyle();
        Assert.Equal(RmlDisplay.Flex, style.Display);
        Assert.Equal(RmlPosition.Relative, style.Position);
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Percentage, 50), style.Width);
        Assert.Equal(60, style.Width.Resolve(120));
        Assert.Equal(9, style.Width.Resolve(-1, 9));
        Assert.Equal(RmlComputedLengthUnit.Auto, style.Height.Unit);
        Assert.Equal(15, style.Height.Resolve(120, 15));
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Pixels, 4), style.GetLength("margin-left"));
        Assert.Equal(4, style.GetLength("margin-left").Resolve(120));
        Assert.Equal(20, style.FontSize);
        Assert.Equal(30, style.LineHeight);
        Assert.Equal(20, style.GetNumber("padding-top"));
        Assert.Equal(2, style.GetNumber("letter-spacing"));
        Assert.Equal(3, style.GetNumber("row-gap"));
        Assert.Equal(0.5f, style.Opacity);
        Assert.Equal(new RmlColor(255, 0, 0), style.Color);
        Assert.Equal(new RmlColor(0, 0, 255), style.BackgroundColor);
        Assert.Equal("demo", style.GetString("font-family"));
        Assert.Equal("column", style["flex-direction"].Text);
        Assert.Equal("center", style["justify-content"].Text);
        Assert.True(style.HasFilter);
        Assert.True(style.HasLocalTransform);
        Assert.False(style.HasBackdropFilter);
        Assert.False(style.HasDecorator);
        Assert.False(style.HasFontEffect);
        Assert.False(style.HasLocalPerspective);
        Assert.False(style.HasMaskImage);
        Assert.False(style.HasBoxShadow);
        Assert.Null(style["font-size"].Source);
        Assert.Equal(new RmlNumericValue(2, RmlUnit.Em), element.GetStyleProperty("font-size")!.NumericValue);
        element.SetStyle("font-size", "16px").SetStyle("width", "24px");
        context.Update();
        var updated = element.GetComputedStyle();
        Assert.Equal(16, updated.FontSize);
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Pixels, 24), updated.Width);
        Assert.Equal(20, style.FontSize);
        Assert.Equal(RmlComputedLengthUnit.Percentage, style.Width.Unit);
    }

    [Fact]
    public void ComputedSnapshotAccessorsRejectIncompatibleKindsAndUnknownNames()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed", 100, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        context.Update();
        var values = doc["box"].GetComputedStyle();
        Assert.Throws<InvalidOperationException>(() => values.GetLength("color"));
        Assert.Throws<InvalidOperationException>(() => values.GetNumber("display"));
        Assert.Throws<InvalidOperationException>(() => values.GetColor("width"));
        Assert.Throws<InvalidOperationException>(() => values.GetKeyword<RmlDisplay>("width"));
        Assert.Throws<InvalidOperationException>(() => values.GetString("font-size"));
        Assert.Throws<KeyNotFoundException>(() => values["not-a-property"]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlComputedLength((RmlComputedLengthUnit)99, 0).Resolve(100));
    }
}
