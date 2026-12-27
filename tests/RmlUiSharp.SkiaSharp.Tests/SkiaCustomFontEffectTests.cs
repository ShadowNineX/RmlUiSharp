using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaCustomFontEffectTests
{
    private sealed class Outline : IRmlCustomFontEffect
    {
        public RmlColor Color => new(255, 0, 0);
        public bool HasUniqueTexture => true;
        public RmlGlyphEffectMetrics? GetGlyphMetrics(RmlGlyphBitmap glyph, RmlGlyphEffectMetrics original) =>
            glyph.Pixels.IsEmpty ? null : new(original.OriginX - 2, original.OriginY - 2, original.Width + 4, original.Height + 4);
        public void GenerateGlyphTexture(RmlGlyphBitmap glyph, RmlGlyphEffectTexture texture)
        {
            for (int y = 0; y < texture.Height; y++)
                for (int x = 0; x < texture.Width; x++)
                {
                    var alpha = (byte)0;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            var gx = x - 2 + dx;
                            var gy = y - 2 + dy;
                            if ((uint)gx < (uint)glyph.Width && (uint)gy < (uint)glyph.Height)
                                alpha = Math.Max(alpha, glyph.GetAlpha(gx, gy));
                        }
                    texture.GetRow(y).Slice(x * 4, 4).Fill(alpha);
                }
        }
    }

    [Fact]
    public void CustomUniqueFontEffectRendersRedOutlineAroundWhiteGlyphs()
    {
        using var bitmap = new SKBitmap(96, 48, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "demo");
        ui.RegisterFontEffectInstancer("custom-outline", [new("width", "2px", "length")], _ => new Outline());
        using var context = ui.CreateContext("fontfx", 96, 48);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body{margin:8px;font-family:demo;font-size:24px;color:white;font-effect:custom-outline(2px);}</style></head>
            <body><div>Hi</div></body></rml>
            """).Show();
        context.Update().Render();
        var red = 0;
        var white = 0;
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Alpha >= 128 && pixel.Red >= 200 && pixel.Green <= 30 && pixel.Blue <= 30) red++;
                if (pixel.Alpha >= 128 && pixel.Red >= 200 && pixel.Green >= 200 && pixel.Blue >= 200) white++;
            }
        Assert.True(red > 20, $"Outline pixels: {red}");
        Assert.True(white > 20, $"Base glyph pixels: {white}");
        Assert.Equal(0, bitmap.GetPixel(95, 47).Alpha);
    }
}
