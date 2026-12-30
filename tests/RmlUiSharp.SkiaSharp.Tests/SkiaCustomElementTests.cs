using System.Numerics;
using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaCustomElementTests
{
    private sealed class QuadElement(bool textured) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context)
        {
            var color = textured ? new RmlColor(255, 255, 255) : new RmlColor(255, 0, 0);
            context.Draw([
                new(new(0, 0), color, new(0, 0)), new(new(8, 0), color, new(1, 0)),
                new(new(8, 8), color, new(1, 1)), new(new(0, 8), color, new(0, 1))
            ], [0, 1, 2, 0, 2, 3], textured ? "?custom" : null);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeCustomElementGeometryRendersAndClipsActualPixels(bool textured)
    {
        using var bitmap = new SKBitmap(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas, source =>
        {
            if (source != "?custom") return null;
            var image = new SKBitmap(1, 1, SKColorType.Rgba8888, SKAlphaType.Premul);
            image.SetPixel(0, 0, SKColors.Blue);
            return image;
        });
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("custom-quad", _ => new QuadElement(textured));
        using var context = ui.CreateContext("custom-skia", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; } #clip { position: absolute; left: 7px; top: 5px;
              width: 6px; height: 8px; overflow: hidden; } custom-quad { display: block; width: 8px; height: 8px; }</style></head>
              <body><div id="clip"><custom-quad/></div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal(textured ? SKColors.Blue : SKColors.Red, bitmap.GetPixel(9, 7));
        Assert.Equal(0, bitmap.GetPixel(2, 2).Alpha);
        Assert.Equal(0, bitmap.GetPixel(14, 7).Alpha);
    }

    [Fact]
    public void SharedCallbackTextureReuploadsPixelsOnlyOnTheEvictedRenderer()
    {
        using var firstBitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var secondBitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var firstRenderer = SkiaRenderer.FromBitmap(firstBitmap);
        using var secondRenderer = SkiaRenderer.FromBitmap(secondBitmap);
        using var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).Build();
        using var owner = ui.CreateContext("texture-owner", 16, 16);
        using var firstContext = ui.CreateContext("texture-sibling", 16, 16, firstRenderer);
        using var secondContext = ui.CreateContext("texture-independent", 16, 16, secondRenderer);
        byte[] pixels = [255, 0, 0, 255];
        int firstUploads = 0;
        int secondUploads = 0;
        using var source = new RmlCallbackTextureSource(backend =>
        {
            if (ReferenceEquals(backend, firstRenderer)) firstUploads++;
            else if (ReferenceEquals(backend, secondRenderer)) secondUploads++;
            else throw new InvalidOperationException("Unexpected backend.");
            return new(((SkiaRenderer)backend).GenerateTexture(pixels, 1, 1), 1, 1);
        });
        using var initial = source.GetTexture(owner.GetRenderManager());
        Assert.Equal((1, 1), initial.GetDimensions());
        using var firstTexture = source.GetTexture(firstContext.GetRenderManager());
        using var secondTexture = source.GetTexture(secondContext.GetRenderManager());
        owner.Dispose();
        ui.RegisterElementInstancer("first-quad", _ => new CallbackTextureQuad(firstTexture));
        ui.RegisterElementInstancer("second-quad", _ => new CallbackTextureQuad(secondTexture));
        using var firstDocument = firstContext.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><first-quad style="display:block;width:8px;height:8px"/></body></rml>
            """).Show();
        using var secondDocument = secondContext.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><second-quad style="display:block;width:8px;height:8px"/></body></rml>
            """).Show();
        firstContext.Update().Render();
        secondContext.Update().Render();
        Assert.Equal(SKColors.Red, firstBitmap.GetPixel(4, 4));
        Assert.Equal(SKColors.Red, secondBitmap.GetPixel(4, 4));
        Assert.Equal((1, 1), (firstUploads, secondUploads));

        pixels = [0, 0, 255, 255];
        ui.ReleaseTextures(firstRenderer);
        firstContext.Render();
        secondContext.Render();
        Assert.Equal(SKColors.Blue, firstBitmap.GetPixel(4, 4));
        Assert.Equal(SKColors.Red, secondBitmap.GetPixel(4, 4));
        Assert.Equal((2, 1), (firstUploads, secondUploads));
    }

    private sealed class CallbackTextureQuad(RmlCallbackTexture texture) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context)
        {
            var white = new RmlColor(255, 255, 255);
            Assert.True(context.DrawWithTexture(texture, [
                new(new(0, 0), white, new(0, 0)), new(new(8, 0), white, new(1, 0)),
                new(new(8, 8), white, new(1, 1)), new(new(0, 8), white, new(0, 1))
            ], [0, 1, 2, 0, 2, 3]));
        }
    }
}
