using System.Numerics;
using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaEffectsTests
{
    private static readonly int[] Indices = [0, 1, 2, 0, 2, 3];
    private static RmlVertex[] Quad(float x, float y, float width, float height, RmlColor color) =>
    [new(new(x, y), color, new(0, 0)), new(new(x + width, y), color, new(1, 0)),
     new(new(x + width, y + height), color, new(1, 1)), new(new(x, y + height), color, new(0, 1))];
    private static SKColor Pixel(SKSurface surface, int x, int y)
    {
        using var image = surface.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        return bitmap.GetPixel(x, y);
    }

    [Fact]
    public void ClipMaskSetInverseAndIntersectionUseTransformedGeometry()
    {
        using var surface = SKSurface.Create(new SKImageInfo(24, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        var shape = Quad(0, 0, 8, 8, new(255, 255, 255));
        renderer.EnableClipMask(true);
        renderer.SetTransform(Matrix4x4.CreateTranslation(4, 0, 0));
        renderer.RenderToClipMask(RmlClipMaskOperation.Set, shape, Indices, Vector2.Zero);
        renderer.SetTransform(Matrix4x4.Identity);
        renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, Quad(6, 0, 8, 8, new(255, 255, 255)), Indices, Vector2.Zero);
        renderer.Draw(Quad(0, 0, 24, 16, new(255, 0, 0)), Indices, Vector2.Zero, 0);
        Assert.Equal(SKColors.Red, Pixel(surface, 7, 3));
        Assert.Equal((byte)0, Pixel(surface, 5, 3).Alpha);
        Assert.Equal((byte)0, Pixel(surface, 13, 3).Alpha);
        surface.Canvas.Clear(SKColors.Transparent);
        renderer.RenderToClipMask(RmlClipMaskOperation.SetInverse, shape, Indices, Vector2.Zero);
        renderer.Draw(Quad(0, 0, 24, 16, new(0, 255, 0)), Indices, Vector2.Zero, 0);
        Assert.Equal((byte)0, Pixel(surface, 3, 3).Alpha);
        Assert.Equal(SKColors.Lime, Pixel(surface, 12, 3));
        renderer.EnableClipMask(false);
        renderer.Draw(shape, Indices, Vector2.Zero, 0);
        Assert.Equal(SKColors.White, Pixel(surface, 3, 3));
    }

    [Fact]
    public void LayerFiltersMasksAndSavedTexturesCompositeCorrectly()
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters));
        surface.Canvas.Clear(SKColors.Blue);
        var layer = renderer.PushLayer();
        renderer.Draw(Quad(0, 0, 8, 8, new(255, 0, 0)), Indices, Vector2.Zero, 0);
        renderer.SetScissor(new(0, 0, 8, 8));
        var saved = renderer.SaveLayerAsTexture();
        Assert.NotEqual((nuint)0, saved);
        var opacity = renderer.CompileFilter("opacity", new(.5f, 0, default, default));
        Assert.NotEqual((nuint)0, opacity);
        renderer.CompositeLayers(layer, 0, RmlBlendMode.Blend, [opacity]);
        renderer.PopLayer();
        var blended = Pixel(surface, 3, 3);
        Assert.InRange(blended.Red, (byte)126, (byte)129);
        Assert.InRange(blended.Blue, (byte)126, (byte)129);
        Assert.Equal(SKColors.Blue, Pixel(surface, 12, 12));
        renderer.SetScissor(null);
        renderer.Draw(Quad(8, 0, 8, 8, new(255, 255, 255)), Indices, Vector2.Zero, saved);
        Assert.Equal(SKColors.Red, Pixel(surface, 10, 3));
        renderer.ReleaseTexture(saved);
        renderer.ReleaseFilter(opacity);

        var source = renderer.PushLayer();
        renderer.Draw(Quad(0, 8, 16, 8, new(0, 255, 0)), Indices, Vector2.Zero, 0);
        renderer.PushLayer();
        renderer.Draw(Quad(0, 8, 8, 8, new(255, 255, 255)), Indices, Vector2.Zero, 0);
        var mask = renderer.SaveLayerAsMaskImage();
        renderer.PopLayer();
        renderer.CompositeLayers(source, 0, RmlBlendMode.Blend, [mask]);
        renderer.PopLayer();
        Assert.Equal(SKColors.Lime, Pixel(surface, 3, 10));
        Assert.Equal(SKColors.Blue, Pixel(surface, 12, 10));
        renderer.ReleaseFilter(mask);
    }

    [Fact]
    public void CustomElementMaskPixelsFollowAlphaAfterTheContentFilter()
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 16, 16);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("opacity",
            new Dictionary<string, object?> { ["value"] = .5f }));
        ui.RegisterElementInstancer("masked-box", _ => new MaskedBox(filter));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><masked-box style="display:block;width:16px;height:16px;clip:none"/></body></rml>
            """).Show();
        surface.Canvas.Clear(SKColors.Blue);
        context.Update().Render();
        var opaque = Pixel(surface, 2, 4);
        var half = Pixel(surface, 7, 4);
        Assert.InRange(opaque.Red, (byte)126, (byte)129);
        Assert.InRange(opaque.Blue, (byte)126, (byte)129);
        Assert.InRange(half.Red, (byte)62, (byte)66);
        Assert.InRange(half.Blue, (byte)189, (byte)193);
        Assert.Equal((byte)0, opaque.Green);
        Assert.Equal((byte)0, half.Green);
        Assert.Equal(SKColors.Blue, Pixel(surface, 13, 4));
    }

    private sealed class MaskedBox(RmlCompiledFilter filter) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext draw)
        {
            Assert.True(draw.TryDrawMaskedLayer(content =>
                content.Draw(Quad(0, 0, 16, 16, new(255, 0, 0)), Indices), alpha =>
                {
                    alpha.Draw(Quad(0, 0, 5, 16, new(0, 255, 0)), Indices);
                    alpha.Draw(Quad(5, 0, 5, 16, new(0, 128, 0, 128)), Indices);
                }, [filter]));
        }
    }

    [Fact]
    public void CustomBackdropFiltersPreviouslyDrawnPixelsWithinOnlyTheFinalClip()
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 16, 16);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("invert",
            new Dictionary<string, object?> { ["value"] = 1f }));
        ui.RegisterElementInstancer("backdrop-box", _ => new BackdropBox(filter));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><backdrop-box style="display:block;width:16px;height:16px;clip:none"/></body></rml>
            """).Show();
        surface.Canvas.Clear(SKColors.Blue);
        context.Update().Render();
        Assert.Equal(SKColors.Blue, Pixel(surface, 2, 4));
        Assert.Equal(SKColors.Yellow, Pixel(surface, 6, 4));
        Assert.Equal(SKColors.Blue, Pixel(surface, 13, 4));
    }

    [Fact]
    public void InPlaceLayerFilterReplacesPixelsBeforeCapture()
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 16, 16);
        var manager = context.GetRenderManager();
        using var opacity = Assert.IsType<RmlCompiledFilter>(manager.CompileFilter("opacity",
            new Dictionary<string, object?> { ["value"] = .5f }));
        var box = new OffscreenFilterBox(manager, opacity);
        ui.RegisterElementInstancer("filter-box", _ => box);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><filter-box style="display:block;width:16px;height:16px;clip:none"/></body></rml>
            """).Show();
        surface.Canvas.Clear(SKColors.Blue);

        context.Update().Render();

        using var snapshot = Assert.IsType<RmlCallbackTexture>(box.Snapshot);
        Assert.Equal((8, 16), snapshot.GetDimensions());
        Assert.Equal(SKColors.Blue, Pixel(surface, 3, 5));
        var filtered = Pixel(surface, 11, 5);
        Assert.InRange(filtered.Red, (byte)126, (byte)129);
        Assert.Equal((byte)0, filtered.Green);
        Assert.InRange(filtered.Blue, (byte)126, (byte)129);
    }

    private sealed class OffscreenFilterBox(RmlRenderManager manager, RmlCompiledFilter opacity) : IRmlCustomElement
    {
        public RmlCallbackTexture? Snapshot { get; private set; }

        public void OnRender(RmlElementRenderContext draw)
        {
            Assert.False(draw.TryFilterCurrentLayer([opacity]));
            draw.SetScissor(new(0, 0, 8, 16));
            Assert.True(draw.TryDrawOffscreenLayer(partialLayer => Assert.False(partialLayer.TryFilterCurrentLayer([opacity]))));
            draw.SetScissor(null);
            Assert.True(draw.TryDrawOffscreenLayer(layer =>
            {
                layer.Draw(Quad(0, 0, 8, 16, new(255, 0, 0)), Indices);
                Assert.True(layer.TryFilterCurrentLayer([opacity]));
                Assert.Null(layer.State.Scissor);
                layer.SetScissor(new(0, 0, 8, 16));
                Snapshot = layer.TryCaptureLayerTexture(manager);
            }));
            Assert.True(draw.DrawWithTexture(Assert.IsType<RmlCallbackTexture>(Snapshot),
                Quad(8, 0, 8, 16, new(255, 255, 255)), Indices));
        }
    }

    private sealed class BackdropBox(RmlCompiledFilter filter) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext draw)
        {
            draw.SetScissor(new(4, 0, 7, 16));
            Assert.True(draw.TryCompositeBackdrop(new(-1, -1, 18, 18), [filter]));
        }
    }

    [Fact]
    public void RuntimeGradientsUseTextureCoordinatesAndReleaseHandles()
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, Vector2.Zero, Vector2.One, 0, "", Vector2.One,
            [new(0, new(255, 0, 0)), new(1, new(0, 0, 255))]);
        var shader = renderer.CompileShader("linear-gradient", parameters);
        Assert.NotEqual((nuint)0, shader);
        renderer.RenderShader(shader, Quad(0, 0, 16, 8, new(255, 255, 255)), Indices, Vector2.Zero, 0);
        var left = Pixel(surface, 1, 3); var right = Pixel(surface, 14, 3);
        Assert.True(left.Red > 200 && left.Blue < 50, $"{left}");
        Assert.True(right.Blue > 200 && right.Red < 50, $"{right}");
        renderer.RenderShader(shader, Quad(0, 8, 16, 8, new(0, 0, 0)), Indices, Vector2.Zero, 0);
        Assert.Equal(SKColors.Black, Pixel(surface, 1, 11));
        renderer.ReleaseShader(shader);
        Assert.Throws<ArgumentException>(() => renderer.RenderShader(shader, [], [], Vector2.Zero, 0));
        Assert.Equal((nuint)0, renderer.CompileShader("unsupported", parameters));
        Assert.Equal((nuint)0, renderer.CompileFilter("unsupported", default));
    }

    [Fact]
    public void CreationUsesTheNativeClockOnEveryDrawAndValidatesParameters()
    {
        using var surface = SKSurface.Create(new SKImageInfo(32, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        var clock = new ShaderClock();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("animation", 32, 16);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; width: 32px; height: 16px; decorator: shader("creation"); }</style></head>
            <body/></rml>
            """).Show();
        surface.Canvas.Clear(SKColors.Transparent);
        context.Update().Render();
        var initial = Pixel(surface, 9, 3);
        Assert.Equal((byte)255, initial.Alpha);
        Assert.InRange(initial.Red, (byte)1, (byte)254);
        surface.Canvas.Clear(SKColors.Transparent);
        context.Render();
        Assert.Equal(initial, Pixel(surface, 9, 3));
        clock.Seconds = 1.25;
        context.Update().Render();
        Assert.NotEqual(initial, Pixel(surface, 9, 3));

        var parameters = new RmlShaderParameters(false, default, default, default, default, 0, "creation", new(32, 16), []);
        Assert.Equal((nuint)0, renderer.CompileShader("shader", parameters with { Value = "unknown" }));
        Assert.Equal((nuint)0, renderer.CompileShader("shader", parameters with { Dimensions = new(1, 0) }));
        Assert.Equal((nuint)0, renderer.CompileShader("shader", parameters with { Dimensions = new(float.NaN, 1) }));
        var shader = renderer.CompileShader("shader", parameters);
        Assert.NotEqual((nuint)0, shader);
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderShader(shader, [], [], default, 0, double.NaN));
        renderer.ReleaseShader(shader);
        Assert.Throws<ArgumentException>(() => renderer.RenderShader(shader, [], [], default, 0));
    }

    [Fact]
    public void CreationUsesVertexAlphaWithoutTintingTheProceduralColor()
    {
        using var surface = SKSurface.Create(new SKImageInfo(32, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        var parameters = new RmlShaderParameters(false, default, default, default, default, 0, "creation", new(32, 16), []);
        var shader = renderer.CompileShader("shader", parameters);
        Assert.NotEqual((nuint)0, shader);

        SKColor Render(RmlColor color)
        {
            surface.Canvas.Clear(SKColors.Transparent);
            renderer.RenderShader(shader, Quad(0, 0, 32, 16, color), Indices, Vector2.Zero, 0);
            return Pixel(surface, 9, 3);
        }

        var opaque = Render(new(255, 255, 255));
        Assert.InRange(opaque.Red, (byte)1, (byte)254);
        Assert.Equal(opaque, Render(new(0, 0, 0)));

        var translucent = Render(new(128, 128, 128, 128));
        Assert.Equal((byte)128, translucent.Alpha);
        Assert.InRange((int)translucent.Red, opaque.Red - 2, opaque.Red + 2);
        Assert.Equal(translucent, Render(new(0, 0, 0, 128)));
        Assert.Equal((byte)0, Render(new(0, 0, 0, 0)).Alpha);
    }

    private sealed class ShaderClock : IRmlSystemInterface
    {
        public double Seconds { get; set; }
        public double? GetElapsedTime() => Seconds;
    }

    [Fact]
    public void RmlContextRendersGradientRoundedClipAndOpacityFilter()
    {
        using var surface = SKSurface.Create(new SKImageInfo(32, 24, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(surface.Canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("skia-effects", 32, 24);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; }
              #effect { display: block; width: 20px; height: 20px; border-radius: 6px;
                        decorator: linear-gradient(to right, red, blue); filter: opacity(0.5); }
            </style></head><body><div id="effect"></div></body></rml>
            """).Show();
        context.Update().Render();
        var left = Pixel(surface, 3, 10); var right = Pixel(surface, 17, 10);
        Assert.True(left.Red > left.Blue && left.Alpha is >= 120 and <= 135, $"{left}");
        Assert.True(right.Blue > right.Red && right.Alpha is >= 120 and <= 135, $"{right}");
        Assert.Equal((byte)0, Pixel(surface, 0, 0).Alpha);
    }

    [Theory]
    [InlineData("brightness", 0f, 0, 0, 0)]
    [InlineData("contrast", 0f, 128, 128, 128)]
    [InlineData("invert", 1f, 0, 255, 255)]
    [InlineData("grayscale", 1f, 54, 54, 54)]
    [InlineData("sepia", 1f, 100, 89, 69)]
    [InlineData("saturate", 0f, 54, 54, 54)]
    [InlineData("hue-rotate", 0f, 255, 0, 0)]
    public void ColorFiltersMatchExpectedValues(string name, float value, int red, int green, int blue)
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        var layer = renderer.PushLayer();
        renderer.Draw(Quad(0, 0, 8, 8, new(255, 0, 0)), Indices, Vector2.Zero, 0);
        var filter = renderer.CompileFilter(name, new(value, 0, default, default));
        Assert.NotEqual((nuint)0, filter);
        renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [filter]);
        renderer.PopLayer();
        renderer.ReleaseFilter(filter);
        var result = Pixel(surface, 3, 3);
        Assert.InRange((int)result.Red, red - 2, red + 2);
        Assert.InRange((int)result.Green, green - 2, green + 2);
        Assert.InRange((int)result.Blue, blue - 2, blue + 2);
        Assert.Equal(255, result.Alpha);
    }

    [Fact]
    public void BlurAndDropShadowAffectPixelsBeyondGeometry()
    {
        using var surface = SKSurface.Create(new SKImageInfo(24, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        var layer = renderer.PushLayer();
        renderer.Draw(Quad(4, 4, 4, 4, new(255, 0, 0)), Indices, Vector2.Zero, 0);
        var blur = renderer.CompileFilter("blur", new(0, 1, default, default));
        renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [blur]);
        Assert.True(Pixel(surface, 3, 5).Alpha > 0);
        renderer.ReleaseFilter(blur);
        var shadow = renderer.CompileFilter("drop-shadow", new(0, 0, new(0, 0, 255, 255), new(6, 0)));
        renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [shadow]);
        Assert.Equal(SKColors.Blue, Pixel(surface, 11, 5));
        Assert.Equal(SKColors.Red, Pixel(surface, 5, 5));
        renderer.PopLayer();
        renderer.ReleaseFilter(shadow);
    }

    [Fact]
    public void BitmapCanvasCanSupplyBaseSnapshotForBackdropFilters()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Blue);
        using var renderer = new SkiaRenderer(canvas, snapshot: () => SKImage.FromBitmap(bitmap));
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters));
        var layer = renderer.PushLayer();
        var invert = renderer.CompileFilter("invert", new(1, 0, default, default));
        renderer.CompositeLayers(0, layer, RmlBlendMode.Replace, [invert]);
        renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, []);
        renderer.PopLayer();
        renderer.ReleaseFilter(invert);
        Assert.Equal(SKColors.Yellow, bitmap.GetPixel(2, 2));
    }

    [Fact]
    public void BitmapFactoryOwnsCanvasAndSupportsBackdropSnapshot()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        var renderer = SkiaRenderer.FromBitmap(bitmap);
        renderer.Canvas.Clear(SKColors.Blue);
        var layer = renderer.PushLayer();
        var invert = renderer.CompileFilter("invert", new(1, 0, default, default));
        renderer.CompositeLayers(0, layer, RmlBlendMode.Replace, [invert]);
        renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, []);
        renderer.PopLayer();
        renderer.ReleaseFilter(invert);
        Assert.Equal(SKColors.Yellow, bitmap.GetPixel(2, 2));
        var canvas = renderer.Canvas;
        renderer.Dispose();
        Assert.Equal(IntPtr.Zero, canvas.Handle);
        Assert.Equal(SKColors.Yellow, bitmap.GetPixel(2, 2));
        Assert.Throws<ArgumentNullException>(() => SkiaRenderer.FromBitmap(null!));
    }

    [Fact]
    public void RadialConicAndRepeatingGradientsProduceDistinctPixels()
    {
        using var surface = SKSurface.Create(new SKImageInfo(24, 24, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        RmlColorStop[] stops = [new(0, new(255, 0, 0)), new(1, new(0, 0, 255))];
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, new(.5f, .5f), new(.5f, .5f), 0, "", Vector2.One, stops);
        var radial = renderer.CompileShader("radial-gradient", parameters);
        Assert.NotEqual((nuint)0, radial);
        renderer.RenderShader(radial, Quad(0, 0, 16, 16, new(255, 255, 255)), Indices, Vector2.Zero, 0);
        Assert.True(Pixel(surface, 8, 8).Red > Pixel(surface, 8, 8).Blue);
        Assert.True(Pixel(surface, 1, 1).Blue > Pixel(surface, 1, 1).Red);
        renderer.ReleaseShader(radial);
        var conic = renderer.CompileShader("conic-gradient", parameters);
        Assert.NotEqual((nuint)0, conic);
        renderer.RenderShader(conic, Quad(0, 0, 16, 16, new(255, 255, 255)), Indices, Vector2.Zero, 0);
        Assert.NotEqual(Pixel(surface, 3, 8), Pixel(surface, 12, 8));
        renderer.ReleaseShader(conic);
        var repeated = renderer.CompileShader("linear-gradient", parameters with { Repeating = true, P1 = new(.25f, 0) });
        Assert.NotEqual((nuint)0, repeated);
        renderer.RenderShader(repeated, Quad(0, 0, 16, 16, new(255, 255, 255)), Indices, Vector2.Zero, 0);
        var first = Pixel(surface, 1, 8); var next = Pixel(surface, 5, 8);
        Assert.InRange(Math.Abs(first.Red - next.Red), 0, 2);
        Assert.InRange(Math.Abs(first.Blue - next.Blue), 0, 2);
        renderer.ReleaseShader(repeated);
    }

    [Fact]
    public void EffectResourceAndLayerValidationIsDeterministic()
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        var renderer = new SkiaRenderer(surface.Canvas);
        Assert.Throws<InvalidOperationException>(renderer.PopLayer);
        Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, [], [], Vector2.Zero));
        renderer.EnableClipMask(true);
        Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, [], [], Vector2.Zero));
        Assert.Throws<ArgumentException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, [], [0], Vector2.Zero));
        Assert.Equal((nuint)0, renderer.SaveLayerAsTexture());
        Assert.Equal((nuint)0, renderer.CompileFilter("blur", new(0, -1, default, default)));
        var layer = renderer.PushLayer();
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.CompositeLayers(layer, 2, RmlBlendMode.Blend, []));
        Assert.Throws<ArgumentException>(() => renderer.CompositeLayers(layer, 0, RmlBlendMode.Blend, [999]));
        renderer.PopLayer();
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.CompositeLayers(layer, 0, RmlBlendMode.Blend, []));
        renderer.ReleaseFilter(0);
        renderer.ReleaseShader(0);
        renderer.Dispose();
        renderer.Dispose();
        Assert.Throws<ObjectDisposedException>(() => renderer.EnableClipMask(false));
        Assert.Throws<ObjectDisposedException>(() => renderer.PushLayer());
        Assert.Throws<ObjectDisposedException>(() => renderer.CompileFilter("opacity", default));
        Assert.Throws<ObjectDisposedException>(() => renderer.ReleaseFilter(0));
        Assert.Throws<ObjectDisposedException>(() => renderer.ReleaseShader(0));
    }

    [Fact]
    public void GradientInterpolationKeepsPremultipliedColor()
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 8, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkiaRenderer(surface.Canvas);
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, Vector2.Zero, Vector2.One, 0, "", Vector2.One,
            [new(0, new(128, 0, 0, 128)), new(1, new(0, 0, 0, 0))]);
        var shader = renderer.CompileShader("linear-gradient", parameters);
        Assert.NotEqual((nuint)0, shader);
        renderer.RenderShader(shader, Quad(0, 0, 16, 8, new(255, 255, 255)), Indices, Vector2.Zero, 0);
        var middle = Pixel(surface, 7, 3);
        Assert.InRange(middle.Alpha, (byte)60, (byte)70);
        Assert.InRange(middle.Red, (byte)245, (byte)255);
        renderer.ReleaseShader(shader);
    }

    [Fact]
    public void RmlBackdropFilterReadsBaseLayer()
    {
        using var surface = SKSurface.Create(new SKImageInfo(24, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(surface.Canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("skia-backdrop", 24, 16);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; width:24px; height:16px; background-color: red; }
            #back { display:block; width:8px; height:8px; backdrop-filter: invert(100%); }
            </style></head><body><div id="back"></div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal(SKColors.Cyan, Pixel(surface, 3, 3));
        Assert.Equal(SKColors.Red, Pixel(surface, 12, 3));
    }

    [Fact]
    public void FilterChainCanReplaceItsSourceLayer()
    {
        using var surface = SKSurface.Create(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(surface.Canvas);
        var layer = renderer.PushLayer();
        renderer.Draw(Quad(0, 0, 8, 8, new(255, 0, 0)), Indices, Vector2.Zero, 0);
        var opacity = renderer.CompileFilter("opacity", new(.5f, 0, default, default));
        renderer.CompositeLayers(layer, layer, RmlBlendMode.Replace, [opacity, opacity]);
        renderer.CompositeLayers(layer, 0, RmlBlendMode.Blend, []);
        renderer.PopLayer();
        renderer.ReleaseFilter(opacity);
        var result = Pixel(surface, 3, 3);
        Assert.InRange(result.Alpha, (byte)62, (byte)65);
        Assert.InRange(result.Red, (byte)250, (byte)255);
    }
}
