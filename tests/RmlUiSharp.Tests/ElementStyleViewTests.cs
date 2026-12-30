namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementStyleViewTests
{
    [Fact]
    public void KeyframeInspectionResolvesBlockDeclarationsWithoutApplyingThem()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("keyframe-style-view", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              @keyframes flight {
                from { --delta: var(--extent); width: var(--delta); margin: var(--space); height: var(--missing); }
                to { width: 40px; }
              }
            </style></head>
              <body><div id="parent" style="--extent: 13px; --space: 2px 6px;">
                <div id="subject" style="--delta: 77px; height: 22px;"></div>
              </div></body>
            </rml>
            """).Show();
        context.Update();
        var element = document["subject"];
        var style = element.GetStyle();
        var sheet = Assert.IsAssignableFrom<RmlStyleSheet>(element.GetStyleSheet());
        var keyframes = Assert.IsType<RmlKeyframes>(sheet.GetKeyframes("flight"));
        Assert.Contains(keyframes.Blocks[0].Properties, p => p.Name == "margin" && p.Unit == RmlUnit.VarExpression);
        Assert.Contains(keyframes.Blocks[0].Properties, p => p.Name == "margin-left" && p.Unit == RmlUnit.ShorthandPlaceholder);

        var width = Assert.IsType<RmlStyleProperty>(style.GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.Width));
        Assert.Equal(new RmlNumericValue(13, RmlUnit.Px), width.NumericValue);
        Assert.Equal(new RmlNumericValue(2, RmlUnit.Px),
            style.GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.MarginTop)?.NumericValue);
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px),
            style.GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.MarginLeft)?.NumericValue);
        Assert.Equal(new RmlNumericValue(40, RmlUnit.Px),
            style.GetResolvedKeyframeProperty("flight", 1, RmlPropertyId.Width)?.NumericValue);
        Assert.Null(style.GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.Height));
        Assert.Null(style.GetResolvedKeyframeProperty("flight", 1, RmlPropertyId.MarginLeft));
        Assert.Null(style.GetResolvedKeyframeProperty("flight", 2, RmlPropertyId.Width));
        Assert.Null(style.GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.Invalid));
        Assert.Null(style.GetResolvedKeyframeProperty("missing", 0, RmlPropertyId.Width));
        Assert.Throws<ArgumentOutOfRangeException>(() => style.GetResolvedKeyframeProperty("flight", -1, RmlPropertyId.Width));

        document["parent"].SetStyle("--extent", "31px").SetStyle("--space", "8px 11px");
        context.Update();
        Assert.Equal(new RmlNumericValue(31, RmlUnit.Px),
            style.GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.Width)?.NumericValue);
        Assert.Equal(new RmlNumericValue(11, RmlUnit.Px),
            style.GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.MarginLeft)?.NumericValue);
        Assert.False(style.HasDirtyProperties);
        using var inline = style.CopyInlineDeclarations();
        Assert.Null(inline.Get(RmlPropertyId.Width));
        Assert.Null(inline.Get(RmlShorthandId.Margin));
        Assert.Equal(new RmlNumericValue(22, RmlUnit.Px), inline.Get(RmlPropertyId.Height)?.NumericValue);

        var detached = document.CreateElement("div");
        Assert.Null(detached.GetStyle().GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.Width));
        detached.ReleaseDetached();
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => style.GetResolvedKeyframeProperty("flight", 0, RmlPropertyId.Width));
        Assert.Equal(new RmlNumericValue(13, RmlUnit.Px), width.NumericValue);
    }

    [Fact]
    public void RetainedStylePropertiesPreserveTheNativeValueAndSourceAfterDocumentDisposal()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("retain-style", 240, 160);
        using var rules = ui.LoadStyleSheetFromMemory("""
            #parent { color: red; --extent: 18px; }
            #subject { width: var(--extent); height: 7em; }
            """, "theme/subject.rcss", 20);
        using var source = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent"><div id="subject"/></div></body></rml>
            """).SetStyleSheetContainer(rules).Show();
        context.Update();
        var element = source["subject"];

        Assert.False(element.TryGetParsedStyleProperty(RmlPropertyId.Invalid, out _));
        Assert.False(element.TryGetParsedLocalStyleProperty(RmlPropertyId.Color, out _));
        Assert.False(element.TryGetParsedLocalStyleProperty(RmlPropertyId.Width, out _));
        Assert.True(element.TryGetParsedLocalStyleProperty(RmlPropertyId.Height, out var height));
        using var retainedHeight = height;
        Assert.Equal(new RmlNumericValue(7, RmlUnit.Em), retainedHeight.Value.NumericValue);
        Assert.Equal(new RmlPropertySource("theme/subject.rcss", 21, "#subject"), retainedHeight.Value.Source);

        Assert.True(element.TryGetParsedStyleProperty(RmlPropertyId.Width, out var width));
        using var retainedWidth = width;
        Assert.Equal(new RmlNumericValue(18, RmlUnit.Px), retainedWidth.Value.NumericValue);
        Assert.True(element.TryGetParsedStyleProperty(RmlPropertyId.Color, out var color));
        using var retainedColor = color;
        Assert.Equal(new RmlPropertySource("theme/subject.rcss", 20, "#parent"), retainedColor.Value.Source);

        Assert.False(element.TryGetParsedLocalStyleProperty(RmlPropertyId.Opacity, out _));
        Assert.True(element.TryGetParsedStyleProperty(RmlPropertyId.Opacity, out var opacity));
        using var retainedOpacity = opacity;
        Assert.Equal(new RmlNumericValue(1, RmlUnit.Number), retainedOpacity.Value.NumericValue);

        var savedColor = retainedColor.Value;
        source.Dispose();
        rules.Dispose();
        using var target = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>").Show();
        target["target"].SetStyle(retainedWidth).SetStyle(retainedHeight).SetStyle(retainedColor);
        Assert.Equal(retainedWidth.Value.NumericValue, target["target"].GetLocalStyleProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Equal(retainedHeight.Value.NumericValue, target["target"].GetLocalStyleProperty(RmlPropertyId.Height)?.NumericValue);
        Assert.Equal(savedColor.Value, target["target"].GetLocalStyleProperty(RmlPropertyId.Color)?.Value);
        Assert.Equal(savedColor.Source, retainedColor.Value.Source);
    }

    [Fact]
    public void SpecifiedAndResolvedDeclarationsAreDistinctAndInlineCopiesAreIndependent()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("native-style-view", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#child { height: 7px; }</style></head>
              <body><div id="parent" style="--extent: 18px; color: red;">
                <div id="child" style="width: var(--extent); --space: 9px; margin: var(--space);"></div>
              </div></body>
            </rml>
            """).Show();
        context.Update();
        var child = document["child"];
        var style = child.GetStyle();
        Assert.Equal(RmlUnit.VarExpression, style.GetSpecifiedProperty(RmlPropertyId.Width)?.Unit);
        Assert.Equal(RmlUnit.VarExpression, style.GetSpecifiedShorthand(RmlShorthandId.Margin)?.Unit);
        Assert.Equal("18px", style.GetSpecifiedCustomProperty("--extent")?.Value);
        Assert.NotNull(style.GetSpecifiedProperty(RmlPropertyId.Color));
        Assert.Null(style.GetResolvedLocalProperty(RmlPropertyId.Color));
        Assert.Equal(new RmlNumericValue(18, RmlUnit.Px), style.GetResolvedLocalProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Equal(new RmlNumericValue(9, RmlUnit.Px), style.GetResolvedLocalProperty(RmlPropertyId.MarginLeft)?.NumericValue);
        Assert.Null(style.GetSpecifiedProperty(RmlPropertyId.Invalid));
        Assert.Null(style.GetSpecifiedShorthand(RmlShorthandId.Invalid));
        Assert.Throws<ArgumentException>(() => style.GetSpecifiedCustomProperty("width"));

        using var inline = style.CopyInlineDeclarations();
        Assert.Equal("9px", inline.Get("--space")?.Value);
        Assert.Equal(RmlUnit.VarExpression, inline.Get(RmlShorthandId.Margin)?.Unit);
        Assert.Null(inline.Get(RmlPropertyId.Height));
        inline.Clear();
        Assert.NotNull(style.GetSpecifiedShorthand(RmlShorthandId.Margin));

        using var preserved = style.CopyInlineDeclarations();
        document.Dispose();
        Assert.NotNull(preserved.Get("--space"));
        Assert.Throws<ObjectDisposedException>(() => style.GetSpecifiedProperty(RmlPropertyId.Width));
    }

    [Fact]
    public void RelativeLengthsUseNativeLayoutAndDirtyStateFollowsUpdates()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("relative-style-view", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent" style="display: block; width: 120px; font-size: 15px;">
              <div id="child" style="display: block; font-size: 10px;"></div>
            </div></body></rml>
            """).Show();
        context.Update();
        var child = document["child"];
        Assert.Equal(120f, document["parent"].Bounds.Width);
        Assert.Equal("parent", child.OffsetParent?.ElementId);
        var style = child.GetStyle();
        Assert.Equal(60f, style.ResolveRelativeLength(new(50, RmlUnit.Percent), RmlRelativeTarget.ContainingBlockWidth));
        Assert.Equal(30f, style.ResolveRelativeLength(new(2, RmlUnit.Em), RmlRelativeTarget.ParentFontSize));
        Assert.Equal(20f, style.ResolveRelativeLength(new(2, RmlUnit.Em), RmlRelativeTarget.FontSize));
        Assert.Equal(0f, style.ResolveRelativeLength(new(0, RmlUnit.Px), RmlRelativeTarget.FontSize));
        Assert.Throws<ArgumentOutOfRangeException>(() => style.ResolveRelativeLength(new(1, RmlUnit.Px), (RmlRelativeTarget)99));
        Assert.False(style.HasDirtyProperties);
        child.SetStyle("width", "23px");
        Assert.True(style.HasDirtyProperties);
        context.Update();
        Assert.False(style.HasDirtyProperties);
    }

    [Fact]
    public void PropertyRelativeLengthsUseRegisteredTargetsAndCurrentLayout()
    {
        using var ui = RmlUi.Create();
        var custom = ui.RegisterStyleProperty("line-inset", "50%", "length_percent", relativeTarget: RmlRelativeTarget.LineHeight);
        using var context = ui.CreateContext("definition-relative-length", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="parent" style="display: block; width: 120px; font-size: 15px;">
              <div id="child" style="display: block; font-size: 10px; line-height: 24px;"></div>
            </div></body></rml>
            """).Show();
        context.Update();
        var style = document["child"].GetStyle();
        var half = new RmlNumericValue(50, RmlUnit.Percent);
        Assert.Equal(60f, style.ResolvePropertyRelativeLength(RmlPropertyId.Width, half));
        Assert.Equal(30f, style.ResolvePropertyRelativeLength(RmlPropertyId.FontSize, new(2, RmlUnit.Em)));
        Assert.Equal(12f, style.ResolvePropertyRelativeLength(custom, half));
        Assert.False(style.HasDirtyProperties);

        document["parent"].SetStyle("width", "180px");
        context.Update();
        Assert.Equal(90f, style.ResolvePropertyRelativeLength(RmlPropertyId.Width, half));
        Assert.Equal(12f, style.ResolvePropertyRelativeLength(custom, half));
        Assert.Throws<RmlException>(() => style.ResolvePropertyRelativeLength(RmlPropertyId.Invalid, half));
        Assert.Throws<RmlException>(() => style.ResolvePropertyRelativeLength(custom, new(1, RmlUnit.Deg)));
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => style.ResolvePropertyRelativeLength(custom, half));
    }

    [Theory]
    [InlineData(RmlUnit.Unknown)]
    [InlineData(RmlUnit.Deg)]
    [InlineData(RmlUnit.Rad)]
    [InlineData(RmlUnit.X)]
    public void RelativeLengthRejectsNumericUnitsThatCannotRepresentLengths(RmlUnit unit)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-relative-unit", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='child'/></body></rml>").Show();
        context.Update();
        var style = document["child"].GetStyle();
        Assert.Throws<RmlException>(() => style.ResolveRelativeLength(new(1, unit), RmlRelativeTarget.None));
    }
}
