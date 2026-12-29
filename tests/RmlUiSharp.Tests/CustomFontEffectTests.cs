using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CustomFontEffectTests
{
    private sealed class Effect(bool unique, Action? onRelease = null) : IRmlCustomFontEffect
    {
        public RmlColor Color => new(255, 0, 0);
        public RmlEffectLayer Layer => RmlEffectLayer.Back;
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
                row.Fill(173);
            }
        }
        public void OnRelease()
        {
            Releases++;
            onRelease?.Invoke();
        }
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
            ui.RegisterFontEffectInstancer("custom-text", [new("tint", "red", "color")], _ => new Effect(false));
            var spec = Assert.IsType<RmlEffectSpecification>(ui.GetFontEffectSpecification("custom-text"));
            Assert.Equal(new RmlColor(255, 0, 0), spec.GetDefaultValue("tint")!.Value);
            Assert.True(spec.TryParsePropertyDeclaration("font-effect", "blue", out var parsed));
            Assert.Equal(new RmlColor(0, 0, 255), parsed[spec.GetPropertyId("tint")!.Value].Value);
            Assert.Throws<RmlException>(() => ui.RegisterFontEffectInstancer("custom-text", [new("tint", "red", "color")], _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterFontEffectInstancer("shadow", [new("tint", "red", "color")], _ => null));
        }
        using var next = RmlUi.Create();
        Assert.Null(next.GetFontEffectSpecification("custom-text"));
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
