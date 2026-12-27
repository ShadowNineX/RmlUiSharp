using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DefaultInterfaceTests
{
    private sealed class DefaultRenderer : IRmlRenderer
    {
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }

    private sealed class DefaultSystem : IRmlSystemInterface;

    private sealed class DefaultFont : IRmlFontEngine
    {
        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size) => 0;
        public RmlFontMetrics GetMetrics(nuint face) => default;
        public int MeasureText(in RmlTextRun run, int previousCharacter) => 0;
        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes) => 0;
    }

    [Fact]
    public void SessionReportsOnlyTheServicesSuppliedByItsBuilder()
    {
        using (var defaults = RmlUi.Create())
        {
            Assert.Null(defaults.SystemInterface);
            Assert.Null(defaults.FileInterface);
            Assert.Null(defaults.FontEngine);
            Assert.Null(defaults.Renderer);
            Assert.Null(defaults.NativeRenderer);
            Assert.Null(defaults.TextInputHandler);
        }
        var system = new DefaultSystem();
        var font = new DefaultFont();
        var renderer = new DefaultRenderer();
        Func<string, Stream?> files = _ => null;
        using var ui = RmlUi.CreateBuilder().WithFileInterface(files).WithRenderer(renderer)
            .WithFontEngine(font).WithSystemInterface(system).Build();
        Assert.Same(system, ui.SystemInterface);
        Assert.Same(files, ui.FileInterface);
        Assert.Same(font, ui.FontEngine);
        Assert.Same(renderer, ui.Renderer);
        Assert.Null(ui.NativeRenderer);
    }

    [Fact]
    public void DefaultRendererReportsUnsupportedResourcesAndAcceptsNoOpStateChanges()
    {
        IRmlRenderer renderer = new DefaultRenderer();
        Assert.Equal(RmlRendererCapabilities.None, renderer.Capabilities);
        Assert.Equal(default, renderer.LoadTexture("missing"));
        Assert.Equal((nuint)0, renderer.GenerateTexture([255, 255, 255, 255], 1, 1));
        renderer.ReleaseTexture(1);
        renderer.SetScissor(new RmlClip(1, 2, 3, 4));
        renderer.SetScissor(null);
        renderer.SetTransform(Matrix4x4.CreateTranslation(2, 3, 0));
        renderer.EnableClipMask(true);
        renderer.RenderToClipMask(RmlClipMaskOperation.Set, [], [], Vector2.Zero);
        Assert.Equal((nuint)0, renderer.PushLayer());
        renderer.CompositeLayers(0, 0, RmlBlendMode.Blend, []);
        renderer.PopLayer();
        Assert.Equal((nuint)0, renderer.SaveLayerAsTexture());
        Assert.Equal((nuint)0, renderer.SaveLayerAsMaskImage());
        Assert.Equal((nuint)0, renderer.CompileFilter("unknown", default));
        renderer.ReleaseFilter(1);
        Assert.Equal((nuint)0, renderer.CompileShader("unknown", default));
        renderer.RenderShader(1, [], [], Vector2.Zero, 0);
        renderer.ReleaseShader(1);
    }

    [Fact]
    public void DefaultSystemReturnsFallbacksAndNoOpHooksAreSafe()
    {
        IRmlSystemInterface system = new DefaultSystem();
        Assert.Null(system.GetElapsedTime());
        Assert.Null(system.TranslateString("original"));
        Assert.Null(system.JoinPath("ui/main.rml", "image.png"));
        Assert.Null(system.LogMessage(RmlLogType.Info, "message"));
        Assert.Null(system.GetClipboardText());
        system.SetMouseCursor("pointer");
        system.SetClipboardText("example");
        Assert.Null(system.GetClipboardText());
        system.ActivateKeyboard(new Vector2(10, 20), 16);
        system.DeactivateKeyboard();

        using var ui = RmlUi.CreateBuilder().WithSystemInterface(system).Build();
        using var context = ui.CreateContext("default-system", 100, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><body><p id='text'>unchanged</p></body></rml>");
        context.Update();
        Assert.Contains("unchanged", doc["text"].InnerRml);
    }

    [Fact]
    public void DefaultFontCallbacksDeclineLoadingAndAllowLifecycleCalls()
    {
        IRmlFontEngine font = new DefaultFont();
        var source = new RmlFontSource(null, 0, "demo", RmlFontStyle.Normal, RmlFontWeight.Normal, false);
        Assert.False(font.LoadFontFace(source, [1, 2, 3]));
        Assert.Equal((nuint)0, font.PrepareEffects(1, []));
        Assert.Equal(0, font.GetVersion(1));
        font.Initialize();
        font.ReleaseFontResources();
        font.Shutdown();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(font).Build();
        Assert.Throws<RmlException>(() => ui.LoadFont([1, 2, 3], "demo"));
        Assert.Same(ui, ui.ReleaseFontResources());
    }
}
