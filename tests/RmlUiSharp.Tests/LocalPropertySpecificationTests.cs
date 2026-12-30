namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LocalPropertySpecificationTests
{
    [Fact]
    public void DirectDefinitionParsingUsesTheExactLocalParserChainAndNativeConversion()
    {
        using var ui = RmlUi.Create();
        const string literal = "var(--extent)";
        var local = ui.CreatePropertySpecification("direct-definition");
        var view = local.View;
        int calls = 0;
        ui.RegisterStyleParser("literal-extent", (value, parameters) =>
        {
            calls++;
            if (value != literal) return null;
            Assert.Throws<InvalidOperationException>(() => view.TryParseValue(9, "5px", out _, out _));
            return RmlParserValue.FromNumber(17, RmlUnit.Px);
        });
        local.RegisterProperty(9, "extent", "2px", [new("length"), new("literal-extent"), new("keyword", "compact=7")]);
        var other = ui.CreatePropertySpecification("other-definition").RegisterProperty(9, "extent", "3px", "length").View;

        Assert.True(view.TryParseDeclaration(9, literal, out var declaration));
        Assert.Equal(RmlUnit.VarExpression, declaration.Properties[9].Unit);
        Assert.Equal(literal, declaration.Properties[9].Value);
        Assert.Equal(0, calls);
        Assert.False(other.TryParseValue(9, literal, out var rejected, out var convertedRejected));
        Assert.Null(rejected);
        Assert.False(convertedRejected);

        Assert.True(view.TryParseValue(9, literal, out var parsed, out var converted));
        Assert.Equal(1, calls);
        Assert.Equal(1, parsed.ParserIndex);
        Assert.Equal(new RmlNumericValue(17, RmlUnit.Px), parsed.NumericValue);
        Assert.Equal("17px", parsed.Text);
        Assert.True(converted);

        Assert.True(view.TryParseValue(9, "compact", out var keyword, out var convertedKeyword));
        Assert.Equal(2, keyword.ParserIndex);
        Assert.Equal(7, keyword.Value);
        Assert.Equal("compact", keyword.Text);
        Assert.False(convertedKeyword);
        Assert.False(view.TryParseValue(255, literal, out _, out _));
        Assert.Equal(2, calls);

        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => view.TryParseValue(9, literal, out _, out _));
        Assert.Equal("17px", parsed.Text);
        Assert.Equal("compact", keyword.Text);
    }

    [Fact]
    public void SparseIdsStayStableAndAutomaticRegistrationFillsTheLowestFreeSlots()
    {
        using var ui = RmlUi.Create();
        var local = ui.CreatePropertySpecification("numeric-ids");
        var view = local.View;
        local.RegisterProperty(127, "wide", "12px", "length")
            .RegisterProperty(2, "short", "2px", [new("length")])
            .RegisterProperty("first", "1px", "length")
            .RegisterProperty("third", "3px", "length")
            .RegisterShorthand(254, "wide-pair", ["wide", "short"], RmlShorthandType.Replicate)
            .RegisterShorthand("first-pair", ["first", "third"], RmlShorthandType.Replicate)
            .RegisterShorthand(2, "nested-pair", ["wide-pair"], RmlShorthandType.RecursiveRepeat)
            .RegisterShorthand("third-pair", ["third"], RmlShorthandType.Replicate);

        Assert.Equal<byte>([1, 2, 3, 127], view.GetRegisteredProperties());
        Assert.Equal((byte)127, view.GetPropertyId("wide"));
        Assert.Equal((byte)3, view.GetPropertyId("third"));
        Assert.Equal((byte)254, view.GetShorthandId("wide-pair"));
        Assert.Equal((byte)1, view.GetShorthandId("first-pair"));
        Assert.Equal((byte)3, view.GetShorthandId("third-pair"));
        Assert.Null(view.GetPropertyDefinition(4));
        Assert.True(view.TryParseShorthand(2, "5px 7px", out var declaration));
        Assert.Equal(new RmlNumericValue(5, RmlUnit.Px), declaration.Properties[127].NumericValue);
        Assert.Equal(new RmlNumericValue(7, RmlUnit.Px), declaration.Properties[2].NumericValue);
        Assert.Equal(RmlPropertyId.Invalid, ui.GetPropertyId("wide"));
    }

    [Fact]
    public void FailedExplicitRegistrationsLeaveTheirNamesAndIdsAvailable()
    {
        using var ui = RmlUi.Create();
        int parserCalls = 0;
        ui.RegisterStyleParser("counted-default", (_, _) =>
        {
            parserCalls++;
            return RmlParserValue.FromNumber(5, RmlUnit.Px);
        });
        var local = ui.CreatePropertySpecification("atomic-ids").RegisterProperty(7, "extent", "2px", "length");
        var view = local.View;
        Assert.Throws<RmlException>(() => local.RegisterProperty(7, "unused", "5px", "counted-default"));
        Assert.Equal(0, parserCalls);
        Assert.Throws<RmlException>(() => local.RegisterProperty(9, "reuse", "not-a-length", "length"));
        Assert.Null(view.GetPropertyId("reuse"));
        Assert.Null(view.GetPropertyDefinition(9));
        local.RegisterProperty(9, "reuse", "5px", "counted-default");
        Assert.Equal(1, parserCalls);
        Assert.Equal((byte)9, view.GetPropertyId("reuse"));

        local.RegisterShorthand(6, "taken", ["extent"], RmlShorthandType.Replicate);
        Assert.Throws<RmlException>(() => local.RegisterShorthand(6, "unused", ["extent"], RmlShorthandType.Replicate));
        Assert.Throws<RmlException>(() => local.RegisterShorthand(8, "pair", ["unregistered"], RmlShorthandType.Replicate));
        Assert.Null(view.GetShorthandId("pair"));
        Assert.Null(view.GetShorthandDefinition(8));
        local.RegisterShorthand(8, "pair", ["reuse"], RmlShorthandType.Replicate);
        Assert.Equal((byte)8, view.GetShorthandId("pair"));
        Assert.Throws<ArgumentOutOfRangeException>(() => local.RegisterProperty(0, "bad", "1px", "length"));
        Assert.Throws<ArgumentOutOfRangeException>(() => local.RegisterProperty(128, "bad", "1px", "length"));
        Assert.Throws<ArgumentOutOfRangeException>(() => local.RegisterShorthand(0, "bad", ["extent"], RmlShorthandType.Replicate));
        Assert.Throws<ArgumentOutOfRangeException>(() => local.RegisterShorthand(255, "bad", ["extent"], RmlShorthandType.Replicate));
    }

    [Fact]
    public void RelativeTargetEditsStayLocalAndSnapshotsRemainIndependent()
    {
        using var ui = RmlUi.Create();
        var first = ui.CreatePropertySpecification("relative-one").RegisterProperty(9, "extent", "2em", "length");
        var second = ui.CreatePropertySpecification("relative-two").RegisterProperty(9, "extent", "3em", "length");
        var before = Assert.IsType<RmlEffectPropertyDefinition>(first.View.GetPropertyDefinition(9));
        Assert.Same(first, first.SetRelativeTarget(9, RmlRelativeTarget.ParentFontSize));
        Assert.Equal(RmlRelativeTarget.ParentFontSize, first.View.GetPropertyDefinition(9)?.RelativeTarget);
        Assert.Equal(RmlRelativeTarget.None, before.RelativeTarget);
        Assert.Equal(RmlRelativeTarget.None, second.View.GetPropertyDefinition(9)?.RelativeTarget);
        Assert.Equal(before.DefaultValue, first.View.GetDefaultValue(9));
        Assert.Throws<RmlException>(() => first.SetRelativeTarget(10, RmlRelativeTarget.LineHeight));
        Assert.Throws<ArgumentOutOfRangeException>(() => first.SetRelativeTarget(9, (RmlRelativeTarget)99));
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => first.SetRelativeTarget(9, RmlRelativeTarget.FontSize));
    }

    [Fact]
    public void AddedParserFollowsExistingParsersAndKeepsTheDefaultAndLiveReferences()
    {
        using var ui = RmlUi.Create();
        var error = new FormatException("appended parser rejected");
        int calls = 0;
        ui.RegisterStyleParser("late-length", (value, parameters) =>
        {
            calls++;
            if (value == "fail") throw error;
            return parameters.TryGetValue(value, out var length) ? RmlParserValue.FromNumber(length, RmlUnit.Px) : null;
        });
        var specification = ui.CreatePropertySpecification("extendable")
            .RegisterProperty(9, "extent", "2px", "length")
            .RegisterShorthand(19, "size", ["extent"], RmlShorthandType.Replicate);
        var other = ui.CreatePropertySpecification("independent")
            .RegisterProperty(9, "extent", "3px", "length");
        var view = specification.View;
        var defaultValue = view.GetDefaultValue(9);
        using var dictionary = view.CreatePropertyDictionary().SetPropertyDefaults();
        Assert.False(view.TryParseShorthand(19, "preset", out _));

        Assert.Same(specification, specification.AddParser(9, "late-length", "preset=11,5px=90"));
        Assert.Equal(0, calls);
        Assert.Equal(defaultValue, view.GetDefaultValue(9));
        Assert.Equal(defaultValue, dictionary.Snapshot().Properties[9]);
        Assert.True(view.TryParseDeclaration(9, "5px", out var original));
        Assert.Equal(new RmlNumericValue(5, RmlUnit.Px), original.Properties[9].NumericValue);
        Assert.Equal(0, original.Properties[9].ParserIndex);
        Assert.Equal(0, calls);

        Assert.True(dictionary.TryParseShorthand(19, "preset"));
        var parsed = dictionary.Snapshot().Properties[9];
        Assert.Equal(new RmlNumericValue(11, RmlUnit.Px), parsed.NumericValue);
        Assert.Equal(1, parsed.ParserIndex);
        Assert.Equal(1, calls);
        Assert.False(other.View.TryParseDeclaration(9, "preset", out _));
        Assert.Same(error, Assert.Throws<FormatException>(() => dictionary.TryParseDeclaration(9, "fail")));
        Assert.Equal(parsed, dictionary.Snapshot().Properties[9]);
    }

    [Fact]
    public void RejectedParserEditsDoNotAppendEntries()
    {
        using var ui = RmlUi.Create();
        var specification = ui.CreatePropertySpecification("parser-errors")
            .RegisterProperty(9, "extent", "2px", "length");
        Assert.Throws<RmlException>(() => specification.AddParser(10, "keyword"));
        Assert.Throws<RmlException>(() => specification.AddParser(9, "unknown-parser"));
        Assert.Throws<RmlException>(() => specification.AddParser(9, "keyword", "preset=2147483647"));
        Assert.Throws<RmlException>(() => specification.AddParser(9, "keyword", "preset=2px"));
        Assert.Throws<ArgumentOutOfRangeException>(() => specification.AddParser(0, "length"));
        Assert.Throws<ArgumentOutOfRangeException>(() => specification.AddParser(128, "length"));
        Assert.Throws<ArgumentException>(() => specification.AddParser(9, "key\0word"));
        Assert.Throws<ArgumentException>(() => specification.AddParser(9, "keyword", "pre\0set=2"));
        Assert.False(specification.View.TryParseDeclaration(9, "preset", out _));

        specification.AddParser(9, "keyword", "preset=2");
        Assert.True(specification.View.TryParseDeclaration(9, "preset", out var result));
        Assert.Equal(1, result.Properties[9].ParserIndex);

        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => specification.AddParser(9, "length"));
    }

    [Fact]
    public void LocalParserChainsAndNestedShorthandsStayInTheirOwnSpecification()
    {
        using var ui = RmlUi.Create();
        ui.RegisterStyleParser("preset-length", (value, arguments) =>
            arguments.TryGetValue(value, out var length) ? RmlParserValue.FromNumber(length, RmlUnit.Px) : null);

        var first = ui.CreatePropertySpecification("shadow");
        var view = first.View;
        Assert.Equal("shadow", first.Name);
        Assert.Empty(view.GetRegisteredProperties());
        Assert.Same(first, first.RegisterProperty("extent", "small",
                [new("preset-length", "4px=9"), new("preset-length", "small=3"), new("length")],
                inherited: true, forcesLayout: true, relativeTarget: RmlRelativeTarget.FontSize)
            .RegisterProperty("radius", "1px", "length")
            .RegisterShorthand("size-pair", ["extent", "radius"], RmlShorthandType.Replicate)
            .RegisterShorthand("nested-size", ["size-pair"], RmlShorthandType.RecursiveRepeat));

        var second = ui.CreatePropertySpecification("other").RegisterProperty("extent", "17px", "length");
        Assert.NotEmpty(ui.GetFontEffectSpecification("shadow")!.GetRegisteredProperties());
        Assert.Equal(RmlPropertyId.Invalid, ui.GetPropertyId("extent"));
        Assert.Equal(new RmlNumericValue(17, RmlUnit.Px), second.View.GetDefaultValue("extent")?.NumericValue);
        Assert.Null(second.View.GetPropertyId("radius"));
        Assert.Null(second.View.GetShorthandId("size-pair"));

        var extent = Assert.IsType<RmlEffectPropertyDefinition>(view.GetPropertyDefinition("extent"));
        Assert.True(extent.IsInherited);
        Assert.True(extent.IsLayoutForced);
        Assert.Equal(RmlRelativeTarget.FontSize, extent.RelativeTarget);
        Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), extent.DefaultValue.NumericValue);
        Assert.Equal(1, extent.DefaultValue.ParserIndex);
        Assert.Equal(new[] { extent.Id }, view.GetRegisteredInheritedProperties());
        Assert.Equal(new[] { extent.Id }, view.GetRegisteredPropertiesForcingLayout());
        Assert.True(view.TryParseDeclaration(extent.Id, "4px", out var precedence));
        Assert.Equal(new RmlNumericValue(9, RmlUnit.Px), precedence.Properties[extent.Id].NumericValue);
        Assert.Equal(0, precedence.Properties[extent.Id].ParserIndex);

        var nested = Assert.IsType<RmlEffectShorthandDefinition>(view.GetShorthandDefinition("nested-size"));
        var pair = Assert.IsType<RmlEffectShorthandDefinition>(view.GetShorthandDefinition("size-pair"));
        Assert.Equal(pair.Id, Assert.Single(nested.Items).Shorthand);
        Assert.True(view.TryParseShorthand(nested.Id, "6px 8px", out var parsed));
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px), parsed.Properties[extent.Id].NumericValue);
        Assert.Equal(2, parsed.Properties[extent.Id].ParserIndex);
        var radius = Assert.IsType<byte>(view.GetPropertyId("radius"));
        Assert.Equal(new RmlNumericValue(8, RmlUnit.Px), parsed.Properties[radius].NumericValue);
    }

    [Fact]
    public void InvalidRegistrationsLeaveLocalNamesAvailableAndTheViewFollowsItsSessionLifetime()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("default parser failed");
        ui.RegisterStyleParser("boolean-parser", (_, _) => throw error);
        var specification = ui.CreatePropertySpecification("animation");
        var view = specification.View;
        Assert.Throws<RmlException>(() => ui.CreatePropertySpecification("animation"));
        Assert.Throws<ArgumentException>(() => ui.CreatePropertySpecification("--variable"));
        Assert.Throws<ArgumentException>(() => specification.RegisterProperty("extent", "4px", []));
        Assert.Throws<RmlException>(() => specification.RegisterProperty("extent", "4px", "missing"));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() =>
            specification.RegisterProperty("extent", "4px", [new("boolean-parser"), new("length")])));
        Assert.Null(view.GetPropertyId("extent"));
        specification.RegisterProperty("extent", "4px", "length");
        Assert.Throws<RmlException>(() => specification.RegisterProperty("extent", "5px", "length"));
        Assert.Throws<RmlException>(() => specification.RegisterShorthand("size", ["missing"], RmlShorthandType.Replicate));
        Assert.Null(view.GetShorthandId("size"));
        specification.RegisterShorthand("size", ["extent"], RmlShorthandType.Replicate);
        var value = Assert.IsType<RmlStyleProperty>(view.GetDefaultValue("extent"));
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => specification.RegisterProperty("other", "2px", "length"));
        Assert.Throws<ObjectDisposedException>(() => view.GetDefaultValues());
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), value.NumericValue);

        using var next = RmlUi.Create();
        Assert.Empty(next.CreatePropertySpecification("animation").View.GetRegisteredProperties());
    }
}
