namespace RmlUiSharp.OpenGL.Tests;

[Collection("RmlUi")]
public sealed class LayerCompositeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BaseCompositeUsesTheNativeBackendCapability(bool modern)
    {
        using var graphics = TestGlContext.Create(modern);
        var renderer = modern ? (RmlNativeRenderer)new OpenGL3Renderer() : new OpenGL2Renderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var element = new LayerProbe(modern);
        ui.RegisterElementInstancer("composite-layer", _ => element);
        using var context = ui.CreateContext("native-composite", 64, 64);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><composite-layer style="display:block;width:40px;height:40px;clip:none"/></body></rml>
            """).Show();
        context.Update();
        if (renderer is OpenGL3Renderer gl3)
        {
            gl3.BeginFrame(64, 64);
            try { context.Render(); }
            finally { gl3.EndFrame(); }
        }
        else
        {
            var gl2 = (OpenGL2Renderer)renderer;
            gl2.BeginFrame(64, 64);
            try { context.Render(); }
            finally { gl2.EndFrame(); }
        }
        Assert.Equal(1, element.DrawCount);
    }

    private sealed class LayerProbe(bool supportsLayers) : IRmlCustomElement
    {
        public int DrawCount { get; private set; }

        public void OnRender(RmlElementRenderContext draw)
        {
            DrawCount++;
            var root = RmlElementLayerTarget.Base;
            Assert.Equal(supportsLayers, draw.TryCompositeLayers(root, root));
        }
    }
}
