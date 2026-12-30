namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CustomStyleTests
{
    [Fact]
    public void StandaloneParsersReturnIndependentValuesWithoutRegisteringAProperty()
    {
        var parameters = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["compact"] = -3,
            ["spacious"] = int.MaxValue
        };
        using var ui = RmlUi.Create();
        var registeredBefore = ui.GetRegisteredProperties();
        Assert.True(ui.TryParseStyleValue("keyword", "SPACIOUS", out var keyword, parameters));
        Assert.Equal(RmlUnit.Keyword, keyword.Unit);
        Assert.Equal(int.MaxValue, keyword.Value);
        Assert.Empty(keyword.Name);
        Assert.Equal(-1, keyword.ParserIndex);
        Assert.Null(keyword.Source);
        Assert.True(ui.TryParseStyleValue("length", "18px", out var length));
        Assert.Equal(new RmlNumericValue(18, RmlUnit.Px), length.NumericValue);
        Assert.False(ui.TryParseStyleValue("length", "var(--gap)", out var variable));
        Assert.Null(variable);
        Assert.False(ui.TryParseStyleValue("keyword", "spacious", out var noParameters));
        Assert.Null(noParameters);
        Assert.False(ui.TryParseStyleValue("unknown-parser", "18px", out var unknown));
        Assert.Null(unknown);
        Assert.Equal(registeredBefore, ui.GetRegisteredProperties());

        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ui.TryParseStyleValue("length", "18px", out _));
        Assert.Equal(int.MaxValue, keyword.Value);
    }

    [Fact]
    public void StandaloneManagedParserReceivesTheParameterMapAndPropagatesItsException()
    {
        using var ui = RmlUi.Create();
        var error = new FormatException("standalone parser failed");
        ui.RegisterStyleParser("standalone-probe", (value, parameters) =>
        {
            if (value == "fail") throw error;
            return parameters.TryGetValue(value, out var number) ? RmlParserValue.FromNumber(number, RmlUnit.Px) : null;
        });
        var arguments = new Dictionary<string, int> { ["étroit"] = -7 };
        Assert.Same(error, Assert.Throws<FormatException>(() => ui.TryParseStyleValue("standalone-probe", "fail", out _, arguments)));
        Assert.True(ui.TryParseStyleValue("standalone-probe", "étroit", out var result, arguments));
        Assert.Equal(new RmlNumericValue(-7, RmlUnit.Px), result.NumericValue);
        Assert.Throws<ArgumentException>(() => ui.TryParseStyleValue("standalone-probe", "bad\0value", out _));
        Assert.Throws<ArgumentException>(() => ui.TryParseStyleValue("standalone-probe", "value", out _,
            new Dictionary<string, int> { ["bad\0key"] = 3 }));
    }

    [Fact]
    public void AppendedGlobalParserPreservesConcreteStylesAndHandlesLaterParses()
    {
        const string markup = """
            <rml><head><style>
            #fixed { preview-extent: 5px; }
            #late { preview-extent: preset; }
            #variable { --extent: 3px; preview-extent: var(--extent); }
            </style></head>
            <body><div id="fixed"/><div id="late"/><div id="variable"/></body></rml>
            """;
        using var ui = RmlUi.Create();
        int calls = 0;
        ui.RegisterStyleParser("preview-length", (value, parameters) =>
        {
            calls++;
            return parameters.TryGetValue(value, out var length) ? RmlParserValue.FromNumber(length, RmlUnit.Px) : null;
        });
        var id = ui.RegisterStyleProperty("preview-extent", "2px", "length");
        var defaultValue = ui.GetPropertyDefinition(id)?.DefaultValue;
        using var context = ui.CreateContext("append-parser", 100, 100);
        using var original = context.LoadDocumentFromMemory(markup).Show();
        context.Update();
        Assert.Null(original["late"].GetLocalStyleProperty(id));
        Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), original["variable"].GetStyleProperty(id)?.NumericValue);

        Assert.Same(ui, ui.AddStylePropertyParser(id, "preview-length", "preset=11,5px=90"));
        context.Update();
        Assert.Equal(0, calls);
        Assert.Equal(defaultValue, ui.GetPropertyDefinition(id)?.DefaultValue);
        Assert.Equal(new RmlNumericValue(5, RmlUnit.Px), original["fixed"].GetStyleProperty(id)?.NumericValue);
        Assert.Null(original["late"].GetLocalStyleProperty(id));

        using var later = context.LoadDocumentFromMemory(markup).Show();
        original["variable"].SetStyle("--extent", "preset");
        context.Update();
        Assert.Equal(new RmlNumericValue(11, RmlUnit.Px), later["late"].GetStyleProperty(id)?.NumericValue);
        Assert.Equal(new RmlNumericValue(11, RmlUnit.Px), original["variable"].GetStyleProperty(id)?.NumericValue);
        Assert.Equal(1, later["late"].GetStyleProperty(id)?.ParserIndex);
        Assert.Equal(0, later["fixed"].GetStyleProperty(id)?.ParserIndex);
    }

    [Fact]
    public void ReapplyingPendingShorthandRefreshesNativeLayoutAndPreservesSource()
    {
        const string rules = "#rule { --extent: 25%; preview-size: var(--extent); }";
        const string sourceUrl = "styles/preview.rcss";
        using var ui = RmlUi.Create();
        var extent = ui.RegisterStyleProperty("preview-extent", "2px", "length");
        var shorthand = ui.RegisterStyleShorthand("preview-size", ["preview-extent", "width"], RmlShorthandType.FallThrough);
        using var context = ui.CreateContext("refresh-parser-shorthand", 240, 120);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div style="display: block; width: 120px;">
              <div id="inline" style="display: block; height: 8px;"></div>
              <div id="rule" style="display: block; height: 8px;"></div>
            </div></body></rml>
            """).Show();
        using var sheet = ui.LoadStyleSheetFromMemory(rules, sourceUrl, beginLineNumber: 20);
        document.SetStyleSheetContainer(sheet);

        var inline = document["inline"];
        var rule = document["rule"];
        var inlineStyle = inline.GetStyle();
        var ruleStyle = rule.GetStyle();
        var inlineSource = new RmlPropertySource("styles/generated.rcss", 27, "#inline");
        using var declarations = ui.CreatePropertyDictionary();
        Assert.True(declarations.TryParseDeclaration("--extent", "25%"));
        Assert.True(declarations.TryParseShorthand(shorthand, "var(--extent)"));
        inline.SetStyles(declarations.SetSource(inlineSource));
        context.Update();

        Assert.Equal(30f, inline.Bounds.Width);
        Assert.Equal(30f, rule.Bounds.Width);
        var inlineExpression = Assert.IsType<RmlStyleProperty>(inlineStyle.GetSpecifiedShorthand(shorthand));
        var sheetExpression = Assert.IsType<RmlStyleProperty>(ruleStyle.GetSpecifiedShorthand(shorthand));
        Assert.Equal("var(--extent)", inlineExpression.Value);
        Assert.Equal(inlineSource, inlineExpression.Source);
        Assert.Equal(sourceUrl, sheetExpression.Source?.Path);

        ui.AddStylePropertyParser(extent, "length_percent");
        context.Update();
        Assert.Equal(30f, inline.Bounds.Width);
        Assert.Equal(30f, rule.Bounds.Width);

        using var inlineCopy = inlineStyle.CopyInlineDeclarations();
        inline.SetStyles(inlineCopy);
        context.Update();
        Assert.Equal(120f, inline.Bounds.Width);
        Assert.Equal(new RmlNumericValue(25, RmlUnit.Percent), inlineStyle.GetResolvedLocalProperty(extent)?.NumericValue);
        Assert.Equal(inlineExpression, inlineStyle.GetSpecifiedShorthand(shorthand));
        Assert.Equal(30f, rule.Bounds.Width);

        using var refreshed = ui.LoadStyleSheetFromMemory(rules, sourceUrl, beginLineNumber: 20);
        document.SetStyleSheetContainer(refreshed);
        context.Update();
        Assert.Equal(120f, rule.Bounds.Width);
        Assert.Equal(new RmlNumericValue(25, RmlUnit.Percent), ruleStyle.GetResolvedLocalProperty(extent)?.NumericValue);
        Assert.Equal(sheetExpression, ruleStyle.GetSpecifiedShorthand(shorthand));
    }

    [Fact]
    public void GlobalParserAppendRejectsBuiltInsAndKeepsRegistrationSessionScoped()
    {
        RmlPropertyId id;
        using (var ui = RmlUi.Create())
        {
            id = ui.RegisterStylePropertyWithParsers("append-length", "2px", [new("length")]);
            Assert.Throws<RmlException>(() => ui.AddStylePropertyParser(RmlPropertyId.Width, "keyword", "preset=1"));
            Assert.Throws<RmlException>(() => ui.AddStylePropertyParser((RmlPropertyId)255, "keyword"));
            Assert.Throws<RmlException>(() => ui.AddStylePropertyParser(id, "unknown-parser"));
            Assert.Throws<RmlException>(() => ui.AddStylePropertyParser(id, "keyword", "preset=2147483647"));
            Assert.False(ui.TryParsePropertyDeclaration(RmlPropertyId.Width, "preset", out _));
            Assert.False(ui.TryParsePropertyDeclaration(id, "preset", out _));

            ui.AddStylePropertyParser(id, "keyword", "preset=1");
            Assert.True(ui.TryParsePropertyDeclaration(id, "preset", out var result));
            Assert.Equal(1, Assert.Single(result).ParserIndex);
        }

        using var next = RmlUi.Create();
        Assert.Throws<RmlException>(() => next.AddStylePropertyParser(id, "length"));
    }

    [Fact]
    public void GlobalRelativeTargetEditsAffectLiveResolutionAndPreserveSnapshots()
    {
        using var ui = RmlUi.Create();
        var id = ui.RegisterStyleProperty("preview-inset", "25%", "length_percent",
            inherited: true, forcesLayout: true, relativeTarget: RmlRelativeTarget.ContainingBlockWidth);
        var before = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition(id));
        using var context = ui.CreateContext("edit-relative-target", 240, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div style="display: block; width: 120px;">
              <div id="child" style="display: block; line-height: 24px; preview-inset: 50%;"></div>
            </div></body></rml>
            """).Show();
        context.Update();
        var child = document["child"];
        var style = child.GetStyle();
        var declaration = Assert.IsType<RmlStyleProperty>(child.GetLocalStyleProperty(id));
        Assert.Equal(new RmlNumericValue(50, RmlUnit.Percent), declaration.NumericValue);
        Assert.Equal(60f, style.ResolvePropertyRelativeLength(id, declaration.NumericValue));

        Assert.Same(ui, ui.SetStylePropertyRelativeTarget(id, RmlRelativeTarget.LineHeight));

        Assert.Equal(12f, style.ResolvePropertyRelativeLength(id, declaration.NumericValue));
        Assert.Equal(before with { RelativeTarget = RmlRelativeTarget.LineHeight }, ui.GetPropertyDefinition(id));
        Assert.Equal(RmlRelativeTarget.ContainingBlockWidth, before.RelativeTarget);
        Assert.Equal(new RmlNumericValue(25, RmlUnit.Percent), before.DefaultValue.NumericValue);
        Assert.Equal(declaration, child.GetLocalStyleProperty(id));
        Assert.False(style.HasDirtyProperties);
    }

    [Fact]
    public void GlobalRelativeTargetEditsRequireACurrentCustomLonghandAndValidTarget()
    {
        RmlPropertyId id;
        using (var ui = RmlUi.Create())
        {
            id = ui.RegisterStylePropertyWithParsers("preview-inset", "25%", [new("length_percent")]);
            var before = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition(id));
            var width = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition(RmlPropertyId.Width));
            Assert.Throws<RmlException>(() => ui.SetStylePropertyRelativeTarget(RmlPropertyId.Width, RmlRelativeTarget.FontSize));
            Assert.Throws<RmlException>(() => ui.SetStylePropertyRelativeTarget(RmlPropertyId.Invalid, RmlRelativeTarget.FontSize));
            Assert.Throws<RmlException>(() => ui.SetStylePropertyRelativeTarget((RmlPropertyId)255, RmlRelativeTarget.FontSize));
            Assert.Throws<ArgumentOutOfRangeException>(() => ui.SetStylePropertyRelativeTarget(id, (RmlRelativeTarget)99));
            Assert.Equal(width, ui.GetPropertyDefinition(RmlPropertyId.Width));
            Assert.Equal(before, ui.GetPropertyDefinition(id));
            ui.Dispose();
            Assert.Throws<ObjectDisposedException>(() => ui.SetStylePropertyRelativeTarget(id, RmlRelativeTarget.FontSize));
        }

        using var next = RmlUi.Create();
        Assert.Throws<RmlException>(() => next.SetStylePropertyRelativeTarget(id, RmlRelativeTarget.FontSize));
    }

    [Fact]
    public void RegistersLonghandsWithNativeParsersAndMetadata()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.HasPropertyParser("length"));
        Assert.False(ui.HasPropertyParser("not-a-parser"));
        var id = ui.RegisterStyleProperty("brush-radius", "8px", "length",
            inherited: true, forcesLayout: true, relativeTarget: RmlRelativeTarget.FontSize);
        Assert.Equal(id, ui.GetPropertyId("brush-radius"));
        var definition = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition(id));
        Assert.Equal("brush-radius", definition.Name);
        Assert.Equal(new RmlNumericValue(8, RmlUnit.Px), definition.DefaultValue.NumericValue);
        Assert.True(definition.IsInherited);
        Assert.True(definition.IsLayoutForced);
        Assert.Equal(RmlRelativeTarget.FontSize, definition.RelativeTarget);
        Assert.Contains(id, ui.GetRegisteredInheritedProperties());
        Assert.Contains(id, ui.GetRegisteredPropertiesForcingLayout());

        using var context = ui.CreateContext("custom-style", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#outer { brush-radius: 12px; }</style></head>
            <body><div id="outer"><div id="child"/></div></body></rml>
            """).Show();
        context.Update();
        Assert.Equal(new RmlNumericValue(12, RmlUnit.Px), document["outer"].GetStyleProperty(id)?.NumericValue);
        Assert.Equal(new RmlNumericValue(12, RmlUnit.Px), document["child"].GetStyleProperty(id)?.NumericValue);
        Assert.True(ui.TryParseProperty(id, "16px", out var property));
        using (property) document["child"].SetStyle(property);
        context.Update();
        Assert.Equal(new RmlNumericValue(16, RmlUnit.Px), document["child"].GetLocalStyleProperty(id)?.NumericValue);
        Assert.False(ui.TryParseProperty(id, "no", out _));
    }

    [Fact]
    public void CustomShorthandExpandsToRegisteredProperties()
    {
        using var ui = RmlUi.Create();
        var top = ui.RegisterStyleProperty("brush-top", "0px", "length");
        var right = ui.RegisterStyleProperty("brush-right", "0px", "length");
        var bottom = ui.RegisterStyleProperty("brush-bottom", "0px", "length");
        var left = ui.RegisterStyleProperty("brush-left", "0px", "length");
        var id = ui.RegisterStyleShorthand("brush-space", ["brush-top", "brush-right", "brush-bottom", "brush-left"], RmlShorthandType.Box);
        Assert.Equal(id, ui.GetShorthandId("brush-space"));
        Assert.Equal(new[] { top, right, bottom, left }, ui.GetShorthandUnderlyingProperties(id));
        Assert.True(ui.TryParsePropertyDeclaration("brush-space", "2px 6px", out var properties));
        Assert.Equal(4, properties.Count);
        Assert.Equal(new RmlNumericValue(2, RmlUnit.Px), properties.Single(p => p.Name == "brush-top").NumericValue);
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px), properties.Single(p => p.Name == "brush-left").NumericValue);
        Assert.Equal(new RmlNumericValue(2, RmlUnit.Px), properties.Single(p => p.Name == "brush-bottom").NumericValue);
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px), properties.Single(p => p.Name == "brush-right").NumericValue);
        var nested = ui.RegisterStyleShorthand("all-brush-space", ["brush-space"], RmlShorthandType.RecursiveRepeat);
        Assert.Equal(new[] { top, right, bottom, left }, ui.GetShorthandUnderlyingProperties(nested));
    }

    [Fact]
    public void InvalidRegistrationsDoNotReservePropertyOrShorthandNames()
    {
        using var ui = RmlUi.Create();
        Assert.Throws<RmlException>(() => ui.RegisterStyleProperty("width", "0px", "length"));
        Assert.Throws<RmlException>(() => ui.RegisterStyleProperty("brush-radius", "no", "length"));
        Assert.Throws<RmlException>(() => ui.RegisterStyleProperty("brush-radius", "0px", "unknown"));
        Assert.Equal(RmlPropertyId.Invalid, ui.GetPropertyId("brush-radius"));
        var id = ui.RegisterStyleProperty("brush-radius", "0px", "length");
        Assert.NotEqual(RmlPropertyId.Invalid, id);
        Assert.Throws<RmlException>(() => ui.RegisterStyleShorthand("brush", ["unknown"], RmlShorthandType.Replicate));
        Assert.Equal(RmlShorthandId.Invalid, ui.GetShorthandId("brush"));
        Assert.Throws<ArgumentException>(() => ui.RegisterStyleShorthand("brush", ["brush-radius"], RmlShorthandType.Box));
        var shorthand = ui.RegisterStyleShorthand("brush", ["brush-radius"], RmlShorthandType.Replicate);
        Assert.NotEqual(RmlShorthandId.Invalid, shorthand);
        Assert.Throws<RmlException>(() => ui.RegisterStyleProperty("brush", "0px", "length"));
    }

    [Fact]
    public void ManagedParserReceivesParametersAndReturnsNativeTypedValues()
    {
        using var ui = RmlUi.Create();
        int calls = 0;
        ui.RegisterStyleParser("brush-parser", (value, parameters) =>
        {
            calls++;
            return parameters.TryGetValue(value, out var number) ? RmlParserValue.FromNumber(number, RmlUnit.Px) : null;
        });
        Assert.True(ui.HasPropertyParser("brush-parser"));
        var id = ui.RegisterStyleProperty("brush-value", "tiny", "brush-parser", "tiny=3, large=7");
        Assert.Equal(1, calls);
        Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), ui.GetPropertyDefinition(id)?.DefaultValue.NumericValue);
        Assert.True(ui.TryParseProperty(id, "large", out var property));
        using (property) Assert.Equal(new RmlNumericValue(7, RmlUnit.Px), property.Value.NumericValue);
        Assert.False(ui.TryParseProperty(id, "other", out _));
        using var context = ui.CreateContext("managed-parser", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><head><style>#brush { brush-value: large; }</style></head><body><div id='brush'/></body></rml>").Show();
        context.Update();
        Assert.Equal(new RmlNumericValue(7, RmlUnit.Px), document["brush"].GetStyleProperty(id)?.NumericValue);

        ui.RegisterStyleParser("string-parser", (value, _) => RmlParserValue.FromString(value));
        var textId = ui.RegisterStyleProperty("custom-label", "abc", "string-parser");
        Assert.True(ui.TryParseProperty(textId, "räksmörgås", out var text));
        using (text) Assert.Equal("räksmörgås", text.Value.Value);
        ui.RegisterStyleParser("colour-parser", (_, _) => RmlParserValue.FromColor(new(5, 6, 7, 8)));
        var colorId = ui.RegisterStyleProperty("custom-colour", "test", "colour-parser");
        Assert.Equal(new RmlColor(5, 6, 7, 8), ui.GetPropertyDefinition(colorId)?.DefaultValue.Value);
        ui.RegisterStyleParser("keyword-parser", (value, args) =>
            args.TryGetValue(value, out var keyword) ? RmlParserValue.FromKeyword(keyword) : null);
        var keywordId = ui.RegisterStyleProperty("custom-keyword", "on", "keyword-parser", "off=0,on=1");
        Assert.Equal(1, ui.GetPropertyDefinition(keywordId)?.DefaultValue.Value);
    }

    [Fact]
    public void ParserChainPreservesDefaultFallbackPrecedenceAndParserIndexes()
    {
        using var ui = RmlUi.Create();
        var attempts = new List<string>();
        ui.RegisterStyleParser("preset-size", (value, arguments) =>
        {
            attempts.Add(Assert.Single(arguments).Key);
            return arguments.TryGetValue(value, out var length) ? RmlParserValue.FromNumber(length, RmlUnit.Px) : null;
        });
        var id = ui.RegisterStylePropertyWithParsers("brush-size", "small",
            [new("preset-size", "4px=9"), new("preset-size", "small=3"), new("length")], inherited: true);
        Assert.Equal(new[] { "4px", "small" }, attempts);

        var definition = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition(id));
        Assert.True(definition.IsInherited);
        Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), definition.DefaultValue.NumericValue);
        Assert.Equal(1, definition.DefaultValue.ParserIndex);

        using var context = ui.CreateContext("parser-chain", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#outer { brush-size: 4px; }</style></head>
            <body><div id="outer"><div id="child"/></div></body></rml>
            """).Show();
        context.Update();
        var first = Assert.IsType<RmlStyleProperty>(document["child"].GetStyleProperty(id));
        Assert.Equal(new RmlNumericValue(9, RmlUnit.Px), first.NumericValue);
        Assert.Equal(0, first.ParserIndex);
        Assert.True(ui.TryParseProperty(id, "16px", out var native));
        using (native)
        {
            Assert.Equal(new RmlNumericValue(16, RmlUnit.Px), native.Value.NumericValue);
            Assert.Equal(2, native.Value.ParserIndex);
        }
        Assert.False(ui.TryParseProperty(id, "invalid", out _));
    }

    [Fact]
    public void InvalidParserChainLeavesPropertyIdentifierAvailable()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("default failed");
        ui.RegisterStyleParser("throws-on-default", (value, _) => value == "3px" ? throw error : null);
        Assert.Throws<ArgumentException>(() => ui.RegisterStylePropertyWithParsers("brush-size", "3px", []));
        Assert.Throws<RmlException>(() => ui.RegisterStylePropertyWithParsers("brush-size", "3px", [new("length"), new("missing-parser")]));
        Assert.Throws<RmlException>(() => ui.RegisterStylePropertyWithParsers("brush-size", "3px", [new("length"), new("keyword", "auto=abc")]));
        Assert.Throws<RmlException>(() => ui.RegisterStylePropertyWithParsers("brush-size", "wide", [new("length"), new("number")]));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() =>
            ui.RegisterStylePropertyWithParsers("brush-size", "3px", [new("throws-on-default"), new("length")])));
        Assert.Equal(RmlPropertyId.Invalid, ui.GetPropertyId("brush-size"));

        var id = ui.RegisterStylePropertyWithParsers("brush-size", "6px", [new("throws-on-default"), new("length")]);
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => ui.TryParseProperty(id, "3px", out _)));
        Assert.True(ui.TryParseProperty(id, "7px", out var property));
        using (property) Assert.Equal(new RmlNumericValue(7, RmlUnit.Px), property.Value.NumericValue);
    }

    [Theory]
    [InlineData("auto=4junk")]
    [InlineData("auto=2147483647")]
    [InlineData("auto=2147483646,next")]
    [InlineData("auto=2147483648")]
    [InlineData("auto=-2147483649")]
    [InlineData("auto=+-1")]
    public void InvalidNumericParserArgumentsDoNotReserveAStyleProperty(string parameters)
    {
        using var ui = RmlUi.Create();
        Assert.Throws<RmlException>(() => ui.RegisterStyleProperty("brush-size", "auto", "keyword", parameters));
        Assert.Throws<RmlException>(() => ui.RegisterStylePropertyWithParsers("brush-size", "6px", [new("length"), new("keyword", parameters)]));
        Assert.Equal(RmlPropertyId.Invalid, ui.GetPropertyId("brush-size"));

        var id = ui.RegisterStylePropertyWithParsers("brush-size", "after",
            [new("length"), new("keyword", "reset= +2147483646, lower= -2147483648, after")]);
        var definition = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition(id));
        Assert.Equal(int.MinValue + 1, Assert.IsType<int>(definition.DefaultValue.Value));
        Assert.Equal(1, definition.DefaultValue.ParserIndex);
    }

    [Fact]
    public void ManagedParserErrorsAndDuplicateNamesDoNotPoisonRegistry()
    {
        using (var ui = RmlUi.Create())
        {
            var error = new InvalidOperationException("parser error");
            ui.RegisterStyleParser("custom-parser", (value, _) => value == "bad" ? throw error : RmlParserValue.FromString(value));
            Assert.Throws<RmlException>(() => ui.RegisterStyleParser("custom-parser", (_, _) => null));
            Assert.Throws<RmlException>(() => ui.RegisterStyleParser("number", (_, _) => null));
            Assert.Same(error, Assert.Throws<InvalidOperationException>(() => ui.RegisterStyleProperty("custom-data", "bad", "custom-parser")));
            Assert.Equal(RmlPropertyId.Invalid, ui.GetPropertyId("custom-data"));
            var id = ui.RegisterStyleProperty("custom-data", "good", "custom-parser");
            Assert.Same(error, Assert.Throws<InvalidOperationException>(() => ui.TryParseProperty(id, "bad", out _)));
            Assert.True(ui.TryParseProperty(id, "recovered", out var property));
            using (property) Assert.Equal("recovered", property.Value.Value);
        }
        using var next = RmlUi.Create();
        Assert.False(next.HasPropertyParser("custom-parser"));
        next.RegisterStyleParser("custom-parser", (_, _) => RmlParserValue.FromNumber(5));
        Assert.True(next.HasPropertyParser("custom-parser"));
    }

    [Fact]
    public void CustomPropertyIdsAreBoundedAndResetWithTheSession()
    {
        using (var ui = RmlUi.Create())
        {
            int registered = ui.GetRegisteredProperties().Count;
            for (int i = registered; i < 127; i++)
                ui.RegisterStyleProperty($"custom-{i}", "0px", "length");
            Assert.Throws<RmlException>(() => ui.RegisterStyleProperty("overflow-custom", "0px", "length"));
            Assert.Equal(RmlPropertyId.Invalid, ui.GetPropertyId("overflow-custom"));
        }
        using var next = RmlUi.Create();
        Assert.Equal(RmlPropertyId.Invalid, next.GetPropertyId("custom-99"));
        Assert.NotEqual(RmlPropertyId.Invalid, next.RegisterStyleProperty("new-custom", "0px", "length"));
    }
}
