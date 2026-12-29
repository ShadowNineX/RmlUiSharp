using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ReplacementFontEffectTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeShadowAndOutlineUseDistinctListsEvenWithOneManagedHandle(bool useAtlasStride)
    {
        var renderer = new AtlasRenderer();
        var font = new GlyphEffectFont(useAtlasStride);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(font).Build();
        using var context = ui.CreateContext("font-native-effects", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-size: 16px; }
            div { display: block; }
            #shadow { font-effect: shadow(2px 3px #f00); }
            #outline { font-effect: outline(1px #0f0); }
            </style></head><body><div id="shadow">Shadow</div><div id="outline">Outline</div></body></rml>
            """).Show();

        context.Update().Render();

        Assert.Collection(font.Samples,
            shadow =>
            {
                Assert.Equal("Shadow", shadow.Text);
                Assert.Equal((nuint)51, shadow.ManagedId);
                Assert.Equal(new RmlColor(255, 0, 0), shadow.Effect.Color);
                Assert.False(shadow.Effect.HasUniqueTexture);
                Assert.Equal(new RmlGlyphEffectPlacement(new(5, 1, 3, 3), true), shadow.Placement);
                Assert.Empty(shadow.Pixels);
            },
            outline =>
            {
                Assert.Equal("Outline", outline.Text);
                Assert.Equal((nuint)51, outline.ManagedId);
                Assert.Equal(new RmlColor(0, 255, 0), outline.Effect.Color);
                Assert.True(outline.Effect.HasUniqueTexture);
                Assert.Equal(new RmlGlyphEffectPlacement(new(2, -3, 5, 5), false), outline.Placement);
                Assert.Equal([255, 255, 255, 255], Pixel(outline.Pixels, 5, 2, 1));
                Assert.Equal([0, 0, 0, 0], Pixel(outline.Pixels, 5, 0, 0));
            });
        Assert.Equal([(3, 3), (5, 5)], renderer.Uploads.Select(upload => (upload.Width, upload.Height)));
        Assert.Equal([new RmlColor(255, 0, 0), new(255, 255, 255), new(0, 255, 0), new(255, 255, 255)],
            renderer.Draws.Select(draw => draw.Color));
        Assert.Equal(renderer.Draws[0].Texture, renderer.Draws[1].Texture);
        Assert.NotEqual(renderer.Draws[2].Texture, renderer.Draws[3].Texture);

        font.Samples.Clear();
        ui.ReleaseFontResources();
        context.Render();
        Assert.Equal(["Shadow", "Outline"], font.Samples.Select(sample => sample.Text));
        Assert.Equal(4, renderer.Uploads.Count);
        Assert.Equal(new nuint[] { 1, 2 }, renderer.Released.Order());
    }

    [Fact]
    public void EmptyPreparedListsKeepTheEngineHandleWhileTextDecoratorsUseZero()
    {
        var font = new GlyphEffectFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(new AtlasRenderer()).WithFontEngine(font).Build();
        using var context = ui.CreateContext("font-empty-effects", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-size: 16px; }
            #label { display: block; width: 100px; height: 24px; decorator: text("Decorated"); }
            </style></head><body><div>Plain</div><div id="label"/></body></rml>
            """).Show();

        context.Update().Render();

        Assert.Contains(("Plain", (nuint)51, 0), font.Runs);
        Assert.Contains(("Decorated", (nuint)0, 0), font.Runs);
        Assert.Empty(font.Samples);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedPreparationRetriesOnlyThatTextAndAcceptsAnIntentionalZero(bool decline)
    {
        var renderer = new AtlasRenderer();
        var font = new GlyphEffectFont { TrackPreparation = true, FailPreparation = true, DeclineEffects = decline };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(font).Build();
        using var context = ui.CreateContext("font-prepare-retry", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-size: 16px; }
            #retry { white-space: pre; font-effect: outline(1px #f00); }
            </style></head><body><div id="retry"/><div>Sibling</div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal(("Sibling", (nuint)51, 0), Assert.Single(font.Runs));
        renderer.Draws.Clear();

        doc["retry"].SetInnerRml("Retry\nAgain");
        Assert.Same(font.PreparationError, Assert.Throws<InvalidOperationException>(() => context.Update()));
        Assert.Equal(1, font.RetryPrepareCalls);
        Assert.Same(font.PreparationError, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Equal(2, font.RetryPrepareCalls);
        Assert.Single(renderer.Draws);
        Assert.All(font.Runs, run => Assert.Equal(("Sibling", (nuint)51, 0), run));

        font.FailPreparation = false;
        context.Render().Render();
        Assert.Equal(3, font.RetryPrepareCalls);
        var handle = decline ? 0 : nuint.MaxValue;
        var effectCount = decline ? 0 : 1;
        Assert.Equal([("Retry\n", handle, effectCount), ("Again", handle, effectCount)],
            font.Runs.Where(run => run.Text != "Sibling"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RegisteredGlyphEffectRollsBackAfterNestedCallbackFailureAndRetries(bool useAtlasStride)
    {
        var renderer = new AtlasRenderer();
        var font = new GlyphEffectFont(useAtlasStride);
        var effect = new CheckedEffect();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(font).Build();
        ui.RegisterFontEffectInstancer("checked-effect", [new("size", "1px", "length")], _ => effect);
        using var context = ui.CreateContext("font-nested-effects", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-size: 16px; font-effect: checked-effect(1px); }
            </style></head><body><div>Retry</div></body></rml>
            """).Show();

        context.Update();
        Assert.Same(effect.Failure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Empty(renderer.Draws);
        Assert.Empty(renderer.Uploads);

        effect.Fail = false;
        context.Render();
        Assert.Equal(new RmlGlyphEffectMetrics(0, 0, 3, 3), effect.OriginalMetrics);
        Assert.Equal(new RmlGlyphEffectPlacement(new(1, -1, 5, 4), false), font.Samples[^1].Placement);
        Assert.True(font.Samples[^1].Effect.HasUniqueTexture);
        Assert.Equal([255, 255, 255, 255], Pixel(font.Samples[^1].Pixels, 5, 2, 0));
        Assert.Equal([0, 0, 0, 0], Pixel(font.Samples[^1].Pixels, 5, 2, 1));
        Assert.Equal([new RmlColor(0, 0, 255), new(255, 255, 255)], renderer.Draws.Select(draw => draw.Color));
        Assert.Equal([(5, 4), (3, 3)], renderer.Uploads.Select(upload => (upload.Width, upload.Height)));
    }

    [Theory]
    [InlineData(0, "destinationStride")]
    [InlineData(int.MaxValue, "destination")]
    public void AtlasStrideAndExtentAreCheckedBeforeRasterization(int stride, string parameter)
    {
        var renderer = new AtlasRenderer();
        var font = new GlyphEffectFont(useAtlasStride: true, strideOverride: stride);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(font).Build();
        using var context = ui.CreateContext("font-atlas-stride", 300, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-size: 16px; font-effect: outline(1px #fff); }
            </style></head><body><div>Glyph</div></body></rml>
            """).Show();

        context.Update();
        Assert.Equal(parameter, Assert.ThrowsAny<ArgumentException>(() => context.Render()).ParamName);
        Assert.Empty(renderer.Draws);
        Assert.Empty(renderer.Uploads);
    }

    [Fact]
    public void CallerGlyphBitmapsValidateDimensionsAndPackedLength()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlGlyphBitmap([], -1, 0, RmlGlyphBitmapFormat.A8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlGlyphBitmap([], 0, 4097, RmlGlyphBitmapFormat.A8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlGlyphBitmap([], 0, 0, RmlGlyphBitmapFormat.A8, bearingY: int.MinValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlGlyphBitmap([], 0, 0, (RmlGlyphBitmapFormat)100));
        Assert.Throws<ArgumentException>(() => new RmlGlyphBitmap([255], 1, 1, RmlGlyphBitmapFormat.Rgba8));
    }

    private static byte[] Pixel(byte[] pixels, int width, int x, int y) => pixels.AsSpan((y * width + x) * 4, 4).ToArray();

    private sealed class CheckedEffect : IRmlCustomFontEffect
    {
        public readonly InvalidOperationException Failure = new("effect generation failed");
        public bool Fail { get; set; } = true;
        public RmlGlyphEffectMetrics OriginalMetrics { get; private set; }
        public RmlColor Color => new(0, 0, 255);
        public bool HasUniqueTexture => true;

        public RmlGlyphEffectMetrics? GetGlyphMetrics(RmlGlyphBitmap glyph, RmlGlyphEffectMetrics original)
        {
            Assert.Equal((3, 2, 8), (glyph.BearingX, glyph.BearingY, glyph.Advance));
            Assert.Equal((byte)255, glyph.GetAlpha(1, 1));
            OriginalMetrics = original;
            return new(-2, 1, 5, 4);
        }

        public void GenerateGlyphTexture(RmlGlyphBitmap glyph, RmlGlyphEffectTexture texture)
        {
            Assert.Equal((5, 4), (texture.Width, texture.Height));
            Assert.Equal(20, texture.GetRow(0).Length);
            texture.GetRow(0).Slice(8, 4).Fill(glyph.GetAlpha(1, 1));
            if (Fail) throw Failure;
        }
    }

    private readonly record struct EffectSample(string Text, nuint ManagedId, RmlFontEffect Effect, RmlGlyphEffectPlacement Placement, byte[] Pixels);

    private sealed class GlyphEffectFont(bool useAtlasStride = false, int? strideOverride = null) : IRmlFontEngine
    {
        private readonly RmlGlyphAtlas _baseAtlas = new(3, 3, [
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 255, 255, 255, 255, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0
        ]);

        public List<EffectSample> Samples { get; } = [];
        public List<(string Text, nuint ManagedId, int EffectCount)> Runs { get; } = [];
        public readonly InvalidOperationException PreparationError = new("effect preparation failed");
        public bool TrackPreparation { get; init; }
        public bool FailPreparation { get; set; }
        public bool DeclineEffects { get; init; }
        public int RetryPrepareCalls { get; private set; }
        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) => family == "demo" ? 4u : 0u;
        public RmlFontMetrics GetMetrics(nuint face) => new(16, 12, 4, 16, 8, 2, 1);
        public nuint PrepareEffects(nuint face, ReadOnlySpan<RmlFontEffect> effects)
        {
            if (!TrackPreparation || effects.IsEmpty || effects[0].Color != new RmlColor(255, 0, 0))
                return 51;
            RetryPrepareCalls++;
            if (FailPreparation)
                throw PreparationError;
            return DeclineEffects ? 0 : nuint.MaxValue;
        }
        public int MeasureText(in RmlTextRun run, int previousCharacter) => run.Text.Length * 8;

        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes)
        {
            Runs.Add((run.Text, style.Effects, meshes.FontEffects.Length));
            var glyph = new RmlGlyphBitmap([0, 0, 0, 0, 255, 0, 0, 0, 0], 3, 3, RmlGlyphBitmapFormat.A8, 3, 2, 8);
            for (int i = 0; i < meshes.FontEffects.Length; i++)
            {
                var effect = meshes.FontEffects[i];
                if (meshes.MeasureGlyphEffect(i, glyph) is not { } placement) continue;
                byte[] pixels = [];
                var atlas = _baseAtlas;
                if (!placement.UsesBaseTexture)
                {
                    int rowBytes = placement.Bounds.Width * 4;
                    int height = placement.Bounds.Height;
                    int stride = useAtlasStride ? rowBytes + 8 : rowBytes;
                    int count = (height - 1) * stride + rowBytes;
                    var storage = new byte[count + 2];
                    Array.Fill(storage, (byte)71);
                    if (useAtlasStride)
                        meshes.GenerateGlyphEffectTexture(i, glyph, placement, storage.AsSpan(1), strideOverride ?? stride);
                    else
                        meshes.GenerateGlyphEffectTexture(i, glyph, placement, storage.AsSpan(1, count));
                    Assert.Equal((byte)71, storage[0]);
                    Assert.Equal((byte)71, storage[^1]);
                    pixels = new byte[rowBytes * height];
                    for (int row = 0; row < height; row++)
                    {
                        storage.AsSpan(1 + row * stride, rowBytes).CopyTo(pixels.AsSpan(row * rowBytes));
                        if (row < height - 1)
                            Assert.All(storage.AsSpan(1 + row * stride + rowBytes, stride - rowBytes).ToArray(),
                                value => Assert.Equal((byte)71, value));
                    }
                    atlas = new(placement.Bounds.Width, height, pixels);
                }

                Samples.Add(new(run.Text, style.Effects, effect, placement, pixels));
                var alpha = (byte)(effect.Color.Alpha * style.Opacity);
                var color = new RmlColor((byte)(effect.Color.Red * alpha / 255), (byte)(effect.Color.Green * alpha / 255),
                    (byte)(effect.Color.Blue * alpha / 255), alpha);
                DrawQuad(meshes, atlas, style.Baseline, placement.Bounds, color);
            }
            DrawQuad(meshes, _baseAtlas, style.Baseline, new(3, -2, 3, 3), style.Color);
            return run.Text.Length * 8;
        }

        private static void DrawQuad(RmlMeshWriter meshes, RmlGlyphAtlas atlas, Vector2 baseline, RmlGlyphEffectMetrics bounds, RmlColor color)
        {
            var origin = baseline + new Vector2(bounds.OriginX, bounds.OriginY);
            meshes.AddWithAtlas([
                new(origin, color, new(0, 0)), new(origin + new Vector2(bounds.Width, 0), color, new(1, 0)),
                new(origin + new Vector2(bounds.Width, bounds.Height), color, new(1, 1)),
                new(origin + new Vector2(0, bounds.Height), color, new(0, 1))
            ], [0, 1, 2, 0, 2, 3], atlas);
        }
    }

    private sealed class AtlasRenderer : IRmlRenderer
    {
        public List<(int Width, int Height)> Uploads { get; } = [];
        public List<(nuint Texture, RmlColor Color)> Draws { get; } = [];
        public List<nuint> Released { get; } = [];

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Uploads.Add((width, height));
            return (nuint)Uploads.Count;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
            Draws.Add((texture, vertices[0].Color));

        public void ReleaseTexture(nuint texture) => Released.Add(texture);
    }
}
