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
