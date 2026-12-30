using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ManualTextDrawingTests
{
    private const string Markup = """
        <rml><head><style>
            body { margin: 0; }
            manual-label { position: absolute; left: 13px; top: 17px; width: 130px; height: 75px;
                font-effect: outline(1px #0f0); }
        </style></head><body><manual-label/></body></rml>
        """;

    [Fact]
    public void FreeTypeDrawsFallbackAndOutlineOnFirstUseAndAfterFontRelease()
    {
        var renderer = new TextRenderer(100);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "deck");
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "NotoEmoji-Regular.ttf"), "emoji", fallback: true);
        var color = new RmlColor(255, 255, 255);
        int fallbackAdvance = 0;
        ui.RegisterElementInstancer("manual-label", _ => new Label(draw =>
        {
            Assert.False(draw.TryDrawText("A", "missing", 24, new(3, 32), color, out var missing));
            Assert.Equal(0, missing);
            Assert.True(draw.TryDrawText("", "DECK", 24, default, color, out var empty));
            Assert.Equal(0, empty);
            Assert.True(draw.TryDrawText("🚀", "DECK", 24, new(3, 32), color, out fallbackAdvance,
                useElementFontEffects: false));
            Assert.True(draw.TryDrawText("A", "deck", 24, new(46, 32), color, out var advance, opacity: 0.5f));
            Assert.True(advance > 0);
        }));
        using var context = ui.CreateContext("manual-fallback", 160, 100);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        Assert.True(ui.TryMeasureText("🚀", "emoji", 24, out var emoji));
        Assert.Equal(emoji.Advance, fallbackAdvance);
        var fallback = Assert.Single(renderer.Draws, draw => draw.Color == color);
        var outline = Assert.Single(renderer.Draws, draw => draw.Color == new RmlColor(0, 127, 0, 127));
        var glyph = Assert.Single(renderer.Draws, draw => draw.Color == new RmlColor(127, 127, 127, 127));
        Assert.Equal(new Vector2(13, 17), fallback.Translation);
        Assert.NotEmpty(fallback.Vertices);
        Assert.True(fallback.Vertices[0].Position.X < outline.Vertices[0].Position.X);
        Assert.NotEqual(glyph.Texture, outline.Texture);
        Assert.Contains(renderer.Uploads[fallback.Texture], value => value != 0);
        Assert.Contains(renderer.Uploads[outline.Texture], value => value != 0);
        var textures = renderer.LiveTextures.ToArray();

        ui.ReleaseFontResources();
        Assert.Empty(renderer.LiveTextures);
        renderer.Draws.Clear();
        context.Update().Render();
        Assert.Equal(emoji.Advance, fallbackAdvance);
        Assert.Equal(3, renderer.Draws.Count);
        Assert.All(renderer.Draws, draw => Assert.DoesNotContain(draw.Texture, textures));
    }

    [Fact]
    public void LateFallbackRefreshesExistingTextAndKeepsRendererAtlasesIndependent()
    {
        const string text = "🚀";
        const int size = 48;
        const string markup = """
            <rml><head><style>body { font-family: deck; font-size: 48px; }</style></head>
            <body><div id="run">🚀</div></body></rml>
            """;
        var firstRenderer = new TextRenderer(100);
        var secondRenderer = new TextRenderer(200);
        using (var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).Build())
        {
            ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "deck");
            Assert.True(ui.TryMeasureText("\uFFFD", "deck", size, out var replacement));
            using var first = ui.CreateContext("native-fallback-first", 160, 100);
            using var second = ui.CreateContext("native-fallback-second", 160, 100, secondRenderer);
            using var firstDocument = first.LoadDocumentFromMemory(markup).Show();
            using var secondDocument = second.LoadDocumentFromMemory(markup).Show();
            var firstNode = firstDocument["run"].GetChild(0)!;
            var secondNode = secondDocument["run"].GetChild(0)!;
            first.Update().Render();
            second.Update().Render();
            var firstReplacement = Assert.Single(firstRenderer.Draws).Texture;
            var secondReplacement = Assert.Single(secondRenderer.Draws).Texture;
            Assert.Equal(replacement.Advance, Assert.Single(firstNode.GetTextLines()).Width);
            Assert.Equal(replacement.Advance, Assert.Single(secondNode.GetTextLines()).Width);

            var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "NotoEmoji-Regular.ttf"));
            ui.LoadFont(bytes.AsSpan(), "emoji", fallback: true);
            Array.Clear(bytes);
            Assert.True(ui.TryMeasureText(text, "emoji", size, out var fallback));
            Assert.NotEqual(replacement.Advance, fallback.Advance);
            ui.ReleaseFontResources();
            Assert.Empty(firstRenderer.LiveTextures);
            Assert.Empty(secondRenderer.LiveTextures);
            firstRenderer.Draws.Clear();
            secondRenderer.Draws.Clear();
            first.Render();
            second.Render();

            Assert.Equal(fallback.Advance, Assert.Single(firstNode.GetTextLines()).Width);
            Assert.Equal(fallback.Advance, Assert.Single(secondNode.GetTextLines()).Width);
            var firstAtlas = Assert.Single(firstRenderer.Draws).Texture;
            var secondAtlas = Assert.Single(secondRenderer.Draws).Texture;
            Assert.NotEqual(firstReplacement, firstAtlas);
            Assert.NotEqual(secondReplacement, secondAtlas);
            Assert.False(firstRenderer.Uploads[firstReplacement].AsSpan().SequenceEqual(firstRenderer.Uploads[firstAtlas]));
            Assert.Equal(firstRenderer.Uploads[firstAtlas], secondRenderer.Uploads[secondAtlas]);

            ui.ReleaseTextures(firstRenderer);
            Assert.Empty(firstRenderer.LiveTextures);
            Assert.Equal(secondAtlas, Assert.Single(secondRenderer.LiveTextures));
            firstRenderer.Draws.Clear();
            secondRenderer.Draws.Clear();
            first.Render();
            second.Render();
            var recreated = Assert.Single(firstRenderer.Draws).Texture;
            Assert.NotEqual(firstAtlas, recreated);
            Assert.Equal(firstRenderer.Uploads[firstAtlas], firstRenderer.Uploads[recreated]);
            Assert.Equal(secondAtlas, Assert.Single(secondRenderer.Draws).Texture);
        }
        Assert.Empty(firstRenderer.LiveTextures);
        Assert.Empty(secondRenderer.LiveTextures);
    }

    [Fact]
    public void FreeTypeBoundsGeneratedAdvanceWithExtremeSpacing()
    {
        var renderer = new TextRenderer(100);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "deck");
        ui.RegisterElementInstancer("manual-label", _ => new Label(draw =>
        {
            Assert.True(draw.TryDrawText("WW", "deck", 24, new(3, 32), new(255, 255, 255), out var wide,
                shaping: new(LetterSpacing: float.MaxValue), useElementFontEffects: false));
            Assert.Equal(int.MaxValue, wide);
            Assert.True(draw.TryDrawText("WW", "deck", 24, new(3, 32), new(255, 255, 255), out var narrow,
                shaping: new(LetterSpacing: -float.MaxValue), useElementFontEffects: false));
            Assert.Equal(0, narrow);
        }));
        using var context = ui.CreateContext("manual-spacing", 160, 100);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal(2, renderer.Draws.Count);
        Assert.All(renderer.Draws.SelectMany(draw => draw.Vertices), vertex => Assert.True(float.IsFinite(vertex.Position.X)));
    }

    [Fact]
    public void CustomFontUsesTheCurrentRendererAndDiscardsFailedGeneration()
    {
        var firstRenderer = new TextRenderer(100);
        var secondRenderer = new TextRenderer(200);
        var engine = new ManualFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).WithFontEngine(engine).Build();
        var shaping = new RmlTextShapingContext("ar-EG", RmlDirection.RightToLeft, RmlKerning.None, -0.75f);
        var color = new RmlColor(200, 80, 40, 128);
        ui.RegisterElementInstancer("manual-label", _ => new Label(draw =>
        {
            var generated = draw.TryDrawText("ب🚀", "Manual", 5000, new(4, 25), color, out var advance,
                RmlFontStyle.Italic, (RmlFontWeight)625, shaping, opacity: 0.5f);
            Assert.Equal(!engine.Fail, generated);
            Assert.Equal(engine.Fail ? 0 : 42, advance);
        }));
        using var first = ui.CreateContext("manual-first", 160, 100);
        using var second = ui.CreateContext("manual-second", 160, 100, secondRenderer);
        using var firstDocument = first.LoadDocumentFromMemory(Markup).Show();
        using var secondDocument = second.LoadDocumentFromMemory(Markup).Show();

        first.Update().Render();
        second.Update().Render();
        Assert.Equal<IRmlRenderBackend?>([firstRenderer, secondRenderer], engine.Renderers);
        Assert.Equal(new RmlTextRun(71, "ب🚀", "ar-EG", RmlDirection.RightToLeft, RmlKerning.None, -0.75f), engine.Run);
        Assert.Equal(new RmlTextStyle(52, new(4, 25), color.ToPremultiplied(0.5f), 0.5f), engine.Style);
        Assert.NotEqual(Assert.Single(firstRenderer.Draws).Texture, Assert.Single(secondRenderer.Draws).Texture);

        ui.ReleaseTextures(firstRenderer);
        Assert.Empty(firstRenderer.LiveTextures);
        Assert.Single(secondRenderer.LiveTextures);
        engine.Fail = true;
        Assert.Same(engine.Error, Assert.Throws<InvalidOperationException>(() => first.Render()));
        Assert.Single(firstRenderer.Draws);
        Assert.Empty(firstRenderer.LiveTextures);
        engine.Fail = false;
        first.Render();
        Assert.Equal(2, firstRenderer.Draws.Count);
        Assert.Single(firstRenderer.LiveTextures);
    }

    private sealed class Label(RmlElementLayerDraw draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class TextRenderer(nuint nextHandle) : IRmlRenderer
    {
        public Dictionary<nuint, byte[]> Uploads { get; } = [];
        public HashSet<nuint> LiveTextures { get; } = [];
        public List<(RmlColor Color, nuint Texture, Vector2 Translation, RmlVertex[] Vertices)> Draws { get; } = [];

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Assert.Equal(width * height * 4, pixels.Length);
            nuint handle = ++nextHandle;
            Uploads.Add(handle, pixels.ToArray());
            Assert.True(LiveTextures.Add(handle));
            return handle;
        }

        public void ReleaseTexture(nuint texture) => Assert.True(LiveTextures.Remove(texture));

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            Assert.Contains(texture, LiveTextures);
            foreach (int index in indices) Assert.InRange(index, 0, vertices.Length - 1);
            Draws.Add((vertices[0].Color, texture, translation, vertices.ToArray()));
        }
    }

    private sealed class ManualFont : IRmlFontEngine
    {
        private readonly RmlGlyphAtlas _atlas = new(1, 1, [255, 255, 255, 255]);
        public List<IRmlRenderBackend?> Renderers { get; } = [];
        public RmlTextRun Run { get; private set; }
        public RmlTextStyle Style { get; private set; }
        public bool Fail { get; set; }
        public InvalidOperationException Error { get; } = new("manual font generation failed");

        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) =>
            family == "manual" && style == RmlFontStyle.Italic && (int)weight == 625 && size == 5000 ? 71u : 0u;

        public nuint PrepareEffects(nuint face, ReadOnlySpan<RmlFontEffect> effects) => effects.IsEmpty ? 0u : 52u;
        public RmlFontMetrics GetMetrics(nuint face) => throw new InvalidOperationException("Drawing does not request metrics.");
        public int MeasureText(in RmlTextRun run, int previousCharacter) => throw new InvalidOperationException("Drawing does not pre-measure custom fonts.");

        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes)
        {
            Run = run;
            Style = style;
            Renderers.Add(meshes.Renderer);
            Assert.Single(meshes.FontEffects.ToArray());
            var baseline = style.Baseline;
            meshes.AddWithAtlas([
                new(baseline, style.Color, default),
                new(baseline + new Vector2(5, 0), style.Color, Vector2.UnitX),
                new(baseline + new Vector2(0, 5), style.Color, Vector2.UnitY)
            ], [0, 1, 2], _atlas);
            if (Fail) throw Error;
            return 42;
        }
    }
}
