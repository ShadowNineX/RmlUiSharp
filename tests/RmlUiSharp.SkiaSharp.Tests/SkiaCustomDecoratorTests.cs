using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaCustomDecoratorTests
{
    private sealed class Quad(bool textured, RmlColor color) : IRmlCustomDecorator
    {
        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            Assert.Equal(new System.Numerics.Vector2(8, 8), context.Size);
            var tint = textured ? new RmlColor(255, 255, 255) : color;
            context.AddMesh([new(new(0, 0), tint, new(0, 0)), new(new(context.Size.X, 0), tint, new(1, 0)),
                new(context.Size, tint, new(1, 1)), new(new(0, context.Size.Y), tint, new(0, 1))],
                [0, 1, 2, 0, 2, 3], textured ? "?decorator" : null);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedDecoratorRendersAtPaintBoxAndClipsActualPixels(bool textured)
    {
        using var bitmap = new SKBitmap(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas, source =>
        {
            if (source != "?decorator") return null;
            var image = new SKBitmap(1, 1, SKColorType.Rgba8888, SKAlphaType.Premul);
            image.SetPixel(0, 0, SKColors.Blue);
            return image;
        });
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterDecoratorInstancer("custom-quad", [new("tint", "red", "color")], values => new Quad(textured, (RmlColor)values["tint"].Value!));
        using var context = ui.CreateContext("custom-skia-decorator", 32, 32);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; } #clip { display: block; position: absolute; left: 7px; top: 5px;
              width: 6px; height: 8px; overflow: hidden; } #child { display: block; width: 8px; height: 8px; padding: 2px;
              decorator: custom-quad(red) content-box; }</style></head><body><div id="clip"><div id="child"></div></div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal(textured ? SKColors.Blue : SKColors.Red, bitmap.GetPixel(10, 8));
        Assert.Equal(0, bitmap.GetPixel(7, 5).Alpha);
        Assert.Equal(0, bitmap.GetPixel(14, 8).Alpha);
        canvas.Clear(SKColors.Transparent);
        context.Render();
        Assert.Equal(textured ? SKColors.Blue : SKColors.Red, bitmap.GetPixel(10, 8));
    }
}
