using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CustomFontEffectTests
{
    private sealed class Effect(bool unique, Action? onRelease = null, byte pixel = 173,
        RmlColor? color = null, RmlEffectLayer layer = RmlEffectLayer.Back) : IRmlCustomFontEffect
    {
        public RmlColor Color => color ?? new(255, 0, 0);
        public RmlEffectLayer Layer => layer;
        public bool HasUniqueTexture => unique;
        public int Metrics { get; private set; }
        public int Generates { get; private set; }
        public int Releases { get; private set; }
        public RmlGlyphEffectMetrics? GetGlyphMetrics(RmlGlyphBitmap glyph, RmlGlyphEffectMetrics original)
        {
            Metrics++;
            if (glyph.Pixels.IsEmpty) return null;
            Assert.Equal(glyph.Width * glyph.Height * (glyph.Format == RmlGlyphBitmapFormat.A8 ? 1 : 4), glyph.Pixels.Length);
            return unique ? new(original.OriginX - 2, original.OriginY - 2, original.Width + 4, original.Height + 4)
                : original with { OriginX = original.OriginX + 2 };
        }
        public void GenerateGlyphTexture(RmlGlyphBitmap glyph, RmlGlyphEffectTexture texture)
        {
            Generates++;
            Assert.Equal(glyph.Width + 4, texture.Width);
            Assert.Equal(glyph.Height + 4, texture.Height);
            for (var y = 0; y < texture.Height; y++)
            {
                var row = texture.GetRow(y);
                Assert.Equal(texture.Width * 4, row.Length);
                Assert.All(row.ToArray(), b => Assert.Equal(0, b));
                row.Fill(pixel);
            }
        }
        public void OnRelease()
        {
            Releases++;
            onRelease?.Invoke();
        }
    }

    [Fact]
    public void ParsedAndInheritedFontEffectSummariesKeepNativeOrderWithoutReinstancing()
    {
        using var ui = RmlUi.Create();
        var frontColor = new RmlColor(40, 50, 60, 128);
        var front = new Effect(unique: false, color: frontColor, layer: RmlEffectLayer.Front);
        int factoryCalls = 0;
        ui.RegisterFontEffectInstancer("snapshot-front", [new("amount", "2px", "length")], _ =>
        {
            factoryCalls++;
            return front;
        });
        Assert.True(ui.TryParseProperty(RmlPropertyId.FontEffect,
            "snapshot-front(3px), shadow(1px 2px #0f0), outline(1px #00f)", out var property));
        using var parsed = property;
        Assert.True(parsed.TryGetFontEffects(out var parsedEffects));

        using var context = ui.CreateContext("font-effect-snapshot", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='child'/></body></rml>").Show();
        document.Root.SetStyle(parsed);
        context.Update();
        Assert.True(document["child"].TryGetParsedStyleProperty(RmlPropertyId.FontEffect, out var propertyFromElement));
        using var resolved = propertyFromElement;
        Assert.True(resolved.TryGetFontEffects(out var inheritedEffects));
        Assert.Equal(parsedEffects.ToArray(), inheritedEffects.ToArray());
        Assert.Equal(1, factoryCalls);
        Assert.Equal(0, front.Metrics);
        Assert.Equal(0, front.Generates);

        parsed.Dispose();
        resolved.Dispose();
        Assert.Throws<ObjectDisposedException>(() => parsed.TryGetFontEffects(out _));
        ui.Dispose();
        Assert.Equal(1, front.Releases);
        Assert.Collection(inheritedEffects,
            effect =>
            {
                Assert.Equal(new RmlColor(0, 255, 0), effect.Color);
                Assert.Equal(RmlEffectLayer.Back, effect.Layer);
                Assert.False(effect.HasUniqueTexture);
            },
            effect =>
            {
                Assert.Equal(new RmlColor(0, 0, 255), effect.Color);
                Assert.Equal(RmlEffectLayer.Back, effect.Layer);
                Assert.True(effect.HasUniqueTexture);
            },
            effect =>
            {
                Assert.Equal(frontColor, effect.Color);
                Assert.Equal(RmlEffectLayer.Front, effect.Layer);
                Assert.False(effect.HasUniqueTexture);
            });
        Assert.Equal(parsedEffects.ToArray(), inheritedEffects.ToArray());
    }

    [Theory]
    [InlineData(RmlPropertyId.FontEffect, "none")]
    [InlineData(RmlPropertyId.Width, "20px")]
    public void FontEffectReadbackDeclinesPropertiesWithoutInstantiatedEffects(RmlPropertyId id, string text)
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseProperty(id, text, out var property));
        using var parsed = property;
        Assert.False(parsed.TryGetFontEffects(out var effects));
        Assert.Null(effects);
        ui.Dispose();
        Assert.Throws<ObjectDisposedException>(() => parsed.TryGetFontEffects(out _));
    }

    [Fact]
    public void ThrowingEffectReleaseLeavesDictionaryDisposed()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("effect release");
        var effect = new Effect(false, () => throw error);
        ui.RegisterFontEffectInstancer("release-test", [new("amount", "2px", "length")], _ => effect);
        using var dictionary = ui.CreatePropertyDictionary();
        Assert.True(dictionary.TryParseDeclaration("font-effect", "release-test(2px)"));
        Assert.Same(error, Assert.Throws<InvalidOperationException>(dictionary.Dispose));
        Assert.Throws<ObjectDisposedException>(() => dictionary.PropertyCount);
        dictionary.Dispose();
        Assert.Equal(1, effect.Releases);
        using var next = ui.CreatePropertyDictionary();
        Assert.True(next.IsEmpty);
    }

    [Fact]
    public void InlineReplacementRemainsAppliedWhenTheDisplacedEffectReleaseThrows()
    {
        using var ui = RmlUi.Create();
        var error = new InvalidOperationException("effect release");
        var effect = new Effect(false, () => throw error);
        ui.RegisterFontEffectInstancer("replace-release", [new("amount", "2px", "length")], _ => effect);
        using var context = ui.CreateContext("replace-release", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#box { display:block; }</style></head><body><div id="box"/></body></rml>
            """).Show();
        var element = document["box"];
        using (var original = ui.CreatePropertyDictionary())
        {
            Assert.True(original.TryParseDeclaration("font-effect", "replace-release(2px)"));
            element.SetStyles(original);
        }
        // The inline declaration is the only owner before layout computes the font effect.
        Assert.Equal(0, effect.Releases);
        using var replacement = ui.CreatePropertyDictionary();
        Assert.True(replacement.TryParseDeclaration(RmlPropertyId.Width, "41px"));

        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => element.ReplaceInlineStyles(replacement)));
        Assert.Equal(1, effect.Releases);
        Assert.Null(element.GetLocalStyleProperty(RmlPropertyId.FontEffect));
        context.Update();
        Assert.Equal(41f, element.Bounds.Width);
    }

    [Fact]
    public void ReloadPreservesOldContentsOnParseCallbackFailureAndDefersTheirRelease()
    {
        using var ui = RmlUi.Create();
        var releaseError = new InvalidOperationException("effect release");
        var loadError = new InvalidOperationException("effect load");
        var effect = new Effect(false, () => throw releaseError);
        ui.RegisterFontEffectInstancer("reload-effect", [new("amount", "2px", "length")], properties =>
            properties["amount"].NumericValue.Number == 2 ? effect : throw loadError);
        using var context = ui.CreateContext("sheet-effect-reload", 100, 100);
        using var container = ui.LoadStyleSheetFromMemory("body { font-effect: reload-effect(2px); width:20px; }");
        Assert.True(container.UpdateCompiledStyleSheet(context));

        Assert.Same(loadError, Assert.Throws<InvalidOperationException>(
            () => container.ReloadFromMemory("body { font-effect: reload-effect(3px); width:45px; }")));
        Assert.False(container.UpdateCompiledStyleSheet(context));
        Assert.Equal(0, effect.Releases);

        using var previous = container.ReloadFromMemory("body { width:60px; }");
        Assert.NotNull(previous.GetCompiledStyleSheet());
        Assert.Equal(0, effect.Releases);
        Assert.Same(releaseError, Assert.Throws<InvalidOperationException>(previous.Dispose));
        Assert.Throws<ObjectDisposedException>(() => previous.GetCompiledStyleSheet());
        Assert.Equal(1, effect.Releases);
        Assert.True(container.UpdateCompiledStyleSheet(context));
    }

    [Fact]
    public void RegistrationIsAtomicAndSessionScoped()
    {
        using (var ui = RmlUi.Create())
        {
            Assert.Throws<RmlException>(() => ui.RegisterFontEffectInstancer("custom-text", [new("tint", "notacolor", "color")], _ => null));
            Assert.Null(ui.GetFontEffectSpecification("custom-text"));
            Assert.Throws<RmlException>(() => ui.ReplaceFontEffectInstancer("custom-text", _ => null));
            ui.RegisterFontEffectInstancer("custom-text", [new("tint", "red", "color")], _ => new Effect(false));
            var spec = Assert.IsType<RmlEffectSpecification>(ui.GetFontEffectSpecification("custom-text"));
            Assert.Equal(new RmlColor(255, 0, 0), spec.GetDefaultValue("tint")!.Value);
            Assert.True(spec.TryParsePropertyDeclaration("font-effect", "blue", out var parsed));
            Assert.Equal(new RmlColor(0, 0, 255), parsed[spec.GetPropertyId("tint")!.Value].Value);
            Assert.Throws<RmlException>(() => ui.RegisterFontEffectInstancer("custom-text", [new("tint", "red", "color")], _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterFontEffectInstancer("shadow", [new("tint", "red", "color")], _ => null));
            Assert.Throws<RmlException>(() => ui.ReplaceFontEffectInstancer("shadow", _ => null));
            Assert.Throws<ArgumentNullException>(() => ui.ReplaceFontEffectInstancer("custom-text", null!));
            Assert.Same(ui, ui.ReplaceFontEffectInstancer("custom-text", _ => null));
        }
        using var next = RmlUi.Create();
        Assert.Null(next.GetFontEffectSpecification("custom-text"));
        Assert.Throws<RmlException>(() => next.ReplaceFontEffectInstancer("custom-text", _ => null));
    }

    [Fact]
    public void ReplacingFactorySeparatesFreeTypeAtlasesAcrossGenerationsAndKeepsParsedEffects()
    {
        const string markup = """
            <rml><head><style>
            body { font-family: demo; font-size: 20px; font-effect: custom-text(3px), outline(1px #0f0); }
            </style></head><body><div>Glyph</div></body></rml>
            """;
        var renderer = new FontRenderer();
        var red = new RmlColor(255, 0, 0);
        var green = new RmlColor(0, 255, 0);
        var effects = new List<Effect>();
        Effect Create(IReadOnlyDictionary<string, RmlStyleProperty> values, byte pixel)
        {
            Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), values["x"].NumericValue);
            Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), values["y"].NumericValue);
            var effect = new Effect(true, pixel: pixel);
            effects.Add(effect);
            return effect;
        }

        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "demo");
            ui.RegisterFontEffectInstancer("custom-text", [new("x", "1px", "length"), new("y", "2px", "length")],
                values => Create(values, 73), RmlShorthandType.Replicate);
            using var context = ui.CreateContext("replace-fontfx", 120, 80);
            using var original = context.LoadDocumentFromMemory(markup, "original.rml").Show();
            context.Update().Render();
            var first = Assert.Single(renderer.Draws, d => d.Color == red).Texture;
            var outline = Assert.Single(renderer.Draws, d => d.Color == green).Texture;
            Assert.Contains((byte)73, renderer.Atlas[first]);

            Assert.Same(ui, ui.ReplaceFontEffectInstancer("custom-text", values => Create(values, 149)));
            renderer.Draws.Clear();
            context.Update().Render();
            Assert.Single(effects);
            Assert.Equal(first, Assert.Single(renderer.Draws, d => d.Color == red).Texture);

            using var replacement = context.LoadDocumentFromMemory(markup, "replacement.rml").Show();
            renderer.Draws.Clear();
            context.Update().Render();
            var second = Assert.Single(renderer.Draws, d => d.Color == red && d.Texture != first).Texture;
            Assert.Contains((byte)149, renderer.Atlas[second]);
            Assert.True(effects[1].Generates > 0);

            using var equivalent = context.LoadDocumentFromMemory(markup, "equivalent.rml").Show();
            renderer.Draws.Clear();
            context.Update().Render();
            Assert.Equal(3, effects.Count);
            Assert.Equal(0, effects[2].Metrics);
            Assert.Equal(0, effects[2].Generates);
            Assert.Single(renderer.Draws, d => d.Color == red && d.Texture == first);
            Assert.Equal(2, renderer.Draws.Count(d => d.Color == red && d.Texture == second));
            Assert.Equal(3, renderer.Draws.Count(d => d.Color == green && d.Texture == outline));

            ui.ReplaceFontEffectInstancer("custom-text", values => Create(values, 211));
            using var next = context.LoadDocumentFromMemory(markup, "next.rml").Show();
            renderer.Draws.Clear();
            context.Update().Render();
            var third = Assert.Single(renderer.Draws, d => d.Color == red && d.Texture != first && d.Texture != second).Texture;
            Assert.Contains((byte)211, renderer.Atlas[third]);
            Assert.Equal(4, effects.Count);
            Assert.All(effects, effect => Assert.Equal(0, effect.Releases));
            Assert.Empty(renderer.Released);
        }
        Assert.All(effects, effect => Assert.Equal(1, effect.Releases));
        Assert.Equal(renderer.Atlas.Keys.Order(), renderer.Released.Order());
    }

    [Theory]
    [InlineData(RmlEffectLayer.Back)]
    [InlineData(RmlEffectLayer.Front)]
    public void NativeFreeTypeDrawsCustomFontEffectInItsLayerWithPremultipliedColor(RmlEffectLayer layer)
    {
        var renderer = new FontRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "demo");
        ui.RegisterFontEffectInstancer("tint-effect", [new("tint", "white", "color")], properties =>
        {
            var tint = Assert.IsType<RmlColor>(properties["tint"].Value);
            Assert.Equal(new RmlColor(128, 64, 32, 128), tint);
            return new Effect(false, color: tint, layer: layer);
        });
        using var context = ui.CreateContext("font-effect-layers", 120, 80);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-size: 20px; color: white; opacity: 0.5; font-effect: tint-effect(#80402080); }
            </style></head><body><div id="glyph">A</div></body></rml>
            """).Show();
        context.Update().Render();

        Assert.Equal("tint-effect(#80402080)", doc["glyph"].GetStyleProperty("font-effect")!.Text);
        var baseColor = new RmlColor(127, 127, 127, 127);
        var effectColor = new RmlColor(32, 16, 8, 64);
        RmlColor[] expected = layer == RmlEffectLayer.Back ? [effectColor, baseColor] : [baseColor, effectColor];
        Assert.Equal(expected, renderer.Draws.Select(draw => draw.Color));
        Assert.Equal(renderer.Draws[0].Texture, renderer.Draws[1].Texture);
        Assert.True(renderer.Atlas.ContainsKey(renderer.Draws[0].Texture));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeFreeTypeUsesCustomMetricsAtlasAndReleasesResources(bool unique)
    {
        var renderer = new FontRenderer();
        var effects = new List<Effect>();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "demo");
            ui.RegisterFontEffectInstancer("custom-text", [new("amount", "2px", "length")], properties =>
            {
                Assert.Equal(new RmlNumericValue(2, RmlUnit.Px), properties["amount"].NumericValue);
                var effect = new Effect(unique);
                effects.Add(effect);
                return effect;
            });
            using var context = ui.CreateContext("fontfx", 120, 80);
            using var doc = context.LoadDocumentFromMemory("""
                <rml><head><style>body{font-family:demo;font-size:20px;color:white;font-effect:custom-text(2px);}</style></head>
                <body><div>Glyph</div></body></rml>
                """).Show();
            context.Update().Render();
            Assert.NotEmpty(effects);
            Assert.Contains(effects, effect => effect.Metrics > 0);
            var red = Assert.Single(renderer.Draws, d => d.Color == new RmlColor(255, 0, 0));
            var white = Assert.Single(renderer.Draws, d => d.Color == new RmlColor(255, 255, 255));
            if (unique)
            {
                Assert.Contains(effects, effect => effect.Generates > 0);
                Assert.NotEqual(white.Texture, red.Texture);
                Assert.Contains((byte)173, renderer.Atlas[red.Texture]);
            }
            else
            {
                Assert.All(effects, effect => Assert.Equal(0, effect.Generates));
                Assert.Equal(white.Texture, red.Texture);
                Assert.Equal(white.Origin.X + 2, red.Origin.X);
            }
        }
        Assert.All(effects, effect => Assert.Equal(1, effect.Releases));
        Assert.Equal(renderer.Atlas.Keys.Order(), renderer.Released.Order());
    }

    private sealed class FontRenderer : IRmlRenderer
    {
        private nuint _next = 100;
        public Dictionary<nuint, byte[]> Atlas { get; } = [];
        public List<nuint> Released { get; } = [];
        public List<(RmlColor Color, nuint Texture, Vector2 Origin)> Draws { get; } = [];
        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Assert.Equal(width * height * 4, pixels.Length);
            Atlas.Add(++_next, pixels.ToArray());
            return _next;
        }
        public void ReleaseTexture(nuint texture) => Released.Add(texture);
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (texture != 0 && !vertices.IsEmpty) Draws.Add((vertices[0].Color, texture, vertices[0].Position + translation));
        }
    }
}
