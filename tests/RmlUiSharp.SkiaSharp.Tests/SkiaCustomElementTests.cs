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
}
