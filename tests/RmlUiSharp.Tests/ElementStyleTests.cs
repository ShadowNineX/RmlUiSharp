namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementStyleTests
{
    private const string Markup = """
        <rml><head><style>
          #parent { color: #ff0000; width: 120px; }
          .panel { height: 35px; position: relative; display: block; float: right; }
        </style></head><body><div id="parent"><div id="child" class="panel"/></div></body></rml>
        """;

    [Fact]
    public void PropertySnapshotsDistinguishInlineRulesAndInheritance()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("style-properties", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup, "styles-test.rml").Show();
        context.Update();
        var parent = document["parent"];
        var child = document["child"];
        child.SetStyle("width", "42px");

        var inline = Assert.Single(child.GetLocalStyleProperties(), p => p.Name == "width");
        Assert.Equal(RmlUnit.Px, inline.Unit);
        Assert.Equal(new RmlNumericValue(42, RmlUnit.Px), inline.NumericValue);
        Assert.Equal(42f, Assert.IsType<float>(inline.Value));
        Assert.Equal(inline.Text, inline.ToString());
        Assert.Equal(inline, child.GetLocalStyleProperty("width"));
        Assert.DoesNotContain(child.GetLocalStyleProperties(), p => p.Name == "height");
        var rule = child.GetLocalStyleProperty("height");
        Assert.NotNull(rule);
        Assert.Equal(new RmlNumericValue(35, RmlUnit.Px), rule.NumericValue);
        Assert.NotNull(rule.Source);
        Assert.True(rule.Source.LineNumber > 0);
        Assert.NotEmpty(rule.Source.RuleName);
        Assert.Contains("height", child.IterateLocalProperties().Select(p => p.Name));
        Assert.NotNull(child.GetStyleProperty("color"));
        Assert.Null(child.GetLocalStyleProperty("color"));
        Assert.Null(child.GetStyleProperty("not-a-real-property"));
        Assert.Null(child.GetLocalStyleProperty("not-a-real-property"));
        Assert.Contains(parent.IterateLocalProperties(child), p => p.Name == "color");
        Assert.DoesNotContain(parent.IterateLocalProperties(child), p => p.Name == "width");

        child.SetStyle("width", "70px");
        Assert.Equal(new RmlNumericValue(42, RmlUnit.Px), inline.NumericValue);
        Assert.Equal(new RmlNumericValue(70, RmlUnit.Px), child.GetLocalStyleProperty("width")!.NumericValue);
        Assert.Equal(RmlPosition.Relative, child.Position);
        Assert.Equal(RmlDisplay.Block, child.Display);
        Assert.Equal(RmlFloat.Right, child.Float);
    }

    [Fact]
    public void TypedPropertyReadsConvertOwnedValuesAndUseTheFallbackWhenUnavailable()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("typed-style", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var child = document["child"]
            .SetStyle("--typed-width", "42.75em")
            .SetStyle("width", "var(--typed-width)")
            .SetStyle("font-family", "123px")
            .SetStyle("transform", "translateX(10px)");
        context.Update();

        Assert.Equal(42.75, child.GetStyleProperty("width", -1d));
        Assert.Equal(42, child.GetStyleProperty(RmlPropertyId.Width, -1));
        Assert.Equal("123px", child.GetStyleProperty(RmlPropertyId.FontFamily, ""));
        Assert.Equal(123, child.GetStyleProperty("font-family", -1));
        Assert.Equal(RmlDisplay.Block, child.GetStyleProperty(RmlPropertyId.Display, RmlDisplay.None));
        Assert.Equal(new RmlColor(255, 0, 0, 255), child.GetStyleProperty("color", default(RmlColor)));
        Assert.Equal(-1, child.GetStyleProperty("color", -1));
        Assert.Equal(-1, child.GetStyleProperty("not-a-real-property", -1));
        Assert.Equal(-1, child.GetStyleProperty(default(RmlPropertyId), -1));
        Assert.Equal(RmlUnit.Transform, child.GetStyleProperty(RmlPropertyId.Transform)?.Unit);
        Assert.Equal("opaque", child.GetStyleProperty(RmlPropertyId.Transform, "opaque"));
    }

    [Fact]
    public void LocalCollectionsAreEmptyWhenNoPropertiesAreSpecified()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("empty-style", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='empty'/></body></rml>").Show();
        context.Update();
        var element = document["empty"];
        Assert.Empty(element.GetLocalStyleProperties());
        Assert.Empty(element.IterateLocalProperties());
    }

    [Fact]
    public void RemovingNamesClearsVariableShorthandsAndRevealsRuleValues()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("style-names", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#panel { margin-left: 3px; height: var(--height, 7px); }</style></head>
            <body><div id="panel" style="--height: 34px; --spacing: 10px 20px; margin: var(--spacing)"/></body></rml>
            """).Show();
        context.Update();

        var panel = document["panel"];
        var original = panel.IterateLocalProperties();
        var shorthand = Assert.Single(original, property => property.Name == "margin");
        Assert.Equal("var(--spacing)", shorthand.Text);
        Assert.Contains(original, property => property.Name == "--height");
        Assert.Equal(20, panel.GetComputedStyle().GetNumber("margin-left"));
        Assert.Equal(34, panel.GetComputedStyle().Height.Value);

        Assert.Same(panel, panel.RemoveStyle("margin").RemoveStyle("--height"));
        context.Update();

        var updated = panel.IterateLocalProperties();
        Assert.DoesNotContain(updated, property => property.Name is "margin" or "--height");
        var rule = Assert.Single(updated, property => property.Name == "margin-left");
        Assert.NotNull(rule.Source);
        Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), rule.NumericValue);
        Assert.Equal(3, panel.GetComputedStyle().GetNumber("margin-left"));
        Assert.Equal(7, panel.GetComputedStyle().Height.Value);
        Assert.Equal("var(--spacing)", shorthand.Text);
    }

    [Fact]
    public void NumericResolutionUsesNativeUnitsAndBaseValue()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("style-numeric", 200, 100);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var element = document["child"];
        Assert.Equal(12, element.ResolveLength(new(12, RmlUnit.Px)));
        Assert.Equal(20, element.ResolveLength(new(10, RmlUnit.Vw)));
        Assert.Equal(10, element.ResolveLength(new(10, RmlUnit.Vh)));
        Assert.Equal(0, element.ResolveLength(new(50, RmlUnit.Percent)));
        Assert.Equal(25, element.ResolveNumericValue(new(25, RmlUnit.Percent), 100));
        Assert.Equal(20, element.ResolveNumericValue(new(2, RmlUnit.Number), 10));
        Assert.Equal(3, element.ResolveNumericValue(new(3, RmlUnit.X), 10));
        Assert.Equal(0, element.ResolveNumericValue(new(8, RmlUnit.Unknown), 10));
        Assert.InRange(element.ResolveNumericValue(new(180, RmlUnit.Deg), 0), 3.1415f, 3.1417f);
    }

    [Fact]
    public void DeclarationParserExpandsShorthandsAndReportsInvalidDeclarations()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParsePropertyDeclaration("margin", "1px 2px 3px 4px", out var margin));
        Assert.Equal(4, margin.Count);
        Assert.Equal(new RmlNumericValue(1, RmlUnit.Px), margin.Single(p => p.Name == "margin-top").NumericValue);
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), margin.Single(p => p.Name == "margin-left").NumericValue);
        Assert.True(ui.TryParsePropertyDeclaration("color", "#123456", out var color));
        var foreground = Assert.Single(color);
        Assert.Equal(RmlUnit.Color, foreground.Unit);
        Assert.Equal(new RmlColor(0x12, 0x34, 0x56, 255), foreground.Value);
        Assert.Equal(default, foreground.NumericValue);
        Assert.Null(foreground.Source);
        Assert.False(ui.TryParsePropertyDeclaration("width", "not-a-width", out var failed));
        Assert.Empty(failed);
        Assert.False(ui.TryParsePropertyDeclaration("not-a-property", "12px", out var unknown));
        Assert.Empty(unknown);
        Assert.Throws<ArgumentException>(() => ui.TryParsePropertyDeclaration("", "12px", out _));
        Assert.Throws<ArgumentException>(() => ui.TryParsePropertyDeclaration("width", "bad\0value", out _));
    }

    [Fact]
    public void TypedDeclarationParsingPreservesVariablesAndSessionRegistrations()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParsePropertyDeclaration(RmlPropertyId.Width, "var(--width)", out var longhand));
        var width = Assert.Single(longhand);
        Assert.Equal("width", width.Name);
        Assert.Equal(RmlUnit.VarExpression, width.Unit);
        Assert.Equal("var(--width)", width.Value);
        Assert.True(ui.TryParseShorthandDeclaration(RmlShorthandId.Margin, "var(--margin)", out var shorthand));
        Assert.Contains(shorthand, p => p.Name == "margin" && p.Unit == RmlUnit.VarExpression && Equals(p.Value, "var(--margin)"));
        Assert.Equal(4, shorthand.Count(p => p.Unit == RmlUnit.ShorthandPlaceholder));

        var error = new FormatException("typed declaration parser failed");
        ui.RegisterStyleParser("preview-size", (value, _) => value == "fail" ? throw error : RmlParserValue.FromNumber(7, RmlUnit.Px));
        var customLonghand = ui.RegisterStyleProperty("preview-extent", "default", "preview-size");
        var customShorthand = ui.RegisterStyleShorthand("preview-box", ["preview-extent"], RmlShorthandType.RecursiveRepeat);
        Assert.Same(error, Assert.Throws<FormatException>(() => ui.TryParsePropertyDeclaration(customLonghand, "fail", out _)));
        Assert.Same(error, Assert.Throws<FormatException>(() => ui.TryParseShorthandDeclaration(customShorthand, "fail", out _)));
        Assert.True(ui.TryParseShorthandDeclaration(customShorthand, "ok", out var custom));
        var extent = Assert.Single(custom);
        Assert.Equal("preview-extent", extent.Name);
        Assert.Equal(new RmlNumericValue(7, RmlUnit.Px), extent.NumericValue);
    }

    [Fact]
    public void TypedDeclarationParsingRejectsInvalidIdsAndValues()
    {
        using var ui = RmlUi.Create();
        Assert.False(ui.TryParsePropertyDeclaration(RmlPropertyId.Invalid, "2px", out var invalid));
        Assert.Empty(invalid);
        Assert.False(ui.TryParsePropertyDeclaration((RmlPropertyId)255, "2px", out var unknown));
        Assert.Empty(unknown);
        Assert.False(ui.TryParsePropertyDeclaration(RmlPropertyId.Width, "invalid", out var rejected));
        Assert.Empty(rejected);
        Assert.False(ui.TryParseShorthandDeclaration((RmlShorthandId)255, "2px", out var unknownShorthand));
        Assert.Empty(unknownShorthand);
        Assert.False(ui.TryParseShorthandDeclaration(RmlShorthandId.Margin, "1px 2px invalid", out var invalidShorthand));
        Assert.Empty(invalidShorthand);
    }

    [Fact]
    public void ResolutionUsesTheCurrentFontsAndDensity()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("units", 200, 200);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="font-size: 15px"><div id="target" style="font-size: 10px"/></body></rml>
            """).Show();
        var target = document["target"];
        context.SetScale(2).Update();
        Assert.Equal(15, target.ResolveLength(new(1, RmlUnit.Rem)));
        Assert.Equal(20, target.ResolveLength(new(2, RmlUnit.Em)));
        Assert.Equal(6, target.ResolveLength(new(3, RmlUnit.Dp)));
        Assert.Equal(192, target.ResolveLength(new(1, RmlUnit.Inch)));
        Assert.Equal(192f, target.ResolveLength(new(2.54f, RmlUnit.Cm)), tolerance: .001f);
        Assert.Equal(192f, target.ResolveLength(new(25.4f, RmlUnit.Mm)), tolerance: .001f);
        Assert.Equal(192f, target.ResolveLength(new(72, RmlUnit.Pt)), tolerance: .001f);
        Assert.Equal(192f, target.ResolveLength(new(6, RmlUnit.Pc)), tolerance: .001f);
        Assert.Equal(2, target.ResolveNumericValue(new(2, RmlUnit.Rad), 100));
        context.SetScale(1).Update();
        Assert.Equal(3, target.ResolveLength(new(3, RmlUnit.Dp)));
    }

    [Fact]
    public void VariablesKeepTheirSourceExpressionAndResolveOnUpdate()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParsePropertyDeclaration("--spacing", "5px", out var custom));
        Assert.Equal("5px", Assert.Single(custom).Value);
        Assert.True(ui.TryParsePropertyDeclaration("margin", "var(--spacing)", out var shorthand));
        Assert.Contains(shorthand, p => p.Name == "margin" && p.Unit == RmlUnit.VarExpression);
        Assert.Equal(4, shorthand.Count(p => p.Unit == RmlUnit.ShorthandPlaceholder));
        using var context = ui.CreateContext("variables", 200, 200);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        var child = document["child"];
        child.SetStyle("--size", "15px").SetStyle("width", "var(--size)");
        context.Update();
        Assert.Equal("15px", child.GetLocalStyleProperty("--size")?.Value);
        Assert.Equal(RmlUnit.VarExpression, child.GetLocalStyleProperty("width")?.Unit);
        Assert.Equal(new RmlNumericValue(15, RmlUnit.Px), child.GetStyleProperty("width")?.NumericValue);
        child.SetStyle("--size", "20px");
        context.Update();
        Assert.Equal(new RmlNumericValue(20, RmlUnit.Px), child.GetStyleProperty("width")?.NumericValue);
    }

    [Fact]
    public void InvalidValuesCrossDocumentFiltersAndDisposedElementsAreRejected()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("style-invalid", 100, 100);
        var document = context.LoadDocumentFromMemory(Markup).Show();
        using var other = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        var element = document["parent"];
        Assert.Throws<ArgumentException>(() => element.IterateLocalProperties(other["child"]));
        Assert.ThrowsAny<ArgumentException>(() => element.ResolveLength(new(float.NaN, RmlUnit.Px)));
        Assert.ThrowsAny<ArgumentException>(() => element.ResolveNumericValue(new(1, RmlUnit.Px), float.PositiveInfinity));
        Assert.ThrowsAny<ArgumentException>(() => element.ResolveNumericValue(new(1, (RmlUnit)int.MaxValue), 1));
        Assert.ThrowsAny<ArgumentException>(() => element.ResolveLength(new(1, RmlUnit.String)));
        Assert.ThrowsAny<ArgumentException>(() => element.ResolveNumericValue(new(1, RmlUnit.Color), 1));
        Assert.ThrowsAny<ArgumentException>(() => element.GetStyleProperty("bad\0name"));
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => element.GetStyleProperty("width"));
        Assert.Throws<ObjectDisposedException>(() => element.GetLocalStyleProperties());
        Assert.Throws<ObjectDisposedException>(() => element.IterateLocalProperties());
        Assert.Throws<ObjectDisposedException>(() => element.ResolveLength(new(1, RmlUnit.Px)));
        Assert.Throws<ObjectDisposedException>(() => element.Position);
    }
}
