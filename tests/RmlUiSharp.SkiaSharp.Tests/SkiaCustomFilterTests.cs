using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaCustomFilterTests
{
    private sealed class Effect(float opacity) : IRmlCustomFilter
    {
        public RmlCustomFilterPlan Compile(RmlFilterContext context) => new("opacity", new(opacity, 0, default, default));
    }

    [Fact]
    public void CustomRcSsFilterProducesActualOpacityPixels()
    {
        using var bitmap = new SKBitmap(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterFilterInstancer("custom-opacity", [new("amount", "1", "number")], values => new Effect(values["amount"].NumericValue.Number));
        using var context = ui.CreateContext("filter", 32, 32);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body{margin:0;} #box{display:block;width:16px;height:16px;background-color:red;filter:custom-opacity(0.25);}</style></head>
            <body><div id="box"></div></body></rml>
            """).Show();
        context.Update().Render();
        var pixel = bitmap.GetPixel(8, 8);
        Assert.Equal(255, pixel.Red);
        Assert.Equal(0, pixel.Green);
        Assert.InRange(pixel.Alpha, 62, 65);
        Assert.Equal(0, bitmap.GetPixel(18, 18).Alpha);
    }
    private sealed class Blur : IRmlCustomFilter
    {
        public RmlCustomFilterPlan Compile(RmlFilterContext context) => new("blur", new(1, 3, default, default));
        public RmlFilterInsets ExtendInkOverflow(RmlFilterContext context) => new(9, 9, 9, 9);
    }

    [Fact]
    public void NativeOverflowAllowsCustomBlurToPaintOutsideBorderBox()
    {
        using var bitmap = new SKBitmap(48, 48, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterFilterInstancer("custom-blur", [new("radius", "3px", "length")], _ => new Blur());
        using var context = ui.CreateContext("filter", 48, 48);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body{margin:0;} #box{display:block;position:absolute;left:16px;top:16px;
                width:16px;height:16px;background-color:red;filter:custom-blur(3px);}</style></head>
            <body><div id="box"></div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.InRange(bitmap.GetPixel(14, 24).Alpha, 1, 120);
        Assert.InRange(bitmap.GetPixel(24, 24).Alpha, 230, 255);
        Assert.Equal(0, bitmap.GetPixel(2, 24).Alpha);
    }
}
