using System.Collections;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EffectParserChainTests
{
    [Theory]
    [InlineData("decorator")]
    [InlineData("filter")]
    [InlineData("font-effect")]
    public void EffectPropertyChainUsesFirstMatchForDefaultsAndDeclarations(string kind)
    {
        using var ui = RmlUi.Create();
        var attempts = new List<string>();
        ui.RegisterStyleParser("preset-size", (value, arguments) =>
        {
            attempts.Add(Assert.Single(arguments).Key);
            return arguments.TryGetValue(value, out var length) ? RmlParserValue.FromNumber(length, RmlUnit.Px) : null;
        });
        var property = new RmlEffectProperty("extent", "small", "preset-size", "4px=9")
        {
            FallbackParsers = [new("preset-size", "small=3"), new("length")]
        };
        Register(ui, kind, property);
        Assert.Equal(new[] { "4px", "small" }, attempts);

        var spec = Assert.IsType<RmlEffectSpecification>(GetSpecification(ui, kind));
        var globalId = ui.RegisterStyleProperty("extent", "99px", "length");
        byte propertyId = Assert.IsType<byte>(spec.GetPropertyId("extent"));
        byte shorthandId = Assert.IsType<byte>(spec.GetShorthandId(kind));
        var definition = Assert.IsType<RmlEffectPropertyDefinition>(spec.GetPropertyDefinition("extent"));
        Assert.Equal(definition, spec.GetPropertyDefinition(propertyId));
        Assert.Equal(propertyId, definition.Id);
        Assert.Equal(new[] { propertyId }, spec.GetRegisteredProperties());
        Assert.False(definition.IsInherited);
        Assert.False(definition.IsLayoutForced);
        Assert.Equal(RmlRelativeTarget.None, definition.RelativeTarget);
        Assert.Empty(spec.GetRegisteredInheritedProperties());
        Assert.Empty(spec.GetRegisteredPropertiesForcingLayout());
        var shorthand = Assert.IsType<RmlEffectShorthandDefinition>(spec.GetShorthandDefinition(kind));
        Assert.Equal(shorthandId, shorthand.Id);
        Assert.Equal(RmlShorthandType.FallThrough, shorthand.Type);
        Assert.False(shorthand.IsInherited);
        Assert.Equal(new RmlEffectShorthandItem(propertyId, null, false, false), Assert.Single(shorthand.Items));
        Assert.Equal<RmlEffectShorthandItem>(shorthand.Items, spec.GetShorthandDefinition(shorthandId)!.Items);
        Assert.Equal(new[] { "4px", "small" }, attempts);

        var size = Assert.IsType<RmlStyleProperty>(spec.GetDefaultValue("extent"));
        Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), size.NumericValue);
        Assert.Equal(new RmlNumericValue(99, RmlUnit.Px), ui.GetPropertyDefinition(globalId)!.DefaultValue.NumericValue);
        Assert.Equal(size, definition.DefaultValue);
        Assert.Equal(size, spec.GetDefaultValue(propertyId));
        Assert.Equal(1, size.ParserIndex);

        Assert.True(spec.TryParsePropertyDeclaration(kind, "4px", out var precedence));
        var first = Assert.Single(precedence).Value;
        Assert.Equal(new RmlNumericValue(9, RmlUnit.Px), first.NumericValue);
        Assert.Equal(0, first.ParserIndex);

        Assert.True(spec.TryParsePropertyDeclaration("extent", "16px", out var fallback));
        var last = Assert.Single(fallback).Value;
        Assert.Equal(new RmlNumericValue(16, RmlUnit.Px), last.NumericValue);
        Assert.Equal(2, last.ParserIndex);
        Assert.True(spec.TryParseShorthandDeclaration(shorthandId, "4px", out var fromShorthand));
        Assert.Equal(first, fromShorthand[propertyId]);
        Assert.True(spec.TryParsePropertyDeclaration(propertyId, "16px", out var fromLonghand));
        Assert.Equal(last, fromLonghand[propertyId]);
        Assert.False(spec.TryParseShorthandDeclaration(shorthandId, "invalid", out var empty));
        Assert.Empty(empty);
        Assert.False(spec.TryParsePropertyDeclaration(kind, "invalid", out _));
    }

    [Theory]
    [InlineData("decorator")]
    [InlineData("filter")]
    [InlineData("font-effect")]
    public void FailedEffectParserChainDoesNotReserveAnInstancerName(string kind)
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("default failed");
        ui.RegisterStyleParser("throws-on-default", (_, _) => throw error);

        var spec = new RmlEffectProperty("extent", "6px", "throws-on-default") { FallbackParsers = [new("length")] };
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => Register(ui, kind, spec)));
        Assert.Null(GetSpecification(ui, kind));

        var native = new RmlEffectProperty("extent", "6px", "length");
        Assert.Throws<RmlException>(() => Register(ui, kind, native with { FallbackParsers = [new("unknown-parser")] }));
        Assert.Throws<RmlException>(() => Register(ui, kind, native with { FallbackParsers = [new("keyword", "auto=abc")] }));
        Assert.Throws<RmlException>(() => Register(ui, kind, native with { FallbackParsers = [new("keyword", "auto=3junk")] }));
        Assert.Throws<RmlException>(() => Register(ui, kind, native with { FallbackParsers = [new("keyword", "auto=2147483647")] }));
        Assert.Throws<RmlException>(() => Register(ui, kind, native with { FallbackParsers = [new("keyword", "auto=2147483646,next")] }));
        Assert.Throws<RmlException>(() => Register(ui, kind, native with { DefaultValue = "invalid", FallbackParsers = [new("number")] }));
        Assert.Null(GetSpecification(ui, kind));

        Register(ui, kind, native with { FallbackParsers = [new("number")] });
        var recovered = Assert.IsType<RmlEffectSpecification>(GetSpecification(ui, kind));
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px), recovered.GetDefaultValue("extent")?.NumericValue);
    }

    [Theory]
    [InlineData("decorator")]
    [InlineData("filter")]
    public void EffectSchemaCannotRegisterInAReplacementSession(string kind)
    {
        using var original = RmlUi.Create();
        RmlUi? replacement = null;
        void ReplaceSession()
        {
            if (replacement is not null) return;
            original.Dispose();
            replacement = RmlUi.Create();
        }

        try
        {
            if (kind == "decorator")
            {
                var properties = new CallbackList<RmlDecoratorProperty>([new("extent", "6px", "length")], ReplaceSession);
                Assert.Throws<ObjectDisposedException>(() => original.RegisterDecoratorInstancer("preset-effect", properties, _ => null));
            }
            else
            {
                var fallback = new CallbackList<RmlStyleParserBinding>([new("number")], ReplaceSession);
                var property = new RmlEffectProperty("extent", "6px", "length") { FallbackParsers = fallback };
                Assert.Throws<ObjectDisposedException>(() => Register(original, kind, property));
            }
            var current = Assert.IsType<RmlUi>(replacement);
            Assert.Null(GetSpecification(current, kind));
            Register(current, kind, new("extent", "6px", "length"));
            Assert.IsType<RmlEffectSpecification>(GetSpecification(current, kind));
        }
        finally { replacement?.Dispose(); }
    }

    private sealed class CallbackList<T>(IReadOnlyList<T> items, Action onEnumerate) : IReadOnlyList<T>
    {
        public int Count => items.Count;
        public T this[int index] => items[index];

        public IEnumerator<T> GetEnumerator()
        {
            onEnumerate();
            return items.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static void Register(RmlUi ui, string kind, RmlEffectProperty property)
    {
        switch (kind)
        {
            case "decorator":
                ui.RegisterDecoratorInstancer("preset-effect",
                    [new(property.Name, property.DefaultValue, property.Parser, property.Parameters) { FallbackParsers = property.FallbackParsers }], _ => null);
                break;
            case "filter":
                ui.RegisterFilterInstancer("preset-effect", [property], _ => null);
                break;
            case "font-effect":
                ui.RegisterFontEffectInstancer("preset-effect", [property], _ => null);
                break;
        }
    }

    private static RmlEffectSpecification? GetSpecification(RmlUi ui, string kind) => kind switch
    {
        "decorator" => ui.GetDecoratorSpecification("preset-effect"),
        "filter" => ui.GetFilterSpecification("preset-effect"),
        "font-effect" => ui.GetFontEffectSpecification("preset-effect"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
