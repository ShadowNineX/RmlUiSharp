using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaAdoptionEffectsTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AdoptedEffectsResolveUnchangedInlineImageAgainstTheNewDocument(bool mask, bool crossContexts)
    {
        const string before = "before/tile.tga";
        const string after = "after/tile.tga";
        List<string> requests = [];
        using var bitmap = new SKBitmap(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var renderer = SkiaRenderer.FromBitmap(bitmap, path =>
        {
            requests.Add(path);
            var color = path switch
            {
                before => mask ? SKColors.White : SKColors.Red,
                after => mask ? SKColors.Transparent : SKColors.Blue,
                _ => throw new InvalidOperationException($"Unexpected image path '{path}'.")
            };
            var texture = new SKBitmap(8, 8, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (var textureCanvas = new SKCanvas(texture)) textureCanvas.Clear(color);
            return texture;
        });
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var sourceContext = ui.CreateContext("before-effects", 32, 32);
        using var otherContext = crossContexts ? ui.CreateContext("after-effects", 32, 32) : null;
        var destinationContext = otherContext ?? sourceContext;
        const string head = "<head><style>body { margin: 0; }</style></head>";
        using var source = sourceContext.LoadDocumentFromMemory(
            $"<rml>{head}<body><div id='wrapper' style='display:block'><div id='tile'/></div></body></rml>",
            "before/scene.rml").Show();
        using var destination = destinationContext.LoadDocumentFromMemory(
            $"<rml>{head}<body></body></rml>", "after/scene.rml").Show();
        var tile = source["tile"]
            .SetStyle("display", "block")
            .SetStyle("width", "8px")
            .SetStyle("height", "8px")
            .SetStyle(mask ? "mask-image" : "decorator", "image(tile.tga)");
        if (mask) tile.SetStyle("background-color", "red");

        renderer.Canvas.Clear(SKColors.Transparent);
        sourceContext.Update().Render();
        Assert.Equal(SKColors.Red, bitmap.GetPixel(4, 4));
        Assert.Equal(before, Assert.Single(requests));

        var wrapper = destination.AdoptElement(source.Root.RemoveChild(source["wrapper"]));
        source.Close();
        if (crossContexts) sourceContext.Dispose();
        Assert.Equal(before, Assert.Single(requests));
        destination.Root.AppendChild(wrapper);
        Assert.Same(destination, tile.OwnerDocument);

        renderer.Canvas.Clear(SKColors.Transparent);
        destinationContext.Update().Render();
        var pixel = bitmap.GetPixel(4, 4);
        if (mask)
            Assert.Equal(0, pixel.Alpha);
        else
            Assert.Equal(SKColors.Blue, pixel);
        Assert.Equal(new[] { before, after }, requests);
    }
}
