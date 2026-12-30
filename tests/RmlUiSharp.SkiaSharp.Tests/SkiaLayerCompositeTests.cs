using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaLayerCompositeTests
{
    [Fact]
    public void CompositesBaseAndGrandparentPixelsAndKeepsDrawingIntoTheCurrentLayer()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var renderer = SkiaRenderer.FromBitmap(bitmap);
        renderer.Canvas.Clear(SKColors.Blue);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 16, 16);
        using var opacity = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("opacity",
            new Dictionary<string, object?> { ["value"] = .5f }));
        var root = RmlElementLayerTarget.Base;
        var current = RmlElementLayerTarget.Current;
        var grandparent = RmlElementLayerTarget.AtDepth(2);
        ui.RegisterElementInstancer("composite-pixel", _ => new Behavior(draw =>
            Assert.True(draw.TryDrawLayer(outer =>
            {
                DrawQuad(outer, 0, 16, new(0, 255, 0));
                Assert.True(outer.TryDrawOffscreenLayer(middle =>
                    Assert.True(middle.TryDrawOffscreenLayer(inner =>
                    {
                        inner.IntersectScissor(new(2, 2, 8, 8));
                        Assert.True(inner.TryCompositeLayers(root, current, blendMode: RmlBlendMode.Replace));
                        DrawQuad(inner, 2, 4, new(255, 0, 0));
                        Assert.True(inner.TryCompositeLayers(current, grandparent, [opacity]));
                        DrawQuad(inner, 0, 16, new(255, 255, 255));
                    }))));
            }))));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        var red = bitmap.GetPixel(3, 5);
        Assert.InRange(red.Red, (byte)126, (byte)129);
        Assert.InRange(red.Green, (byte)126, (byte)129);
        Assert.Equal(0, red.Blue);
        var blue = bitmap.GetPixel(8, 5);
        Assert.Equal(0, blue.Red);
        Assert.InRange(blue.Green, (byte)126, (byte)129);
        Assert.InRange(blue.Blue, (byte)126, (byte)129);
        Assert.Equal(SKColors.Lime, bitmap.GetPixel(12, 5));
    }

    [Fact]
    public void BaseSelfCompositeBlendsOverItsOwnSnapshot()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var renderer = SkiaRenderer.FromBitmap(bitmap);
        renderer.Canvas.Clear(SKColors.Transparent);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 16, 16);
        ui.RegisterElementInstancer("composite-pixel", _ => new Behavior(draw =>
        {
            DrawQuad(draw, 0, 16, new(128, 0, 0, 128));
            draw.IntersectScissor(new(2, 2, 4, 4));
            var root = RmlElementLayerTarget.Base;
            Assert.True(draw.TryCompositeLayers(root, root));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        Assert.InRange(bitmap.GetPixel(3, 3).Alpha, (byte)191, (byte)193);
        Assert.Equal(128, bitmap.GetPixel(8, 8).Alpha);
    }

    private const string Markup = """
        <rml><body style="margin:0"><composite-pixel style="display:block;width:16px;height:16px;clip:none"/></body></rml>
        """;

    private static void DrawQuad(RmlElementRenderContext draw, float x, float width, RmlColor color) =>
        draw.Draw([new(new(x, 0), color), new(new(x + width, 0), color), new(new(x + width, 16), color),
            new(new(x, 16), color)], [0, 1, 2, 0, 2, 3]);

    private sealed class Behavior(RmlElementLayerDraw draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }
}
