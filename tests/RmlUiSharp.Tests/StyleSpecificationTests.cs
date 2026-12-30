using System.Globalization;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StyleSpecificationTests
{
    [Fact]
    public void RegisteredDefinitionsAndShorthandExposeNativeMetadata()
    {
        using var ui = RmlUi.Create();
        var all = ui.GetRegisteredProperties();
        var inherited = ui.GetRegisteredInheritedProperties();
        var layout = ui.GetRegisteredPropertiesForcingLayout();
        Assert.Contains(RmlPropertyId.Width, all);
        Assert.Contains(RmlPropertyId.Color, all);
        Assert.Contains(RmlPropertyId.FontSize, inherited);
        Assert.Contains(RmlPropertyId.Color, inherited);
        Assert.DoesNotContain(RmlPropertyId.Width, inherited);
        Assert.Contains(RmlPropertyId.Width, layout);
        Assert.Contains(RmlPropertyId.FontSize, layout);
        Assert.DoesNotContain(RmlPropertyId.Color, layout);
        Assert.All(inherited, id => Assert.Contains(id, all));
        Assert.All(layout, id => Assert.Contains(id, all));

        var width = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition(RmlPropertyId.Width));
        Assert.Equal(RmlPropertyId.Width, width.Id);
        Assert.Equal("width", width.Name);
        Assert.False(width.IsInherited);
        Assert.True(width.IsLayoutForced);
        Assert.Equal(RmlRelativeTarget.ContainingBlockWidth, width.RelativeTarget);
        Assert.Equal("auto", width.DefaultValue.Text);
        var font = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition("font-size"));
        Assert.Equal(RmlPropertyId.FontSize, font.Id);
        Assert.True(font.IsInherited);
        Assert.True(font.IsLayoutForced);
        Assert.Equal(RmlRelativeTarget.ParentFontSize, font.RelativeTarget);
        Assert.Equal(new RmlNumericValue(12, RmlUnit.Px), font.DefaultValue.NumericValue);
        Assert.Null(ui.GetPropertyDefinition(RmlPropertyId.Invalid));
        Assert.Null(ui.GetPropertyDefinition("not-a-real-property"));

        var margin = ui.GetShorthandUnderlyingProperties(RmlShorthandId.Margin);
        Assert.Equal(4, margin.Count);
        Assert.Contains(RmlPropertyId.MarginTop, margin);
        Assert.Contains(RmlPropertyId.MarginRight, margin);
        Assert.Contains(RmlPropertyId.MarginBottom, margin);
        Assert.Contains(RmlPropertyId.MarginLeft, margin);
        Assert.Empty(ui.GetShorthandUnderlyingProperties(RmlShorthandId.Invalid));
    }

    [Fact]
    public void ShorthandDefinitionsRetainOrderAndNestedRulesForAllBuiltIns()
    {
        using var ui = RmlUi.Create();
        var margin = Assert.IsType<RmlShorthandDefinition>(ui.GetShorthandDefinition("margin"));
        Assert.Equal(RmlShorthandType.Box, margin.Type);
        Assert.False(margin.IsInherited);
        Assert.Equal([RmlPropertyId.MarginTop, RmlPropertyId.MarginRight, RmlPropertyId.MarginBottom, RmlPropertyId.MarginLeft],
            margin.Items.Select(item => item.Property!.Value));
        var border = Assert.IsType<RmlShorthandDefinition>(ui.GetShorthandDefinition(RmlShorthandId.Border));
        Assert.Equal(RmlShorthandType.RecursiveRepeat, border.Type);
        Assert.Equal([RmlShorthandId.BorderTop, RmlShorthandId.BorderRight, RmlShorthandId.BorderBottom, RmlShorthandId.BorderLeft],
            border.Items.Select(item => item.Shorthand!.Value));
        Assert.True(ui.GetShorthandDefinition("font")!.IsInherited);
        Assert.Equal(RmlShorthandType.Flex, ui.GetShorthandDefinition("flex")!.Type);
        Assert.Null(ui.GetShorthandDefinition("missing"));
        Assert.Null(ui.GetShorthandDefinition(RmlShorthandId.Invalid));
        Assert.Null(ui.GetShorthandDefinition((RmlShorthandId)255));

        var inherited = ui.GetRegisteredInheritedProperties();
        foreach (var id in Enum.GetValues<RmlShorthandId>().Where(id => id != RmlShorthandId.Invalid))
        {
            var definition = Assert.IsType<RmlShorthandDefinition>(ui.GetShorthandDefinition(id));
            Assert.Equal(id, definition.Id);
            Assert.Equal(ui.GetShorthandName(id), definition.Name);
            Assert.True(Enum.IsDefined(definition.Type));
            Assert.NotEmpty(definition.Items);
            var expanded = new HashSet<RmlPropertyId>();
            foreach (var item in definition.Items)
            {
                Assert.NotEqual(item.Property.HasValue, item.Shorthand.HasValue);
                if (item.Property is { } property) expanded.Add(property);
                else expanded.UnionWith(ui.GetShorthandUnderlyingProperties(item.Shorthand!.Value));
            }
            Assert.True(expanded.SetEquals(ui.GetShorthandUnderlyingProperties(id)));
            Assert.Equal(expanded.Overlaps(inherited), definition.IsInherited);
        }
        ui.Dispose();
        Assert.Equal("margin", margin.Name);
        Assert.Throws<ObjectDisposedException>(() => ui.GetShorthandDefinition("margin"));
    }

    [Fact]
    public void DefinitionFormattingPreservesKeywordTextWhenTheNativeFlagIsFalse()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseProperty(RmlPropertyId.Width, "auto", out var automatic));
        using var keyword = Assert.IsType<RmlParsedProperty>(automatic);
        Assert.Equal(RmlUnit.Keyword, keyword.Value.Unit);
        Assert.Equal(("auto", false), keyword.GetDefinitionValue());

        Assert.True(ui.TryParseProperty(RmlPropertyId.Width, "48px", out var width));
        using var length = Assert.IsType<RmlParsedProperty>(width);
        Assert.Equal(("48px", true), length.GetDefinitionValue());
        Assert.False(ui.TryParseProperty(RmlPropertyId.Width, "invalid-length", out _));
        Assert.Equal(("auto", false), keyword.GetDefinitionValue());
    }

    [Fact]
    public void DefinitionFormattingCanonicalizesTransformPrimitivesAndTypedNone()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseProperty(RmlPropertyId.Transform,
            "translateX(12.500%) rotate(0.5rad) scaleY(2.000)", out var transform));
        using var primitives = Assert.IsType<RmlParsedProperty>(transform);
        Assert.Equal(RmlUnit.Transform, primitives.Value.Unit);
        Assert.Equal(("translateX(12.5%) rotate(28.648deg) scaleY(2)", true), primitives.GetDefinitionValue());

        Assert.True(ui.TryParseProperty(RmlPropertyId.Transform, "none", out var none));
        using var empty = Assert.IsType<RmlParsedProperty>(none);
        Assert.Equal(RmlUnit.Transform, empty.Value.Unit);
        Assert.Equal(("none", true), empty.GetDefinitionValue());
    }

    [Theory]
    [InlineData(RmlPropertyId.Decorator, RmlUnit.Decorator, "panel content-box, badge padding-box")]
    [InlineData(RmlPropertyId.Filter, RmlUnit.Filter, "opacity(0.5) blur(2px)")]
    public void DefinitionFormattingPreservesAuthoredEffectsAndCanonicalizesEmptyLists(
        RmlPropertyId id, RmlUnit unit, string declaration)
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseProperty(id, declaration, out var parsed));
        using var effects = Assert.IsType<RmlParsedProperty>(parsed);
        Assert.Equal(unit, effects.Value.Unit);
        Assert.Equal((declaration, true), effects.GetDefinitionValue());

        foreach (string input in new[] { "none", "" })
        {
            Assert.True(ui.TryParseProperty(id, input, out var emptyProperty));
            using var empty = Assert.IsType<RmlParsedProperty>(emptyProperty);
            Assert.Equal(unit, empty.Value.Unit);
            Assert.Equal(("none", true), empty.GetDefinitionValue());
        }
    }

    [Fact]
    public void RetainedDefinitionFormattingUsesTheOriginalParserWithoutReparsing()
    {
        using var ui = RmlUi.Create();
        int calls = 0;
        ui.RegisterStyleParser("status-parser", (text, parameters) =>
        {
            calls++;
            return RmlParserValue.FromKeyword(parameters.TryGetValue(text, out var value) ? value : 42);
        });
        var id = ui.RegisterStyleProperty("status-label", "ready", "status-parser", "ready=7");
        using var dictionary = ui.CreatePropertyDictionary();
        Assert.True(dictionary.TryParseDeclaration(id, "ready"));
        Assert.True(dictionary.TryGetParsedProperty(id, out var retained));
        using var property = Assert.IsType<RmlParsedProperty>(retained);
        dictionary.Dispose();
        Assert.Equal(id, property.Id);
        Assert.Equal("status-label", property.Value.Name);
        Assert.True(ui.TryParseProperty(id, "unmapped", out var other));
        using var unmapped = Assert.IsType<RmlParsedProperty>(other);
        var before = calls;
        var result = property.GetDefinitionValue();
        Assert.Equal(("ready", false), result);
        Assert.Equal(("42", false), unmapped.GetDefinitionValue());
        Assert.Equal(before, calls);
        property.Dispose();
        Assert.Throws<ObjectDisposedException>(() => property.GetDefinitionValue());
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => unmapped.GetDefinitionValue());
        Assert.Equal("ready", result.Text);
    }

    [Fact]
    public void ParsedPropertiesApplyByIdAndSurviveAsSnapshotsAfterDisposal()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("style-specification", 200, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        var box = document["box"];
        Assert.False(ui.TryParseProperty(RmlPropertyId.Invalid, "1px", out var missing));
        Assert.Null(missing);
        Assert.False(ui.TryParseProperty(RmlPropertyId.Width, "not-a-length", out var invalid));
        Assert.Null(invalid);
        Assert.True(ui.TryParseProperty(RmlPropertyId.Width, "48px", out var parsed));
        using var width = Assert.IsType<RmlParsedProperty>(parsed);
        Assert.Equal(RmlPropertyId.Width, width.Id);
        var snapshot = width.Value;
        Assert.Equal("width", snapshot.Name);
        Assert.Equal(new RmlNumericValue(48, RmlUnit.Px), snapshot.NumericValue);
        Assert.Same(box, box.SetStyle(width));
        context.Update();
        Assert.Equal(new RmlNumericValue(48, RmlUnit.Px), box.GetStyleProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Equal(new RmlNumericValue(48, RmlUnit.Px), box.GetLocalStyleProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Null(box.GetStyleProperty(RmlPropertyId.Invalid));
        Assert.Null(box.GetLocalStyleProperty(RmlPropertyId.Invalid));
        width.Dispose();
        Assert.Equal(new RmlNumericValue(48, RmlUnit.Px), snapshot.NumericValue);
        Assert.Throws<ObjectDisposedException>(() => width.Value);
        Assert.Throws<ObjectDisposedException>(() => box.SetStyle(width));
        Assert.Same(box, box.RemoveStyle(RmlPropertyId.Width));
        context.Update();
        Assert.Null(box.GetLocalStyleProperty(RmlPropertyId.Width));
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => box.GetStyleProperty(RmlPropertyId.Width));
        Assert.Throws<ObjectDisposedException>(() => box.GetLocalStyleProperty(RmlPropertyId.Width));
        Assert.Throws<ObjectDisposedException>(() => box.RemoveStyle(RmlPropertyId.Width));
    }

    [Fact]
    public void ParsedPropertiesAnimateAndRejectMismatchedOrDisposedHandles()
    {
        var clock = new Clock();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("style-spec-animation", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box' style='opacity:0'/></body></rml>").Show();
        context.Update();
        var box = document["box"];
        Assert.True(ui.TryParseProperty(RmlPropertyId.Opacity, "0", out var startValue));
        Assert.True(ui.TryParseProperty(RmlPropertyId.Opacity, "1", out var endValue));
        Assert.True(ui.TryParseProperty(RmlPropertyId.Width, "10px", out var wrongValue));
        using var start = Assert.IsType<RmlParsedProperty>(startValue);
        using var end = Assert.IsType<RmlParsedProperty>(endValue);
        using var wrong = Assert.IsType<RmlParsedProperty>(wrongValue);
        Assert.False(box.AddAnimationKey(end, TimeSpan.FromSeconds(1)));
        Assert.Throws<ArgumentException>(() => box.Animate(end, TimeSpan.FromSeconds(1), start: wrong));
        Assert.True(box.Animate(end, TimeSpan.FromSeconds(1), new RmlTween(RmlTweenCurve.Linear), start: start));
        Assert.True(box.AddAnimationKey(start, TimeSpan.FromSeconds(1), new RmlTween(RmlTweenCurve.Linear)));
        for (var i = 0; i < 10; i++) { clock.Time += .05; context.Update(); }
        Assert.InRange(double.Parse(box.GetStyle("opacity"), CultureInfo.InvariantCulture), .45, .55);
        end.Dispose();
        Assert.Throws<ObjectDisposedException>(() => box.Animate(end, TimeSpan.FromSeconds(1)));
        Assert.Throws<ObjectDisposedException>(() => box.AddAnimationKey(end, TimeSpan.FromSeconds(1)));
        Assert.Throws<ObjectDisposedException>(() => box.Animate(start, TimeSpan.FromSeconds(1), start: end));
    }

    [Fact]
    public void InlineStyleIdsSupportNativeLonghandsShorthandsAndCustomProperties()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("style-ids", 200, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        var box = document["box"];
        var custom = ui.RegisterStyleProperty("typed-id-width", "1px", "length");
        Assert.Same(box, box.SetStyle(RmlPropertyId.Width, "30px"));
        Assert.Same(box, box.SetStyle(RmlShorthandId.Margin, "4px"));
        Assert.Same(box, box.SetStyle(custom, "12px"));
        context.Update();
        Assert.Equal(new RmlNumericValue(30, RmlUnit.Px), box.GetLocalStyleProperty(RmlPropertyId.Width)?.NumericValue);
        Assert.Equal(new RmlNumericValue(4, RmlUnit.Px), box.GetLocalStyleProperty(RmlPropertyId.MarginLeft)?.NumericValue);
        Assert.Equal(new RmlNumericValue(12, RmlUnit.Px), box.GetLocalStyleProperty(custom)?.NumericValue);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.SetStyle(RmlPropertyId.Invalid, "1px"));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.SetStyle(RmlShorthandId.Invalid, "1px"));
        Assert.Throws<RmlException>(() => box.SetStyle(RmlPropertyId.Width, "invalid"));
        Assert.Equal(new RmlNumericValue(30, RmlUnit.Px), box.GetLocalStyleProperty(RmlPropertyId.Width)?.NumericValue);
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => box.SetStyle(RmlPropertyId.Width, "1px"));
        Assert.Throws<ObjectDisposedException>(() => box.SetStyle(RmlShorthandId.Margin, "1px"));
    }

    [Fact]
    public void DefinitionFlagsMatchTheRegisteredPropertySets()
    {
        using var ui = RmlUi.Create();
        var inherited = ui.GetRegisteredInheritedProperties();
        var layout = ui.GetRegisteredPropertiesForcingLayout();
        var all = ui.GetRegisteredProperties();
        Assert.Equal(Enum.GetValues<RmlPropertyId>().Skip(1), all);
        foreach (var id in all)
        {
            var definition = Assert.IsType<RmlPropertyDefinition>(ui.GetPropertyDefinition(id));
            Assert.Equal(id, definition.Id);
            Assert.Equal(ui.GetPropertyName(id), definition.Name);
            Assert.Equal(inherited.Contains(id), definition.IsInherited);
            Assert.Equal(layout.Contains(id), definition.IsLayoutForced);
            Assert.True(Enum.IsDefined(definition.RelativeTarget));
        }
        foreach (var shorthand in Enum.GetValues<RmlShorthandId>().Skip(1))
        {
            var ids = ui.GetShorthandUnderlyingProperties(shorthand);
            Assert.NotEmpty(ids);
            Assert.All(ids, id => Assert.Contains(id, all));
            Assert.Distinct(ids);
        }
        Assert.Null(ui.GetPropertyDefinition((RmlPropertyId)255));
        Assert.Null(ui.GetShorthandName((RmlShorthandId)255));
    }

    [Fact]
    public void ANewSessionCannotReuseAStaleParsedProperty()
    {
        using var first = RmlUi.Create();
        Assert.True(first.TryParseProperty(RmlPropertyId.Width, "2em", out var old));
        first.Dispose();
        using var second = RmlUi.Create();
        using var context = second.CreateContext("new-session", 32, 32);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>").Show();
        Assert.True(second.TryParseProperty(RmlPropertyId.Width, "7px", out var current));
        using (current)
        {
            Assert.Throws<ObjectDisposedException>(() => document["box"].SetStyle(old));
            Assert.Throws<ObjectDisposedException>(() => old.Value);
            old.Dispose();
            Assert.Equal(7, document["box"].SetStyle(current).GetLocalStyleProperty(RmlPropertyId.Width)!.NumericValue.Number);
        }
    }

    private sealed class Clock : IRmlSystemInterface
    {
        public double Time { get; set; }
        public double? GetElapsedTime() => Time;
    }
}
