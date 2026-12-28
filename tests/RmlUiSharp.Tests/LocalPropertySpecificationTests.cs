namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LocalPropertySpecificationTests
{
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
