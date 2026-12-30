using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public sealed class SkiaDecoratorReplacementTests
{
    private sealed class PaintedQuad(RmlColor color, RmlDecoratorTexture? texture) : IRmlCustomDecorator
    {
        public int Generates { get; private set; }
        public int DataReleases { get; private set; }
        public int Releases { get; private set; }

        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            Generates++;
            context.SetElementData(this, static data => ((PaintedQuad)data).DataReleases++);
            RmlVertex[] vertices =
            [
                new(new(0, 0), color, new(0, 0)),
                new(new(context.Size.X, 0), color, new(1, 0)),
                new(context.Size, color, new(1, 1)),
                new(new(0, context.Size.Y), color, new(0, 1))
            ];
            if (texture is null)
                context.AddMesh(vertices, [0, 1, 2, 0, 2, 3]);
            else
                context.AddMeshWithTexture(vertices, [0, 1, 2, 0, 2, 3], texture);
        }

        public void OnRelease() => Releases++;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacingFactoryKeepsExistingPaintDataAndChangesNewStylesheetInstances(bool withResources)
    {
        const string rml = """
            <rml><head><style>
                body { margin: 0; }
                .panel { display: block; width: 8px; height: 8px; decorator: reload-panel(white 5) content-box; }
            </style></head><body><div class="panel"/></body></rml>
            """;
        const string firstPath = "old/tile.tga";
        const string secondPath = "new/tile.tga";
        List<string> requests = [];
        using var firstBitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var secondBitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var firstRenderer = SkiaRenderer.FromBitmap(firstBitmap, path => Load(path, firstPath));
        using var secondRenderer = SkiaRenderer.FromBitmap(secondBitmap, path => Load(path, secondPath));
        using var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).Build();
        using var first = ui.CreateContext("old-decorator", 16, 16);
        using var second = ui.CreateContext("new-decorator", 16, 16, secondRenderer);
        var oldManager = first.GetRenderManager().Identity;
        var newManager = second.GetRenderManager().Identity;
        List<PaintedQuad> originals = [];
        List<PaintedQuad> replacements = [];
        RmlColor red = new(255, 0, 0);
        RmlColor blue = new(0, 0, 255);
        RmlDecoratorProperty[] schema = [new("tint", "red", "color"), new("amount", "2", "number")];
        if (withResources)
            ui.RegisterDecoratorInstancerWithResources("reload-panel", schema, context =>
            {
                Assert.Equal(oldManager, context.GetRenderManager().Identity);
                return Create(originals, context.Properties, red, Assert.IsType<RmlDecoratorTexture>(context.GetTexture("tile.tga")));
            });
        else
            ui.RegisterDecoratorInstancer("reload-panel", schema, values => Create(originals, values, red));

        using var oldDocument = first.LoadDocumentFromMemory(rml, "old/panel.rml").Show();
        first.Update().Render();
        Assert.Equal(SKColors.Red, firstBitmap.GetPixel(4, 4));
        var original = Assert.Single(originals);
        Assert.Equal(1, original.Generates);

        if (withResources)
            Assert.Same(ui, ui.ReplaceDecoratorInstancerWithResources("reload-panel", context =>
            {
                Assert.Equal(newManager, context.GetRenderManager().Identity);
                return Create(replacements, context.Properties, blue, Assert.IsType<RmlDecoratorTexture>(context.GetTexture("tile.tga")));
            }));
        else
            Assert.Same(ui, ui.ReplaceDecoratorInstancer("reload-panel", values => Create(replacements, values, blue)));

        Assert.Throws<RmlException>(() => ui.RegisterDecoratorInstancer("reload-panel", schema, _ => null));
        Assert.Empty(replacements);
        Assert.Equal(0, original.DataReleases);
        Assert.Equal(0, original.Releases);
        using var newDocument = second.LoadDocumentFromMemory(rml, "new/panel.rml").Show();
        second.Update().Render();
        Assert.Equal(SKColors.Blue, secondBitmap.GetPixel(4, 4));
        var replacement = Assert.Single(replacements);
        Assert.Equal(1, replacement.Generates);

        firstRenderer.Canvas.Clear(SKColors.Transparent);
        first.Update().Render();
        Assert.Equal(SKColors.Red, firstBitmap.GetPixel(4, 4));
        Assert.Equal(1, original.Generates);
        Assert.Equal(0, original.DataReleases);
        Assert.Equal(0, original.Releases);
        Assert.Single(originals);
        Assert.Single(replacements);
        if (withResources)
            Assert.Equal(new[] { firstPath, secondPath }, requests);
        else
            Assert.Empty(requests);

        oldDocument.Close();
        first.Update();
        Assert.Equal(1, original.DataReleases);
        Assert.Equal(1, original.Releases);
        Assert.Equal(0, replacement.Releases);
        newDocument.Close();
        second.Update();
        Assert.Equal(1, replacement.DataReleases);
        Assert.Equal(1, replacement.Releases);

        SKBitmap Load(string path, string expected)
        {
            Assert.Equal(expected, path);
            requests.Add(path);
            var bitmap = new SKBitmap(2, 2, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(bitmap)) canvas.Clear(SKColors.White);
            return bitmap;
        }

        static PaintedQuad Create(List<PaintedQuad> instances, IReadOnlyDictionary<string, RmlStyleProperty> values,
            RmlColor color, RmlDecoratorTexture? texture = null)
        {
            Assert.Equal(new RmlColor(255, 255, 255), values["tint"].Value);
            Assert.Equal(5f, values["amount"].NumericValue.Number);
            var quad = new PaintedQuad(color, texture);
            instances.Add(quad);
            return quad;
        }
    }
}
