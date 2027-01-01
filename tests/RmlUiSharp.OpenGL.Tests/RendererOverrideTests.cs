using RmlUiSharp.OpenGL;

namespace RmlUiSharp.OpenGL.Tests;

[Collection("RmlUi")]
public sealed class RendererOverrideTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void NativeOverrideIsSharedByContextsAndSurvivesFirstContextDisposal(bool modernDefault, bool modernOverride)
    {
        using var graphics = TestGlContext.Create(modern: true);
        var fallback = modernDefault ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
        var shared = modernOverride ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
        var unknown = new OpenGL2Renderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(fallback).Build();
        using var defaultContext = ui.CreateContext("default", 64, 64);
        using var first = ui.CreateContext("first", 64, 64, renderer: shared);
        using var second = ui.CreateContext("second", 64, 64, renderer: shared);
        Assert.Same(fallback, ui.Renderer);
        Assert.Same(fallback, ui.NativeRenderer);
        Assert.Same(fallback, defaultContext.Renderer);
        Assert.Same(shared, first.Renderer);
        Assert.Same(shared, second.Renderer);
        using var fallbackDocument = ColorDocument(defaultContext, "#ff0000");
        using var firstDocument = ColorDocument(first, "#00ff00");
        using var secondDocument = ColorDocument(second, "#0000ff");

        Draw(defaultContext, fallback);
        AssertPixel(graphics, 255, 0, 0);
        Draw(first, shared);
        AssertPixel(graphics, 0, 255, 0);
        Draw(second, shared);
        AssertPixel(graphics, 0, 0, 255);

        Assert.Throws<ArgumentException>(() => ui.ReleaseTextures(unknown));
        Assert.Throws<ArgumentException>(() => ui.ReleaseTexture("missing.tga", unknown));
        Assert.Throws<ArgumentException>(() => ui.ReleaseCompiledGeometry(unknown));
        first.Dispose();
        Draw(second, shared);
        AssertPixel(graphics, 0, 0, 255);
        ui.ReleaseTextures(shared);
        ui.ReleaseCompiledGeometry(shared);
        Draw(second, shared);
        AssertPixel(graphics, 0, 0, 255);
        Draw(defaultContext, fallback);
        AssertPixel(graphics, 255, 0, 0);
        ui.Dispose();
        Assert.Throws<InvalidOperationException>(() => Begin(shared));
        Assert.Throws<InvalidOperationException>(() => Begin(fallback));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetirementWaitsForTheSecondaryOpenGLFrameToEnd(bool modern)
    {
        using var graphics = TestGlContext.Create(modern);
        var renderer = modern ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("retirement-frame", 64, 64, renderer);
        Begin(renderer);
        try
        {
            context.Dispose();
            Assert.False(ui.TryReleaseRenderer(renderer));
        }
        finally
        {
            End(renderer);
        }

        Assert.True(ui.TryReleaseRenderer(renderer));
        Assert.Throws<InvalidOperationException>(() => Begin(renderer));
        using var replacement = ui.CreateContext("retirement-reattached", 64, 64, renderer);
        Begin(renderer);
        End(renderer);
    }

    private static RmlDocument ColorDocument(RmlContext context, string color)
    {
        var document = context.LoadDocumentFromMemory($"<rml><body style='margin:0;width:64px;height:64px;background-color:{color}'/></rml>").Show();
        context.Update();
        return document;
    }

    private static void Draw(RmlContext context, RmlNativeRenderer renderer)
    {
        Begin(renderer);
        try { context.Render(); }
        finally { End(renderer); }
    }

    private static void Begin(RmlNativeRenderer renderer)
    {
        if (renderer is OpenGL3Renderer gl3) gl3.BeginFrame(64, 64);
        else ((OpenGL2Renderer)renderer).BeginFrame(64, 64);
    }

    private static void End(RmlNativeRenderer renderer)
    {
        if (renderer is OpenGL3Renderer gl3) gl3.EndFrame();
        else ((OpenGL2Renderer)renderer).EndFrame();
    }

    private static void AssertPixel(TestGlContext graphics, int red, int green, int blue)
    {
        var pixel = graphics.ReadPixel();
        Assert.InRange((int)pixel.Red, Math.Max(0, red - 30), Math.Min(255, red + 30));
        Assert.InRange((int)pixel.Green, Math.Max(0, green - 30), Math.Min(255, green + 30));
        Assert.InRange((int)pixel.Blue, Math.Max(0, blue - 30), Math.Min(255, blue + 30));
    }
}
