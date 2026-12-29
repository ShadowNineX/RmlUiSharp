namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class LocalPropertyDictionaryTests
{
    [Fact]
    public void FillsLiveLocalDefaultsAndFormatsWithLocalNamesInIdOrder()
    {
        using var ui = RmlUi.Create();
        var specification = ui.CreatePropertySpecification("outline-options")
            .RegisterProperty(127, "inset", "12px", "length");
        using var dictionary = specification.View.CreatePropertyDictionary();
        Assert.True(dictionary.IsEmpty);
        Assert.Equal("", dictionary.Format());

        specification.RegisterProperty(2, "gutter", "2px", "length");
        Assert.True(dictionary.TryParseDeclaration(127, "7px"));
        Assert.True(dictionary.TryParseDeclaration("--Tone", "blue"));
        Assert.True(dictionary.TryParseDeclaration("--tone", "red"));
        Assert.False(dictionary.TryParseDeclaration(255, "9px"));
        Assert.False(dictionary.TryParseShorthand(255, "9px"));
        Assert.False(dictionary.TryParseDeclaration("width", "19px"));
        Assert.Same(dictionary, dictionary.SetPropertyDefaults());
        Assert.Equal(2, dictionary.PropertyCount);
        Assert.Equal("gutter: 2px;inset: 7px", dictionary.Format());
        Assert.Equal("2px|7px", dictionary.Format(includeNames: false, delimiter: '|'));
        Assert.Throws<ArgumentOutOfRangeException>(() => dictionary.Format(delimiter: '\0'));

        var snapshot = dictionary.Snapshot();
        Assert.Equal("", snapshot.Properties[127].Name);
        Assert.Equal("blue", snapshot.CustomProperties["--Tone"].Value);
        Assert.Equal("red", snapshot.CustomProperties["--tone"].Value);
        Assert.Empty(snapshot.VariableShorthands);
        dictionary.Clear();
        Assert.True(dictionary.IsEmpty);
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => dictionary.Snapshot());
        Assert.Equal(new RmlNumericValue(7, RmlUnit.Px), snapshot.Properties[127].NumericValue);
    }

    [Fact]
    public void RollsBackPartialShorthandsAndParserExceptionsAndPreservesPendingEntries()
    {
        using var ui = RmlUi.Create();
        var error = new FormatException("Local parser failure");
        ui.RegisterStyleParser("fail-on-three", (value, _) => value == "3px" ? throw error : null);
        var specification = ui.CreatePropertySpecification("test-options")
            .RegisterProperty(3, "extent", "2px", [new("fail-on-three"), new("length")])
            .RegisterProperty(5, "color", "blue", "color")
            .RegisterShorthand(2, "both", ["extent", "color"], RmlShorthandType.RecursiveRepeat)
            .RegisterShorthand(254, "paint", ["color"], RmlShorthandType.RecursiveRepeat);
        using var dictionary = specification.View.CreatePropertyDictionary();
        Assert.True(dictionary.TryParseDeclaration("extent", "4px"));
        Assert.False(dictionary.TryParseShorthand(2, "9px"));
        Assert.Same(error, Assert.Throws<FormatException>(() => dictionary.TryParseDeclaration(3, "3px")));
        Assert.Equal("extent: 4px", dictionary.Format());

        Assert.True(dictionary.TryParseDeclaration("both", "var(--both)"));
        Assert.True(dictionary.TryParseShorthand(254, "var(--paint)"));
        dictionary.SetPropertyDefaults();
        var snapshot = dictionary.Snapshot();
        Assert.Equal(RmlUnit.ShorthandPlaceholder, snapshot.Properties[3].Unit);
        Assert.Equal(RmlUnit.ShorthandPlaceholder, snapshot.Properties[5].Unit);
        Assert.Equal("var(--both)", snapshot.VariableShorthands[2].Value);
        Assert.Equal("var(--paint)", snapshot.VariableShorthands[254].Value);
        Assert.Empty(snapshot.CustomProperties);

        dictionary.Dispose();
        Assert.Throws<ObjectDisposedException>(() => dictionary.TryParseShorthand(2, "9px"));
        Assert.Equal(2, snapshot.VariableShorthands.Count);
    }

    [Fact]
    public void BuiltInEffectDictionariesUseTheirOwnLocalSpecification()
    {
        using var ui = RmlUi.Create();
        var brightness = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification("brightness"));
        var grayscale = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification("grayscale"));
        var id = Assert.IsType<byte>(brightness.GetPropertyId("value"));
        Assert.Equal(id, grayscale.GetPropertyId("value"));
        using var first = brightness.CreatePropertyDictionary().SetPropertyDefaults();
        using var second = grayscale.CreatePropertyDictionary().SetPropertyDefaults();
        Assert.Equal(new RmlNumericValue(1, RmlUnit.Number), first.Snapshot().Properties[id].NumericValue);
        Assert.Equal(new RmlNumericValue(0, RmlUnit.Number), second.Snapshot().Properties[id].NumericValue);
    }
}
