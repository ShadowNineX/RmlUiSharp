namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class PropertyDictionaryTests
{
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
