using System.Runtime.CompilerServices;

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
    public void ImportAndMergeCompareSpecificityAcrossAllLocalEntryKinds()
    {
        using var ui = RmlUi.Create();
        var specification = ui.CreatePropertySpecification("blend-options")
            .RegisterProperty(3, "extent", "2px", "length")
            .RegisterProperty(5, "color", "blue", "color")
            .RegisterShorthand(254, "paint", ["color"], RmlShorthandType.RecursiveRepeat);
        using var first = specification.View.CreatePropertyDictionary();
        using var incoming = specification.View.CreatePropertyDictionary();
        using var target = specification.View.CreatePropertyDictionary();
        Assert.True(first.TryParseDeclaration(3, "4px"));
        Assert.True(first.TryParseDeclaration("--tone", "blue"));
        Assert.True(first.TryParseShorthand(254, "var(--original)"));
        Assert.True(incoming.TryParseDeclaration(3, "7px"));
        Assert.True(incoming.TryParseDeclaration("--tone", "red"));
        Assert.True(incoming.TryParseShorthand(254, "var(--incoming)"));

        Assert.Same(target, target.Import(first, 10).Import(incoming, 0).Merge(incoming, 10));
        var beforeTie = target.Snapshot();
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), beforeTie.Properties[3].NumericValue);
        Assert.Equal("blue", beforeTie.CustomProperties["--tone"].Value);
        Assert.Equal("var(--original)", beforeTie.VariableShorthands[254].Value);

        target.Merge(incoming, 11);
        var afterTie = target.Snapshot();
        Assert.Equal(new RmlNumericValue(7, RmlUnit.Px), afterTie.Properties[3].NumericValue);
        Assert.Equal(RmlUnit.ShorthandPlaceholder, afterTie.Properties[5].Unit);
        Assert.Equal("red", afterTie.CustomProperties["--tone"].Value);
        Assert.Equal("var(--incoming)", afterTie.VariableShorthands[254].Value);
        AssertSpecificity(afterTie, 10);

        target.Merge(target, 2).Merge(target, -1);
        AssertSpecificity(target.Snapshot(), 12);
        AssertSpecificity(incoming.Snapshot(), -1);

        static void AssertSpecificity(RmlLocalPropertySnapshot snapshot, int expected)
        {
            Assert.All(snapshot.Properties.Values, property => Assert.Equal(expected, property.Specificity));
            Assert.Equal(expected, snapshot.CustomProperties["--tone"].Specificity);
            Assert.Equal(expected, snapshot.VariableShorthands[254].Specificity);
        }
    }

    [Theory]
    [InlineData("extent", "8px")]
    [InlineData("--tone", "red")]
    [InlineData("paint", "var(--tone)")]
    public void MergeRejectsOverflowInEachLocalEntryMap(string name, string value)
    {
        using var ui = RmlUi.Create();
        var specification = ui.CreatePropertySpecification("paint-options")
            .RegisterProperty(3, "extent", "2px", "length")
            .RegisterProperty(5, "color", "blue", "color")
            .RegisterShorthand(254, "paint", ["color"], RmlShorthandType.RecursiveRepeat);
        using var source = specification.View.CreatePropertyDictionary();
        using var target = specification.View.CreatePropertyDictionary();
        Assert.True(target.TryParseDeclaration(3, "4px"));
        Assert.True(source.TryParseDeclaration(name, value));
        Assert.Throws<RmlException>(() => target.Merge(source, int.MinValue));
        source.Import(source, int.MaxValue);

        if (name == "paint")
        {
            Assert.True(source.TryParseDeclaration(5, "red"));
            var snapshot = source.Snapshot();
            Assert.Equal(-1, snapshot.Properties[5].Specificity);
            Assert.Equal(int.MaxValue, snapshot.VariableShorthands[254].Specificity);
        }

        Assert.Throws<RmlException>(() => target.Merge(source, 1));
        var result = target.Snapshot();
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), Assert.Single(result.Properties).Value.NumericValue);
        Assert.Empty(result.CustomProperties);
        Assert.Empty(result.VariableShorthands);
    }

    [Fact]
    public void CompositionRejectsOtherSpecificationsAndTheGlobalScope()
    {
        using var ui = RmlUi.Create();
        var targetSpecification = ui.CreatePropertySpecification("inset-options")
            .RegisterProperty(3, "inset", "2px", "length");
        var sourceSpecification = ui.CreatePropertySpecification("gutter-options")
            .RegisterProperty(3, "gap", "4px", "length")
            .RegisterProperty(7, "extent", "6px", "length");
        using var target = targetSpecification.View.CreatePropertyDictionary().SetPropertyDefaults();
        using var source = sourceSpecification.View.CreatePropertyDictionary().SetPropertyDefaults();
        using var global = ui.CreatePropertyDictionary();
        Assert.True(global.TryParseDeclaration("width", "19px"));

        Assert.Throws<RmlException>(() => target.Import(source, 10));
        Assert.Throws<RmlException>(() => target.Merge(source));
        Assert.Throws<RmlException>(() => target.CopyFrom(source, "gap"));
        Assert.Throws<RmlException>(() => target.CopyFrom(source, "--missing"));
        // Public local and global wrappers have distinct types. Exercise the shared native guard directly.
        var localHandle = GetBackingDictionary(target);
        Assert.Throws<RmlException>(() => global.Import(localHandle));
        Assert.Throws<RmlException>(() => localHandle.Merge(global));
        Assert.Throws<RmlException>(() => global.CopyFrom(localHandle, "inset"));
        Assert.Throws<RmlException>(() => localHandle.CopyFrom(global, "width"));
        Assert.Equal("inset: 2px", target.Format());
        Assert.Equal("gap: 4px;extent: 6px", source.Format());
        Assert.Equal("width: 19px", global.Format());

        source.Dispose();
        Assert.Throws<ObjectDisposedException>(() => target.Import(source));
    }

    [Fact]
    public void AliasedEffectsComposeUsingTheSameNativeSpecification()
    {
        using var ui = RmlUi.Create();
        var brightness = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification("brightness"));
        var contrast = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification("contrast"));
        var id = Assert.IsType<byte>(brightness.GetPropertyId("value"));
        using var target = brightness.CreatePropertyDictionary();
        using var source = contrast.CreatePropertyDictionary();
        Assert.True(source.TryParseDeclaration(id, "0.5"));
        Assert.True(target.CopyFrom(source, "value"));
        Assert.Equal(source.Get("value"), target.Get("value"));
        Assert.True(target.Remove(id));
        Assert.True(target.CopyFrom(source, id));
        Assert.Equal(source.Get(id), target.Get(id));
        target.Import(source, 10).Merge(source, 12);
        var property = Assert.Single(target.Snapshot().Properties).Value;
        Assert.Equal(new RmlNumericValue(0.5f, RmlUnit.Number), property.NumericValue);
        Assert.Equal(11, property.Specificity);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_dictionary")]
    private static extern ref RmlPropertyDictionary GetBackingDictionary(RmlLocalPropertyDictionary dictionary);

    [Fact]
    public void TypedLocalEntriesKeepShorthandIdsSeparateAndRespectSpecificationOwnership()
    {
        using var ui = RmlUi.Create();
        var specification = ui.CreatePropertySpecification("typed-entries")
            .RegisterProperty(9, "extent", "2px", "length")
            .RegisterProperty(5, "color", "blue", "color")
            .RegisterShorthand(9, "paint", ["extent", "color"], RmlShorthandType.RecursiveRepeat);
        using var source = specification.View.CreatePropertyDictionary();
        using var target = specification.View.CreatePropertyDictionary();
        Assert.True(source.TryParseShorthand(9, "var(--source)"));
        Assert.True(source.TryParseDeclaration(9, "8px"));
        source.SetSource(new RmlPropertySource("palette.rcss", 12, ".paint")).Import(source, 20);
        Assert.True(target.TryParseShorthand(9, "var(--target)"));
        target.Import(target, 100);

        Assert.True(target.CopyFrom(source, 9));
        Assert.Equal(source.Get(9), target.Get(9));
        Assert.Equal(new RmlNumericValue(8, RmlUnit.Px), target.Get(9)?.NumericValue);
        Assert.Equal(20, target.Get(9)?.Specificity);
        Assert.Equal("var(--target)", target.GetVariableShorthand(9)?.Value);
        Assert.True(target.CopyVariableShorthandFrom(source, 9));
        Assert.Equal(source.GetVariableShorthand(9), target.GetVariableShorthand(9));
        Assert.Equal("palette.rcss", target.GetVariableShorthand(9)?.Source?.Path);

        Assert.True(target.RemoveVariableShorthand(9));
        Assert.Equal(RmlUnit.ShorthandPlaceholder, target.Get(5)?.Unit);
        Assert.NotNull(target.Get(9));
        Assert.True(target.CopyVariableShorthandFrom(source, 9));
        Assert.True(target.Remove(9));
        Assert.Null(target.Get(9));
        Assert.NotNull(target.GetVariableShorthand(9));
        Assert.False(target.Remove(9));
        Assert.Null(target.Get(128));
        Assert.Null(target.GetVariableShorthand(255));
        Assert.False(target.RemoveVariableShorthand(0));
        Assert.False(target.CopyFrom(source, 10));

        var other = ui.CreatePropertySpecification("other-entries").RegisterProperty(9, "extent", "2px", "length");
        using var foreign = other.View.CreatePropertyDictionary().SetPropertyDefaults();
        Assert.Throws<RmlException>(() => target.CopyFrom(foreign, 9));
        Assert.Throws<RmlException>(() => target.CopyVariableShorthandFrom(foreign, 9));
        Assert.NotNull(target.GetVariableShorthand(9));
        target.Dispose();
        Assert.Throws<ObjectDisposedException>(() => target.Get(9));
    }

    [Fact]
    public void NamedEntriesObeyLocalLookupCopyAndRemovalRules()
    {
        using var ui = RmlUi.Create();
        var specification = ui.CreatePropertySpecification("named-entries")
            .RegisterProperty(3, "width", "2px", "length")
            .RegisterProperty(5, "color", "blue", "color")
            .RegisterShorthand(254, "paint", ["color"], RmlShorthandType.RecursiveRepeat);
        using var target = specification.View.CreatePropertyDictionary();
        using var source = specification.View.CreatePropertyDictionary();
        Assert.True(target.TryParseDeclaration("width", "4px"));
        Assert.True(target.TryParseDeclaration("--Tone", "blue"));
        target.Import(target, 100);

        Assert.True(source.TryParseDeclaration("width", "8px"));
        Assert.True(source.TryParseDeclaration("--Tone", "red"));
        Assert.True(source.TryParseDeclaration("--tone", "green"));
        Assert.True(source.TryParseDeclaration("paint", "var(--Tone)"));
        var sourceInfo = new RmlPropertySource("style/paint.rcss", 12, ".paint");
        Assert.Same(source, source.SetSource(sourceInfo));

        var width = Assert.IsType<RmlStyleProperty>(source.Get("width"));
        Assert.Equal("", width.Name);
        Assert.Equal(new RmlNumericValue(8, RmlUnit.Px), width.NumericValue);
        Assert.Equal(sourceInfo, width.Source);
        Assert.Equal("--Tone", source.Get("--Tone")?.Name);
        Assert.Equal("var(--Tone)", source.Get("paint")?.Value);
        Assert.Equal("", source.Get("paint")?.Name);
        Assert.Null(source.Get("height"));
        Assert.Null(source.Get("--TONE"));
        Assert.True(target.CopyFrom(source, "width"));
        Assert.Equal(width, target.Get("width"));
        Assert.True(target.CopyFrom(source, "--Tone"));
        Assert.Equal("red", target.Get("--Tone")?.Value);
        Assert.Equal(sourceInfo, target.Get("--Tone")?.Source);
        Assert.Null(target.Get("--tone"));
        Assert.True(target.CopyFrom(source, "paint"));
        Assert.Equal(sourceInfo, target.Get("paint")?.Source);
        Assert.Null(target.Get("color"));
        Assert.True(target.CopyFrom(source, "color"));
        Assert.Equal(RmlUnit.ShorthandPlaceholder, target.Get("color")?.Unit);

        Assert.True(target.Remove("paint"));
        Assert.False(target.Remove("paint"));
        Assert.Null(target.Get("paint"));
        Assert.Equal(RmlUnit.ShorthandPlaceholder, target.Get("color")?.Unit);
        Assert.True(target.Remove("color"));
        Assert.True(source.Remove("--Tone"));
        Assert.Equal("green", source.Get("--tone")?.Value);
        Assert.False(target.CopyFrom(source, "--Tone"));
        Assert.Equal("red", target.Get("--Tone")?.Value);
        Assert.True(target.Remove("--Tone"));
        Assert.True(target.Remove("width"));
        Assert.False(target.Remove("width"));
        Assert.True(target.IsEmpty);
        Assert.Equal(width, source.Get("width"));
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
