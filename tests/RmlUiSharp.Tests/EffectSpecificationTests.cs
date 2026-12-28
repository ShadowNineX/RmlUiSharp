namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EffectSpecificationTests
{
    [Fact]
    public void EffectDeclarationSnapshotPreservesNamedCustomProperties()
    {
        using var ui = RmlUi.Create();
        var spec = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification("brightness"));
        Assert.True(spec.TryParseDeclaration("--accent", "#123456", out var declaration));
        Assert.Empty(declaration.Properties);
        Assert.Null(declaration.VariableShorthand);
        var custom = Assert.IsType<RmlStyleProperty>(declaration.CustomProperty);
        Assert.Equal("--accent", custom.Name);
        Assert.Equal(RmlUnit.String, custom.Unit);
        Assert.Equal("#123456", custom.Value);

        Assert.False(spec.TryParseDeclaration("absent", "#123456", out declaration));
        Assert.Null(declaration);
    }

    [Fact]
    public void EffectDeclarationSnapshotPreservesVariableShorthandAndLocalPlaceholders()
    {
        using var ui = RmlUi.Create();
        var spec = Assert.IsType<RmlEffectSpecification>(ui.GetFontEffectSpecification("shadow"));
        byte offset = Assert.IsType<byte>(spec.GetShorthandId("offset"));
        byte x = Assert.IsType<byte>(spec.GetPropertyId("offset-x"));
        byte y = Assert.IsType<byte>(spec.GetPropertyId("offset-y"));
        const string expression = "var(--offset)";

        Assert.True(spec.TryParseDeclaration("offset", expression, out var byName));
        Assert.True(spec.TryParseShorthand(offset, expression, out var byId));
        var shorthand = Assert.IsType<RmlEffectVariableShorthand>(byName.VariableShorthand);
        Assert.Equal(offset, shorthand.Id);
        Assert.Equal("", shorthand.Value.Name);
        Assert.Equal(RmlUnit.VarExpression, shorthand.Value.Unit);
        Assert.Equal(expression, shorthand.Value.Value);
        Assert.Equal(shorthand, byId.VariableShorthand);
        Assert.Null(byName.CustomProperty);
        Assert.Null(byId.CustomProperty);
        Assert.Equal(new[] { x, y }.Order(), byName.Properties.Keys.Order());
        foreach (byte id in byName.Properties.Keys)
        {
            var placeholder = byName.Properties[id];
            Assert.Equal(RmlUnit.ShorthandPlaceholder, placeholder.Unit);
            Assert.Equal("", placeholder.Name);
            Assert.Null(placeholder.Value);
            Assert.Equal(placeholder, byId.Properties[id]);
        }

        Assert.True(spec.TryParseDeclaration(x, expression, out var longhand));
        Assert.Null(longhand.VariableShorthand);
        Assert.Null(longhand.CustomProperty);
        var property = Assert.Single(longhand.Properties);
        Assert.Equal(x, property.Key);
        Assert.Equal(RmlUnit.VarExpression, property.Value.Unit);
        Assert.Equal(expression, property.Value.Value);
    }

    [Fact]
    public void DecoratorSpecificationParsesBoxShorthandIntoLocalIds()
    {
        using var ui = RmlUi.Create();
        var spec = Assert.IsType<RmlEffectSpecification>(ui.GetDecoratorSpecification("ninepatch"));
        Assert.Equal("ninepatch", spec.Name);
        byte top = Assert.IsType<byte>(spec.GetPropertyId("edge-top"));
        byte right = Assert.IsType<byte>(spec.GetPropertyId("edge-right"));
        byte bottom = Assert.IsType<byte>(spec.GetPropertyId("edge-bottom"));
        byte left = Assert.IsType<byte>(spec.GetPropertyId("edge-left"));
        Assert.Null(spec.GetPropertyId("edge"));
        Assert.Null(spec.GetPropertyId("missing"));
        Assert.Null(spec.GetDefaultValue("missing"));
        Assert.True(spec.TryParsePropertyDeclaration("edge", "1px 2px 3px 4px", out var parsed));
        Assert.Equal(4, parsed.Count);
        Assert.Equal(1, parsed[top].NumericValue.Number);
        Assert.Equal(2, parsed[right].NumericValue.Number);
        Assert.Equal(3, parsed[bottom].NumericValue.Number);
        Assert.Equal(4, parsed[left].NumericValue.Number);
        Assert.All(parsed.Values, value => { Assert.Equal(RmlUnit.Px, value.Unit); Assert.Equal("", value.Name); });
        var defaults = spec.GetDefaultValues();
        Assert.Equal(0, defaults[top].NumericValue.Number);
        Assert.Equal(defaults[top], spec.GetDefaultValue("edge-top"));
        var edge = Assert.IsType<RmlEffectShorthandDefinition>(spec.GetShorthandDefinition("edge"));
        Assert.Equal(RmlShorthandType.Box, edge.Type);
        Assert.Equal(new byte?[] { top, right, bottom, left }, edge.Items.Select(item => item.Property));
        Assert.Equal(defaults.Keys.Order(), spec.GetRegisteredProperties().Order());
        Assert.Null(spec.GetPropertyDefinition((byte)255));
        Assert.Null(spec.GetShorthandDefinition((byte)255));
        Assert.Null(spec.GetShorthandId("edge-top"));
        Assert.False(spec.TryParsePropertyDeclaration((byte)255, "1px", out var unknownId));
        Assert.Empty(unknownId);
        Assert.False(spec.TryParseShorthandDeclaration((byte)255, "1px", out var unknownShorthand));
        Assert.Empty(unknownShorthand);
        Assert.False(spec.TryParsePropertyDeclaration("edge", "bad-value", out var invalid));
        Assert.Empty(invalid);
        Assert.False(spec.TryParsePropertyDeclaration("not-a-property", "1px", out var missing));
        Assert.Empty(missing);
        Assert.Null(ui.GetDecoratorSpecification("not-a-decorator"));
    }

    [Fact]
    public void FilterAndFontEffectSpecificationsPreserveIndependentDefaultsAndIds()
    {
        using var ui = RmlUi.Create();
        var brightness = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification("brightness"));
        var grayscale = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification("grayscale"));
        var shadow = Assert.IsType<RmlEffectSpecification>(ui.GetFontEffectSpecification("shadow"));
        Assert.Equal(1, brightness.GetDefaultValue("value")!.NumericValue.Number);
        Assert.Equal(0, grayscale.GetDefaultValue("value")!.NumericValue.Number);
        var brightnessId = Assert.IsType<byte>(brightness.GetPropertyId("value"));
        Assert.True(brightness.TryParsePropertyDeclaration("filter", "0.25", out var values));
        Assert.Equal(.25f, values[brightnessId].NumericValue.Number);
        Assert.Equal(RmlUnit.Number, values[brightnessId].Unit);
        byte x = Assert.IsType<byte>(shadow.GetPropertyId("offset-x"));
        byte y = Assert.IsType<byte>(shadow.GetPropertyId("offset-y"));
        Assert.True(shadow.TryParsePropertyDeclaration("offset", "3px 5px", out var offsets));
        Assert.Equal(3, offsets[x].NumericValue.Number);
        Assert.Equal(5, offsets[y].NumericValue.Number);
        Assert.Contains(x, shadow.GetDefaultValues().Keys);
        Assert.Null(ui.GetFilterSpecification("not-a-filter"));
        Assert.Null(ui.GetFontEffectSpecification("not-a-font-effect"));
        var snapshot = Assert.IsType<RmlEffectPropertyDefinition>(brightness.GetPropertyDefinition(brightnessId));
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => brightness.Name);
        Assert.Throws<ObjectDisposedException>(() => brightness.GetPropertyId("value"));
        Assert.Throws<ObjectDisposedException>(() => brightness.GetDefaultValues());
        Assert.Throws<ObjectDisposedException>(() => brightness.TryParsePropertyDeclaration("value", "1", out _));
        Assert.Throws<ObjectDisposedException>(() => brightness.GetPropertyDefinition(brightnessId));
        Assert.Throws<ObjectDisposedException>(() => brightness.GetRegisteredProperties());
        Assert.Equal(new RmlNumericValue(1, RmlUnit.Number), snapshot.DefaultValue.NumericValue);
        Assert.Equal(.25f, values[brightnessId].NumericValue.Number);
    }
}
