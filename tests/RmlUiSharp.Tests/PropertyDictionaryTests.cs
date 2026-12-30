namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class PropertyDictionaryTests
{
    [Fact]
    public void TypedDeclarationsAndDefaultsPreserveExplicitValuesAndVariableShorthands()
    {
        using var ui = RmlUi.Create();
        ui.RegisterStyleProperty("panel-gap", "7px", "length");
        using var dictionary = ui.CreatePropertyDictionary();
        Assert.True(dictionary.TryParseDeclaration(RmlPropertyId.Width, "32px"));
        Assert.True(dictionary.TryParseShorthand(RmlShorthandId.Margin, "1px 3px"));
        Assert.False(dictionary.TryParseShorthand(RmlShorthandId.Margin, "9px invalid"));
        Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), dictionary.Get("margin-left")?.NumericValue);
        Assert.False(dictionary.TryParseDeclaration((RmlPropertyId)255, "0px"));
        Assert.False(dictionary.TryParseShorthand(RmlShorthandId.Invalid, "2px"));
        Assert.True(dictionary.TryParseShorthand(RmlShorthandId.Margin, "var(--gap)"));
        Assert.True(dictionary.TryParseDeclaration("--gap", "4px"));
        var source = new RmlPropertySource("layout.rcss", 4, ".panel");
        dictionary.SetSource(source);
        Assert.Same(dictionary, dictionary.SetPropertyDefaults());
        Assert.Equal(ui.GetRegisteredProperties().Count, dictionary.PropertyCount);
        Assert.Equal(new RmlNumericValue(32, RmlUnit.Px), dictionary.Get("width")?.NumericValue);
        Assert.Equal(source, dictionary.Get("width")?.Source);
        Assert.Equal("var(--gap)", dictionary.Get("margin")?.Value);
        Assert.Equal("4px", dictionary.Get("--gap")?.Value);
        Assert.Equal(new RmlNumericValue(7, RmlUnit.Px), dictionary.Get("panel-gap")?.NumericValue);
        Assert.True(dictionary.TryParseDeclaration(ui.GetPropertyId("panel-gap"), "11px"));
        dictionary.SetPropertyDefaults();
        Assert.Equal(new RmlNumericValue(11, RmlUnit.Px), dictionary.Get("panel-gap")?.NumericValue);
    }

    [Fact]
    public void CopiesAndOverridesAllThreeKindsWithNativeSpecificity()
    {
        using var ui = RmlUi.Create();
        using var first = ui.CreatePropertyDictionary();
        using var second = ui.CreatePropertyDictionary();
        using var effective = ui.CreatePropertyDictionary();
        Assert.True(first.IsEmpty);
        Assert.Equal(0, first.PropertyCount);

        Assert.True(first.TryParseDeclaration("width", "10px"));
        Assert.True(first.TryParseDeclaration("--gap", "small"));
        Assert.True(first.TryParseDeclaration("margin", "var(--gap)"));
        Assert.True(second.TryParseDeclaration("width", "20px"));
        Assert.True(second.TryParseDeclaration("--gap", "large"));
        Assert.True(second.TryParseDeclaration("margin", "var(--other)"));
        var source = new RmlPropertySource("styles/layout.rcss", 27, ".layout");
        Assert.Same(second, second.SetSource(source));
        Assert.Equal(second.PropertyCount + 2, second.Snapshot().Count);
        Assert.All(second.Snapshot(), item => Assert.Equal(source, item.Source));

        effective.Import(first, 10).Import(second, 0).Merge(second, 10);
        Assert.Equal(new RmlNumericValue(10, RmlUnit.Px), Assert.IsType<RmlStyleProperty>(effective.Get("width")).NumericValue);
        Assert.Equal("small", effective.Get("--gap")?.Value);
        Assert.Equal("var(--gap)", effective.Get("margin")?.Value);

        effective.Import(second, 10); // Equal incoming specificity wins.
        Assert.Equal(new RmlNumericValue(20, RmlUnit.Px), Assert.IsType<RmlStyleProperty>(effective.Get("width")).NumericValue);
        Assert.Equal("large", effective.Get("--gap")?.Value);
        var shorthand = Assert.IsType<RmlStyleProperty>(effective.Get("margin"));
        Assert.Equal(RmlUnit.VarExpression, shorthand.Unit);
        Assert.Equal("var(--other)", shorthand.Value);
        Assert.Equal(source, shorthand.Source);
        Assert.Equal(10, shorthand.Specificity);
        effective.Import(second, int.MaxValue);
        Assert.Throws<RmlException>(() => effective.Merge(effective, 1));
        Assert.Equal(int.MaxValue, effective.Get("margin")?.Specificity);

        Assert.True(effective.CopyFrom(first, "width"));
        Assert.True(effective.CopyFrom(first, "--gap"));
        Assert.True(effective.CopyFrom(first, "margin"));
        Assert.Equal("small", effective.Get("--gap")?.Value);
        Assert.Null(effective.Get("margin")?.Source);
        Assert.False(effective.CopyFrom(first, "--missing"));
        Assert.True(effective.Remove("margin"));
        Assert.True(effective.Remove("--gap"));
        Assert.True(effective.Remove("width"));
        Assert.False(effective.Remove("width"));
        Assert.Null(effective.Get("margin"));
        effective.Clear();
        Assert.True(effective.IsEmpty);
    }

    [Fact]
    public void RegisteredIdsAddressOrdinaryAndUnresolvedShorthandEntries()
    {
        using var ui = RmlUi.Create();
        using var source = ui.CreatePropertyDictionary();
        using var copy = ui.CreatePropertyDictionary();
        var custom = ui.RegisterStyleProperty("dictionary-id-length", "1px", "length");
        Assert.True(source.TryParseDeclaration(custom, "20px"));
        Assert.True(source.TryParseDeclaration(RmlPropertyId.Width, "24px"));
        Assert.True(source.TryParseDeclaration(RmlShorthandId.Margin, "4px"));
        Assert.Null(source.Get(RmlShorthandId.Margin));
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), source.Get(RmlPropertyId.MarginLeft)?.NumericValue);
        Assert.True(source.TryParseDeclaration(RmlShorthandId.Padding, "var(--gap)"));
        Assert.False(source.TryParseDeclaration(RmlPropertyId.Width, "wrong"));
        Assert.Equal(new RmlNumericValue(24, RmlUnit.Px), source.Get(RmlPropertyId.Width)?.NumericValue);
        Assert.True(copy.CopyFrom(source, custom));
        Assert.True(copy.CopyFrom(source, RmlShorthandId.Padding));
        Assert.Equal(new RmlNumericValue(20, RmlUnit.Px), copy.Get(custom)?.NumericValue);
        Assert.Equal("var(--gap)", copy.Get(RmlShorthandId.Padding)?.Value);
        Assert.True(copy.Remove(custom));
        Assert.True(copy.Remove(RmlShorthandId.Padding));
        Assert.Null(copy.Get(custom));
        Assert.Null(copy.Get(RmlShorthandId.Padding));
        Assert.False(copy.CopyFrom(source, RmlShorthandId.Margin));
        Assert.False(copy.Remove(RmlShorthandId.Margin));
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), source.Get(RmlPropertyId.MarginLeft)?.NumericValue);

        Assert.False(copy.TryParseDeclaration(RmlPropertyId.Invalid, "1px"));
        Assert.False(copy.TryParseDeclaration(RmlShorthandId.Invalid, "1px"));
        Assert.Null(copy.Get(RmlPropertyId.Invalid));
        Assert.Null(copy.Get(RmlShorthandId.Invalid));
        Assert.False(copy.Remove(RmlPropertyId.Invalid));
        Assert.False(copy.Remove(RmlShorthandId.Invalid));
        Assert.False(copy.CopyFrom(source, RmlPropertyId.Invalid));
        Assert.False(copy.CopyFrom(source, RmlShorthandId.Invalid));
        source.Dispose();
        Assert.Throws<ObjectDisposedException>(() => copy.CopyFrom(source, RmlPropertyId.Invalid));
        Assert.Throws<ObjectDisposedException>(() => copy.CopyFrom(source, RmlShorthandId.Invalid));
        copy.Dispose();
        Assert.Throws<ObjectDisposedException>(() => copy.Get(RmlPropertyId.Invalid));
        Assert.Throws<ObjectDisposedException>(() => copy.Get(RmlShorthandId.Invalid));
        Assert.Throws<ObjectDisposedException>(() => copy.TryParseDeclaration(RmlPropertyId.Width, "4px"));
        Assert.Throws<ObjectDisposedException>(() => copy.TryParseDeclaration(RmlShorthandId.Margin, "4px"));
    }

    [Fact]
    public void AppliesNativeDeclarationsAndRetainsConcreteValuesWithoutReparsing()
    {
        using var ui = RmlUi.Create();
        var calls = 0;
        ui.RegisterStyleParser("dictionary-batch-parser", (value, _) =>
        {
            calls++;
            return value == "small" ? RmlParserValue.FromNumber(5, RmlUnit.Px) : null;
        });
        var custom = ui.RegisterStyleProperty("dictionary-batch-value", "small", "dictionary-batch-parser");
        using var context = ui.CreateContext("dictionary-batch", 200, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='first'/><div id='second'/></body></rml>").Show();
        var first = document["first"];
        var second = document["second"];
        first.SetStyle("height", "19px").SetStyle("--size", "38px");
        second.SetStyle("--size", "48px");
        using var dictionary = ui.CreatePropertyDictionary();
        Assert.True(dictionary.TryParseDeclaration(custom, "small"));
        Assert.True(dictionary.TryParseDeclaration(RmlShorthandId.Margin, "2px 6px"));
        Assert.True(dictionary.TryParseDeclaration(RmlPropertyId.Width, "var(--size)"));
        Assert.True(dictionary.TryParseDeclaration(RmlPropertyId.Opacity, "0.5"));
        var source = new RmlPropertySource("styles/batch.rcss", 9, ".batch");
        dictionary.SetSource(source);
        var parsedCalls = calls;
        Assert.True(dictionary.TryGetParsedProperty(custom, out var retained));
        using var property = Assert.IsType<RmlParsedProperty>(retained);
        Assert.Equal(source, property.Value.Source);
        Assert.Equal(new RmlNumericValue(5, RmlUnit.Px), property.Value.NumericValue);
        Assert.False(dictionary.TryGetParsedProperty(RmlPropertyId.Width, out var variable));
        Assert.Null(variable);
        Assert.False(dictionary.TryGetParsedProperty(RmlPropertyId.Invalid, out _));
        Assert.False(dictionary.TryGetParsedProperty(RmlPropertyId.Height, out _));

        Assert.Same(first, first.SetStyles(dictionary));
        Assert.Same(second, second.SetStyles(dictionary));
        dictionary.Clear();
        dictionary.Dispose();
        context.Update();
        Assert.Equal(parsedCalls, calls);
        Assert.Equal(new RmlNumericValue(38, RmlUnit.Px), first.GetStyleProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Equal(new RmlNumericValue(48, RmlUnit.Px), second.GetStyleProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Equal(new RmlNumericValue(19, RmlUnit.Px), first.GetLocalStyleProperty(RmlPropertyId.Height)?.NumericValue);
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px), first.GetLocalStyleProperty(RmlPropertyId.MarginLeft)?.NumericValue);
        Assert.Equal(source, first.GetLocalStyleProperty(custom)?.Source);
        Assert.Equal(new RmlNumericValue(0.5f, RmlUnit.Number), second.GetLocalStyleProperty(RmlPropertyId.Opacity)?.NumericValue);
        first.RemoveStyle(custom);
        first.SetStyle(property);
        Assert.Equal(parsedCalls, calls);
        Assert.Equal(source, first.GetLocalStyleProperty(custom)?.Source);
        Assert.Throws<ObjectDisposedException>(() => dictionary.TryGetParsedProperty(custom, out _));
        Assert.Throws<ObjectDisposedException>(() => first.SetStyles(dictionary));
    }

    [Fact]
    public void RetainedDictionaryValuesRemainValidAnimationEndpointsAfterDictionaryDisposal()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dictionary-animation", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box' style='opacity:0'/></body></rml>").Show();
        context.Update();
        var box = document["box"];
        using var dictionary = ui.CreatePropertyDictionary();
        Assert.True(dictionary.TryParseDeclaration(RmlPropertyId.Opacity, "1"));
        Assert.True(dictionary.TryGetParsedProperty(RmlPropertyId.Opacity, out var end));
        using var target = Assert.IsType<RmlParsedProperty>(end);
        dictionary.Dispose();
        Assert.True(box.Animate(target, TimeSpan.FromSeconds(1)));
        Assert.True(box.AddAnimationKey(target, TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void BatchApplyResolvesPendingShorthandsAndInvalidatesInheritedVariableUsers()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dictionary-inline", 200, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#box {display:block; width:75px; margin:6px;}</style></head>
            <body><div id="box" style="height:19px; --gap:99px; --Size:21px">
                <div id="child" style="display:block; width:var(--Size); height:8px"></div>
            </div></body></rml>
            """).Show();
        var box = document["box"];
        var child = document["child"];
        var style = box.GetStyle();
        context.Update();
        Assert.Equal(21f, child.Bounds.Width);

        using var parsed = ui.CreatePropertyDictionary();
        Assert.True(parsed.TryParseDeclaration("--Gap", "4px 8px"));
        Assert.True(parsed.TryParseDeclaration("--Size", "36px"));
        Assert.True(parsed.TryParseDeclaration(RmlShorthandId.Margin, "var(--Gap)"));
        Assert.True(parsed.TryParseDeclaration(RmlPropertyId.MarginRight, "11px"));
        Assert.True(parsed.TryParseDeclaration(RmlPropertyId.Width, "50px"));
        var source = new RmlPropertySource("styles/batch.rcss", 9, ".batch");
        parsed.SetSource(source);
        using var incoming = ui.CreatePropertyDictionary();
        incoming.Merge(parsed, 40);
        var gap = incoming.Get("--Gap")!;
        var margin = incoming.Get(RmlShorthandId.Margin)!;

        Assert.Same(box, box.SetStyles(incoming));
        Assert.True(style.HasDirtyProperties);
        incoming.Clear();
        context.Update();
        Assert.Equal(50f, box.Bounds.Width);
        Assert.Equal(19f, box.Bounds.Height);
        Assert.Equal(36f, child.Bounds.Width);
        Assert.Equal(new RmlNumericValue(8, RmlUnit.Px), box.GetStyleProperty(RmlPropertyId.MarginLeft)?.NumericValue);
        Assert.Equal(new RmlNumericValue(11, RmlUnit.Px), box.GetStyleProperty(RmlPropertyId.MarginRight)?.NumericValue);
        Assert.Equal("99px", style.GetSpecifiedCustomProperty("--gap")?.Value);
        using var applied = style.CopyInlineDeclarations();
        Assert.Equal(source, applied.Get("--Gap")?.Source);
        Assert.Equal(gap.Specificity, applied.Get("--Gap")?.Specificity);
        Assert.Equal(source, applied.Get(RmlShorthandId.Margin)?.Source);
        Assert.Equal(margin.Specificity, applied.Get(RmlShorthandId.Margin)?.Specificity);
        Assert.Equal(RmlUnit.ShorthandPlaceholder, applied.Get(RmlPropertyId.MarginLeft)?.Unit);

        Assert.True(incoming.TryParseDeclaration("--Gap", "5px"));
        Assert.True(incoming.TryParseDeclaration("--Size", "43px"));
        box.SetStyles(incoming);
        context.Update();
        Assert.Equal(43f, child.Bounds.Width);
        Assert.Equal(new RmlNumericValue(5, RmlUnit.Px), box.GetStyleProperty(RmlPropertyId.MarginLeft)?.NumericValue);
        Assert.Equal(new RmlNumericValue(11, RmlUnit.Px), box.GetStyleProperty(RmlPropertyId.MarginRight)?.NumericValue);
        Assert.Equal(incoming.Get("--Gap")?.Specificity, style.GetSpecifiedCustomProperty("--Gap")?.Specificity);
    }

    [Fact]
    public void BatchApplyRejectsAnOrphanedShorthandPlaceholderWithoutChangingLiveStyle()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("dictionary-reject", 200, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box' style='width:11px; --Gap:1px'/></body></rml>").Show();
        var box = document["box"];
        var style = box.GetStyle();
        context.Update();
        using var dictionary = ui.CreatePropertyDictionary();
        Assert.Throws<ArgumentNullException>(() => box.SetStyles(null!));
        Assert.Same(box, box.SetStyles(dictionary));
        Assert.True(dictionary.TryParseDeclaration(RmlPropertyId.Width, "32px"));
        Assert.True(dictionary.TryParseDeclaration("--Gap", "4px"));
        Assert.True(dictionary.TryParseDeclaration(RmlShorthandId.Margin, "var(--Gap)"));
        Assert.False(dictionary.TryGetParsedProperty(RmlPropertyId.MarginLeft, out _));
        Assert.True(dictionary.Remove(RmlShorthandId.Margin));

        Assert.Throws<RmlException>(() => box.SetStyles(dictionary));
        Assert.False(style.HasDirtyProperties);
        Assert.Equal(new RmlNumericValue(11, RmlUnit.Px), box.GetLocalStyleProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Equal("1px", style.GetSpecifiedCustomProperty("--Gap")?.Value);
        foreach (var id in ui.GetShorthandUnderlyingProperties(RmlShorthandId.Margin))
            Assert.True(dictionary.Remove(id));
        box.SetStyles(dictionary);
        Assert.Equal(new RmlNumericValue(32, RmlUnit.Px), box.GetLocalStyleProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Equal("4px", style.GetSpecifiedCustomProperty("--Gap")?.Value);
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => box.SetStyles(dictionary));
    }

    [Fact]
    public void ReplacingInlineStylesRestoresTheSavedCascadeAndDropsTemporaryDeclarations()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("replace-inline", 200, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#box { display:block; width:75px; margin:6px; --Size:9px; }</style></head>
            <body><div id="box"><div id="child" style="display:block; width:var(--Size); height:8px;"/></div></body></rml>
            """).Show();
        var box = document["box"];
        var child = document["child"];
        var style = box.GetStyle();
        using var original = ui.CreatePropertyDictionary();
        Assert.True(original.TryParseDeclaration("--Size", "21px"));
        Assert.True(original.TryParseDeclaration("--Pad", "2px"));
        Assert.True(original.TryParseShorthand(RmlShorthandId.Padding, "var(--Pad)"));
        Assert.True(original.TryParseDeclaration(RmlPropertyId.MarginLeft, "11px"));
        var source = new RmlPropertySource("styles/saved.rcss", 27, "#box");
        box.SetStyles(original.SetSource(source));
        context.Update();
        using var saved = style.CopyInlineDeclarations();
        Assert.Equal(21f, child.Bounds.Width);

        box.SetStyle("--Gap", "12px 8px").SetStyle("--Size", "36px")
            .SetStyle(RmlShorthandId.Margin, "var(--Gap)").SetStyle(RmlPropertyId.Width, "50px");
        context.Update();
        Assert.Equal(50f, box.GetBox().Content.X);
        Assert.Equal(36f, child.Bounds.Width);

        box.SetStyles(saved);
        context.Update();
        Assert.Equal(50f, box.GetBox().Content.X);
        Assert.Equal(new RmlNumericValue(12, RmlUnit.Px), style.GetResolvedLocalProperty(RmlPropertyId.MarginTop)?.NumericValue);
        Assert.NotNull(style.GetSpecifiedShorthand(RmlShorthandId.Margin));

        Assert.Same(box, box.ReplaceInlineStyles(saved));
        Assert.True(style.HasDirtyProperties);
        saved.Clear();
        context.Update();
        Assert.Equal(75f, box.GetBox().Content.X);
        Assert.Equal(21f, child.Bounds.Width);
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px), style.GetResolvedLocalProperty(RmlPropertyId.MarginTop)?.NumericValue);
        Assert.Equal(new RmlNumericValue(2, RmlUnit.Px), style.GetResolvedLocalProperty(RmlPropertyId.PaddingLeft)?.NumericValue);
        Assert.Null(style.GetSpecifiedShorthand(RmlShorthandId.Margin));
        Assert.Null(style.GetSpecifiedCustomProperty("--Gap"));
        using var restored = style.CopyInlineDeclarations();
        Assert.Equal(original.Get(RmlPropertyId.MarginLeft), restored.Get(RmlPropertyId.MarginLeft));
        Assert.Equal(original.Get(RmlShorthandId.Padding), restored.Get(RmlShorthandId.Padding));
        Assert.Equal(original.Get("--Size"), restored.Get("--Size"));

        box.ReplaceInlineStyles(saved);
        context.Update();
        using var empty = style.CopyInlineDeclarations();
        Assert.True(empty.IsEmpty);
        Assert.Equal(75f, box.GetBox().Content.X);
        Assert.Equal(9f, child.Bounds.Width);
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px), style.GetResolvedLocalProperty(RmlPropertyId.MarginLeft)?.NumericValue);
    }

    [Fact]
    public void InvalidInlineReplacementLeavesOriginalDeclarationsAndDirtyStateIntact()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("replace-inline-invalid", 200, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div id="box" style="display:block; width:31px; --Gap:4px; padding:var(--Gap);"/></body></rml>
            """).Show();
        var box = document["box"];
        var style = box.GetStyle();
        context.Update();
        using var original = style.CopyInlineDeclarations();
        using var invalid = ui.CreatePropertyDictionary();
        Assert.True(invalid.TryParseShorthand(RmlShorthandId.Margin, "var(--Gap)"));
        Assert.True(invalid.Remove(RmlShorthandId.Margin));
        Assert.Throws<ArgumentNullException>(() => box.ReplaceInlineStyles(null!));
        Assert.Throws<RmlException>(() => box.ReplaceInlineStyles(invalid));
        Assert.False(style.HasDirtyProperties);
        using var afterward = style.CopyInlineDeclarations();
        Assert.Equal(original.Get(RmlPropertyId.Width), afterward.Get(RmlPropertyId.Width));
        Assert.Equal(original.Get("--Gap"), afterward.Get("--Gap"));
        Assert.Equal(original.Get(RmlShorthandId.Padding), afterward.Get(RmlShorthandId.Padding));
        Assert.Equal(31f, box.GetBox().Content.X);
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), style.GetResolvedLocalProperty(RmlPropertyId.PaddingLeft)?.NumericValue);
    }

    [Fact]
    public void FormatsOrdinaryPropertiesInNativeIdOrder()
    {
        using var ui = RmlUi.Create();
        using var dictionary = ui.CreatePropertyDictionary();
        Assert.Equal(string.Empty, dictionary.Format());
        Assert.True(dictionary.TryParseDeclaration("--size", "7px"));
        Assert.Equal(string.Empty, dictionary.Format());

        Assert.True(dictionary.TryParseDeclaration("height", "7px"));
        Assert.True(dictionary.TryParseDeclaration("width", "auto"));
        Assert.Equal("width: auto;height: 7px", dictionary.Format());
        Assert.Equal("width: auto\nheight: 7px", dictionary.Format(delimiter: '\n'));
        Assert.Equal("auto|7px", dictionary.Format(includeNames: false, delimiter: '|'));
        Assert.Throws<ArgumentOutOfRangeException>(() => dictionary.Format(delimiter: '\0'));
        Assert.Throws<ArgumentOutOfRangeException>(() => dictionary.Format(delimiter: '\u00b7'));

        dictionary.Dispose();
        Assert.Throws<ObjectDisposedException>(() => dictionary.Format());
    }

    [Fact]
    public void HoldsCopiesRejectsPartialParsesAndReleasesWithTheSession()
    {
        using var ui = RmlUi.Create();
        using var dictionary = ui.CreatePropertyDictionary();
        Assert.True(ui.TryParseProperty(RmlPropertyId.Width, "24px", out var width));
        using (width) Assert.Same(dictionary, dictionary.Set(width));
        Assert.Throws<ObjectDisposedException>(() => dictionary.Set(width));
        Assert.True(dictionary.TryParseDeclaration("margin", "3px"));
        Assert.False(dictionary.TryParseDeclaration("margin", "1px invalid"));
        Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), dictionary.Get("margin-left")?.NumericValue);
        Assert.Equal(new RmlNumericValue(24, RmlUnit.Px), dictionary.Get("width")?.NumericValue);
        var error = new FormatException("custom parse failure");
        ui.RegisterStyleParser("dictionary-parser", (value, _) => value == "boom" ? throw error : RmlParserValue.FromString(value));
        ui.RegisterStyleProperty("dictionary-value", "ok", "dictionary-parser");
        Assert.True(dictionary.TryParseDeclaration("dictionary-value", "initial"));
        Assert.Same(error, Assert.Throws<FormatException>(() => dictionary.TryParseDeclaration("dictionary-value", "boom")));
        Assert.Equal("initial", dictionary.Get("dictionary-value")?.Value);

        ui.RegisterStyleParser("dictionary-length", (value, _) => value == "3px" ? throw error : null);
        ui.RegisterStylePropertyWithParsers("dictionary-length-value", "2px", [new("dictionary-length"), new("length")]);
        Assert.True(dictionary.TryParseDeclaration("dictionary-length-value", "4px"));
        // The native fallback accepts 3px after the managed parser fails. Check still rejects the prepared dictionary.
        Assert.Same(error, Assert.Throws<FormatException>(() => dictionary.TryParseDeclaration("dictionary-length-value", "3px")));
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), dictionary.Get("dictionary-length-value")?.NumericValue);

        using (var copy = ui.CreatePropertyDictionary())
        {
            Assert.True(copy.CopyFrom(dictionary, "dictionary-length-value"));
            Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), copy.Get("dictionary-length-value")?.NumericValue);
            Assert.True(copy.Remove("dictionary-length-value"));
        }

        var beforeDisposal = dictionary.Snapshot();
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => dictionary.Get("width"));
        Assert.Equal(new RmlNumericValue(24, RmlUnit.Px), beforeDisposal.Single(item => item.Name == "width").NumericValue);
    }
}
