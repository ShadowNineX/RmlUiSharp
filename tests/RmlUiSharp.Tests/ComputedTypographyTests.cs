namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ComputedTypographyTests
{
    [Fact]
    public void ComputedTypographyCopiesInheritedValuesAndLocalOverrides()
    {
        RmlComputedStyle inherited;
        RmlComputedStyle overridden;
        using (var ui = RmlUi.Create())
        using (var context = ui.CreateContext("computed-typography", 200, 150))
        using (var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: AtlasDemo; font-size: 18px; font-style: italic; font-weight: 625;
                   font-kerning: none; letter-spacing: 1.75px; font-effect: shadow(2px 3px #f00);
                   text-align: center; text-decoration: overline; text-transform: uppercase;
                   white-space: pre-wrap; word-break: break-word; color: #623514aa;
                   opacity: 0.625; line-height: 1.75; }
            #sample { font-size: 20px; }
            </style></head>
            <body lang="he" dir="rtl"><span id="sample"/></body></rml>
            """).Show())
        {
            var sample = document["sample"];
            context.Update();
            inherited = sample.GetComputedStyle();

            sample.SetAttribute("lang", "ja").SetAttribute("dir", "ltr")
                .SetStyle("font-effect", "none")
                .SetStyle("letter-spacing", "normal")
                .SetStyle("white-space", "pre-line");
            context.Update();
            overridden = sample.GetComputedStyle();
        }

        Assert.Equal("atlasdemo", inherited.GetString("font-family"));
        Assert.Equal(20f, inherited.FontSize);
        Assert.Equal(RmlFontStyle.Italic, inherited.GetKeyword<RmlFontStyle>("font-style"));
        Assert.Equal(625f, inherited.GetNumber("font-weight"));
        Assert.Equal(RmlKerning.None, inherited.GetKeyword<RmlKerning>("font-kerning"));
        Assert.Equal(1.75f, inherited.GetNumber("letter-spacing"));
        Assert.True(inherited.HasFontEffect);
        Assert.Equal("he", inherited.GetString("language"));
        Assert.Equal(RmlDirection.RightToLeft, inherited.GetKeyword<RmlDirection>("direction"));
        Assert.Equal(new RmlColor(98, 53, 20, 170), inherited.Color);
        Assert.Equal(0.625f, inherited.Opacity);
        Assert.Equal(35f, inherited.LineHeight);
        Assert.Equal(new RmlNumericValue(1.75f, RmlUnit.Number), inherited.LineHeightInheritance);

        (string Property, string Text)[] keywords =
        [
            ("text-align", "center"), ("text-decoration", "overline"), ("text-transform", "uppercase"),
            ("white-space", "pre-wrap"), ("word-break", "break-word")
        ];
        foreach (var (property, text) in keywords)
        {
            Assert.Equal(RmlUnit.Keyword, inherited[property].Unit);
            Assert.Equal(text, inherited[property].Text);
        }

        Assert.Equal("ja", overridden.GetString("language"));
        Assert.Equal(RmlDirection.LeftToRight, overridden.GetKeyword<RmlDirection>("direction"));
        Assert.False(overridden.HasFontEffect);
        Assert.Equal(0f, overridden.GetNumber("letter-spacing"));
        Assert.Equal("pre-line", overridden["white-space"].Text);
        Assert.Equal(inherited.LineHeightInheritance, overridden.LineHeightInheritance);
    }

    [Fact]
    public void ComputedTextOverflowAndVerticalAlignKeepTheirNativeValueKinds()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("computed-text-modes", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            #sample { text-overflow: continued…; vertical-align: text-top; line-height: 20px; }
            </style></head><body><span id="sample"/></body></rml>
            """).Show();
        var sample = document["sample"];
        context.Update();
        var text = sample.GetComputedStyle();
        Assert.Equal(RmlUnit.String, text["text-overflow"].Unit);
        Assert.Equal("continued…", text.GetString("text-overflow"));
        Assert.Equal(RmlUnit.Keyword, text["vertical-align"].Unit);
        Assert.Equal("text-top", text["vertical-align"].Text);

        sample.SetStyle("text-overflow", "ellipsis").SetStyle("vertical-align", "25%");
        context.Update();
        var keyword = sample.GetComputedStyle();
        Assert.Equal(RmlUnit.Keyword, keyword["text-overflow"].Unit);
        Assert.Equal("ellipsis", keyword["text-overflow"].Text);
        Assert.Equal(new RmlComputedLength(RmlComputedLengthUnit.Pixels, 5), keyword.GetLength("vertical-align"));
    }
}
