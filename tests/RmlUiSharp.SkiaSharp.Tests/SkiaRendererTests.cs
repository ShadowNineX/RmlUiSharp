using System.Numerics;
using RmlUiSharp.SkiaSharp;
using SkiaSharp;

namespace RmlUiSharp.SkiaSharp.Tests;

[Collection("RmlUi")]
public class SkiaRendererTests
{
    private static RmlVertex[] Quad(RmlColor color) =>
    [
        new(new(0, 0), color, new(0, 0)), new(new(8, 0), color, new(1, 0)),
        new(new(8, 8), color, new(1, 1)), new(new(0, 8), color, new(0, 1))
    ];
    private static readonly int[] Indices = [0, 1, 2, 0, 2, 3];

    [Fact]
    public void DrawsPremultipliedColorAndClipsInCanvasCoordinates()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas);
        renderer.SetScissor(new(4, 0, 4, 8));
        renderer.Draw(Quad(new(128, 0, 0, 128)), Indices, Vector2.Zero, 0);
        Assert.Equal(0, bitmap.GetPixel(2, 2).Alpha);
        var pixel = bitmap.GetPixel(5, 2);
        Assert.InRange(pixel.Red, (byte)250, (byte)255);
        Assert.InRange(pixel.Alpha, (byte)126, (byte)129);
    }

    [Fact]
    public void SamplesAndModulatesTextureWithVertexColor()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas);
        nuint texture = renderer.GenerateTexture([0, 128, 0, 128], 1, 1);
        Assert.NotEqual((nuint)0, texture);
        renderer.Draw(Quad(new(128, 128, 128, 128)), Indices, Vector2.Zero, texture);
        var pixel = bitmap.GetPixel(3, 3);
        Assert.InRange(pixel.Green, (byte)250, (byte)255);
        Assert.InRange(pixel.Alpha, (byte)62, (byte)65);
        renderer.ReleaseTexture(texture);
    }

    [Fact]
    public void InterpolatesScaledTextureIncludingAcrossItsEdges()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas);
        nuint texture = renderer.GenerateTexture([255, 0, 0, 255, 0, 0, 255, 255], 2, 1);
        renderer.Draw(Quad(new(255, 255, 255)), Indices, Vector2.Zero, texture);
        var betweenTexels = bitmap.GetPixel(3, 3);
        Assert.InRange(betweenTexels.Red, (byte)157, (byte)161);
        Assert.InRange(betweenTexels.Blue, (byte)94, (byte)98);
        var acrossEdge = bitmap.GetPixel(1, 3);
        Assert.InRange(acrossEdge.Red, (byte)221, (byte)225);
        Assert.InRange(acrossEdge.Blue, (byte)30, (byte)34);
        renderer.ReleaseTexture(texture);
    }

    [Fact]
    public void CompiledGeometryReusesImmutableVerticesWithDifferentTexturesAndDrawingState()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var renderer = SkiaRenderer.FromBitmap(bitmap);
        renderer.Canvas.Clear(SKColors.Transparent);
        var vertices = Quad(new(255, 255, 255));
        var indices = (int[])Indices.Clone();
        nuint geometry = renderer.CompileGeometry(vertices, indices);
        Assert.NotEqual((nuint)0, geometry);
        Array.Clear(vertices);
        Array.Clear(indices);

        nuint first = renderer.GenerateTexture([255, 0, 0, 255, 0, 0, 255, 255], 2, 1);
        renderer.RenderGeometry(geometry, Vector2.Zero, first);
        Assert.InRange(bitmap.GetPixel(1, 3).Red, (byte)221, (byte)225);
        Assert.InRange(bitmap.GetPixel(5, 3).Blue, (byte)221, (byte)225);
        renderer.ReleaseTexture(first);

        nuint second = renderer.GenerateTexture(
            [0, 0, 255, 255, 0, 0, 255, 255, 255, 255, 0, 255, 255, 255, 0, 255], 4, 1);
        renderer.SetTransform(Matrix4x4.CreateTranslation(2, 0, 0));
        renderer.SetScissor(new(4, 8, 6, 8));
        renderer.RenderGeometry(geometry, new(0, 8), second);
        Assert.Equal(0, bitmap.GetPixel(3, 10).Alpha);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(4, 10));
        Assert.Equal(SKColors.Yellow, bitmap.GetPixel(8, 10));
        Assert.Equal(0, bitmap.GetPixel(10, 10).Alpha);

        renderer.ReleaseGeometry(geometry);
        Assert.Throws<ArgumentException>(() => renderer.RenderGeometry(geometry, Vector2.Zero, second));
    }

    [Fact]
    public void AppliesTransformAndTranslation()
    {
        using var bitmap = new SKBitmap(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas);
        renderer.SetTransform(new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 5, 6, 0, 1));
        renderer.Draw(Quad(new(255, 0, 0)), Indices, new(2, 3), 0);
        Assert.Equal(0, bitmap.GetPixel(2, 2).Alpha);
        Assert.Equal(SKColors.Red, bitmap.GetPixel(8, 10));
    }

    [Fact]
    public void RendersRealRmlDocument()
    {
        using var bitmap = new SKBitmap(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("skia-test", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; background-color: #ff0000; width: 20px; height: 20px; }</style></head><body></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal(SKColors.Red, bitmap.GetPixel(5, 5));

        ui.ReleaseCompiledGeometry(renderer);
        canvas.Clear(SKColors.Transparent);
        context.Render();
        Assert.Equal(SKColors.Red, bitmap.GetPixel(5, 5));
    }

    [Fact]
    public void RepeatsRcssDecoratorTextureAcrossBothAxes()
    {
        using var bitmap = new SKBitmap(8, 8, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var renderer = new SkiaRenderer(canvas, source =>
        {
            if (source != "tile.tga") return null;
            var tile = new SKBitmap(2, 2, SKColorType.Rgba8888, SKAlphaType.Premul);
            tile.SetPixel(0, 0, SKColors.Red);
            tile.SetPixel(1, 0, SKColors.Blue);
            tile.SetPixel(0, 1, SKColors.Green);
            tile.SetPixel(1, 1, SKColors.White);
            return tile;
        });
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("skia-repeat", 8, 8);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; }
                #tile { display: block; width: 8px; height: 8px; decorator: image(tile.tga repeat); }
            </style></head><body><div id="tile"/></body></rml>
            """, "skia-repeat.rml").Show();

        context.Update().Render();

        Assert.Equal(SKColors.White, bitmap.GetPixel(1, 1));
        Assert.Equal(SKColors.Red, bitmap.GetPixel(4, 6));
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(5, 6));
        Assert.Equal(SKColors.Green, bitmap.GetPixel(4, 7));
        Assert.Equal(SKColors.White, bitmap.GetPixel(5, 7));
    }

    [Fact]
    public void LoadsOwnedBitmapAndEnforcesTextureAndRendererLifetimes()
    {
        using var bitmap = new SKBitmap(16, 16, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        SKBitmap? supplied = null;
        var renderer = new SkiaRenderer(canvas, source =>
        {
            if (source != "image") return null;
            supplied = new SKBitmap(1, 1, SKColorType.Rgba8888, SKAlphaType.Premul);
            supplied.SetPixel(0, 0, SKColors.Blue);
            return supplied;
        });
        Assert.Equal(RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
            RmlRendererCapabilities.Transform | RmlRendererCapabilities.ClipMask |
            RmlRendererCapabilities.Shaders, renderer.Capabilities);
        Assert.Same(canvas, renderer.Canvas);
        Assert.Equal(default, renderer.LoadTexture("missing"));
        var texture = renderer.LoadTexture("image");
        Assert.Equal(IntPtr.Zero, supplied!.Handle);
        Assert.Equal(1, texture.Width);
        Assert.Equal(1, texture.Height);
        renderer.Draw(Quad(new(255, 255, 255)), Indices, Vector2.Zero, texture.Handle);
        Assert.Equal(SKColors.Blue, bitmap.GetPixel(3, 3));
        renderer.ReleaseTexture(texture.Handle);
        renderer.ReleaseTexture(texture.Handle);
        Assert.Throws<ArgumentException>(() => renderer.Draw(Quad(new(255, 255, 255)), Indices, Vector2.Zero, texture.Handle));
        Assert.Equal((nuint)0, renderer.GenerateTexture([1], 1, 1));
        Assert.Equal((nuint)0, renderer.GenerateTexture([], 0, 0));
        Assert.Throws<ArgumentException>(() => renderer.Draw(Quad(new(255, 255, 255)), [0, 1], Vector2.Zero, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Draw(Quad(new(255, 255, 255)), [0, 1, 4], Vector2.Zero, 0));
        renderer.Dispose();
        renderer.Dispose();
        Assert.Throws<ObjectDisposedException>(() => renderer.Draw([], [], Vector2.Zero, 0));
        Assert.Throws<ObjectDisposedException>(() => renderer.GenerateTexture([], 1, 1));
        Assert.Throws<ObjectDisposedException>(() => renderer.LoadTexture("image"));
        Assert.Throws<ObjectDisposedException>(() => renderer.ReleaseTexture(0));
        Assert.Throws<ObjectDisposedException>(() => renderer.SetScissor(null));
        Assert.Throws<ObjectDisposedException>(() => renderer.SetTransform(Matrix4x4.Identity));
        canvas.Clear(SKColors.Red);
        Assert.Equal(SKColors.Red, bitmap.GetPixel(0, 0));
    }
}
