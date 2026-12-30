using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaElementRenderTargetTests
{
    [Fact]
    public void UsesAnEarlierSiblingsRoundedClipAndTransformWithinAnOffscreenClear()
    {
        using var bitmap = new SKBitmap(32, 24, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var renderer = SkiaRenderer.FromBitmap(bitmap);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("paint", 32, 24);
        using var foreignContext = ui.CreateContext("foreign", 32, 24);
        using var foreignDocument = foreignContext.LoadDocumentFromMemory(
            """<rml><body><div id="foreign" style="width:8px;height:8px;transform:translate(1px,1px)"/></body></rml>""").Show();
        var foreign = foreignDocument["foreign"];
        foreignContext.Update().Render();

        RmlElement target = null!, removed = null!;
        int earlyDraws = 0, laterDraws = 0;
        ui.RegisterElementInstancer("early-draw", _ => new Behavior(draw =>
        {
            earlyDraws++;
            var before = draw.State;
            Assert.False(draw.TryApplyElementClipping(target, forceClipSelf: true));
            Assert.False(draw.TryApplyElementTransform(target));
            Assert.Equal(before, draw.State);
        }));
        ui.RegisterElementInstancer("later-draw", _ => new Behavior(draw =>
        {
            laterDraws++;
            var inherited = draw.State;
            Assert.False(draw.TryApplyElementClipping(foreign, forceClipSelf: true));
            Assert.False(draw.TryApplyElementTransform(foreign));
            Assert.False(draw.TryApplyElementClipping(removed, forceClipSelf: true));
            Assert.False(draw.TryApplyElementTransform(removed));
            Assert.Equal(inherited, draw.State);

            draw.WithDrawingState(scope =>
            {
                var cleared = new RmlClip(8, 4, 4, 8);
                scope.SetScissor(cleared);
                Assert.True(scope.TryDrawLayer(layer =>
                {
                    var layerEntry = layer.State;
                    Assert.True(layer.TryApplyElementClipping(target, forceClipSelf: true));
                    Assert.True(layer.TryApplyElementTransform(target));
                    Assert.True(layer.State.HasClipMask);
                    Assert.Equal(cleared, layer.State.Scissor);
                    Assert.Equal(8f, layer.State.Transform.M41);
                    Assert.Equal(4f, layer.State.Transform.M42);
                    DrawQuad(layer, 0, 0, 3, 16, new(255, 0, 0));
                    layer.RestoreDrawingState();
                    Assert.Equal(layerEntry, layer.State);
                }));
            });
            Assert.Equal(inherited, draw.State);
            DrawQuad(draw, 2, 2, 3, 3, new(0, 255, 0));
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
                <early-draw style="display:block;position:absolute;left:0;top:0;width:32px;height:24px;z-index:0"/>
                <div id="target" style="position:absolute;left:0;top:0;width:8px;height:8px;z-index:1;
                     transform:translate(8px,4px);border-radius:4px"/>
                <later-draw style="display:block;position:absolute;left:0;top:0;width:32px;height:24px;z-index:2"/>
                <div id="removed"/>
            </body></rml>
            """).Show();
        target = document["target"];
        removed = document["removed"];
        removed.Parent!.RemoveChild(removed);
        removed.ReleaseDetached();

        for (int frame = 0; frame < 2; frame++)
        {
            renderer.Canvas.Clear(SKColors.Transparent);
            context.Update().Render();
            Assert.Equal(SKColors.Red, bitmap.GetPixel(10, 7));
            Assert.Equal(SKColors.Lime, bitmap.GetPixel(3, 3));
            Assert.Equal(0, bitmap.GetPixel(8, 4).Alpha);
            Assert.Equal(0, bitmap.GetPixel(11, 7).Alpha);
            Assert.Equal(0, bitmap.GetPixel(13, 7).Alpha);
        }
        Assert.Equal(2, earlyDraws);
        Assert.Equal(2, laterDraws);
    }

    private static void DrawQuad(RmlElementRenderContext draw, float x, float y, float width, float height, RmlColor color) =>
        draw.Draw([new(new(x, y), color), new(new(x + width, y), color), new(new(x + width, y + height), color),
            new(new(x, y + height), color)], [0, 1, 2, 0, 2, 3]);

    private sealed class Behavior(RmlElementLayerDraw draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }
}
