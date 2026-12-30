namespace RmlUiSharp.OpenGL.Tests;

[Collection("RmlUi")]
public sealed class CapturedLayerMaskTests
{
    [Fact]
    public void OpenGL3ReusesIndependentCapturedLayersAsAlphaArtworkInALaterFrame()
    {
        using var graphics = TestGlContext.Create(modern: true);
        var renderer = new OpenGL3Renderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("gl3-captured-masks", 64, 64);
        using var probe = new CapturedMasks(context.GetRenderManager());
        ui.RegisterElementInstancer("captured-masks", _ => probe);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0;width:64px;height:64px;background-color:blue">
                <captured-masks style="display:block;width:64px;height:64px;clip:none"/>
            </body></rml>
            """).Show();
        context.Update();

        RenderFrame();
        Assert.Equal((64, 64), Assert.IsType<RmlCallbackTexture>(probe.First).GetDimensions());
        Assert.Equal((64, 64), Assert.IsType<RmlCallbackTexture>(probe.Second).GetDimensions());
        AssertPixel(12, 12, 0, 0, 255);
        AssertPixel(44, 44, 0, 0, 255);

        RenderFrame();
        AssertPixel(12, 12, 255, 0, 0);
        AssertPixel(44, 44, 0, 128, 127);
        AssertPixel(12, 44, 0, 0, 255);
        AssertPixel(44, 12, 0, 0, 255);

        void RenderFrame()
        {
            renderer.BeginFrame(64, 64);
            try { context.Render(); }
            finally { renderer.EndFrame(); }
        }

        void AssertPixel(int x, int y, byte red, byte green, byte blue)
        {
            var actual = graphics.ReadPixel(x, 63 - y);
            Assert.True(Math.Abs(actual.Red - red) <= 2 && Math.Abs(actual.Green - green) <= 2 &&
                Math.Abs(actual.Blue - blue) <= 2, $"Expected ({red}, {green}, {blue}) at ({x}, {y}), got {actual}.");
        }
    }

    private sealed class CapturedMasks(RmlRenderManager manager) : IRmlCustomElement, IDisposable
    {
        private static readonly int[] Indices = [0, 1, 2, 0, 2, 3];
        private static readonly RmlVertex[] FullQuad = Quad(0, 0, 64, 64, new(255, 255, 255));
        public RmlCallbackTexture? First { get; private set; }
        public RmlCallbackTexture? Second { get; private set; }

        public void OnRender(RmlElementRenderContext draw)
        {
            if (First is null)
            {
                First = Capture(draw, Quad(4, 6, 22, 20, new(255, 255, 255)));
                Second = Capture(draw, Quad(38, 36, 57, 52, new(128, 128, 128, 128)));
                return;
            }

            PaintWithMask(draw, Assert.IsType<RmlCallbackTexture>(Second), new(0, 255, 0));
            PaintWithMask(draw, First, new(255, 0, 0));
        }

        private RmlCallbackTexture Capture(RmlElementRenderContext draw, RmlVertex[] artwork)
        {
            RmlCallbackTexture? snapshot = null;
            Assert.True(draw.TryDrawOffscreenLayer(layer =>
            {
                layer.Draw(artwork, Indices);
                layer.SetScissor(new(0, 0, 64, 64));
                snapshot = layer.TryCaptureLayerTexture(manager);
            }));
            return Assert.IsType<RmlCallbackTexture>(snapshot);
        }

        private static void PaintWithMask(RmlElementRenderContext draw, RmlCallbackTexture snapshot, RmlColor color) =>
            Assert.True(draw.TryDrawMaskedLayer(content => content.Draw(Quad(0, 0, 64, 64, color), Indices),
                alpha => Assert.True(alpha.DrawWithTexture(snapshot, FullQuad, Indices))));

        private static RmlVertex[] Quad(float left, float top, float right, float bottom, RmlColor color) =>
        [
            new(new(left, top), color, new(0, 0)),
            new(new(right, top), color, new(1, 0)),
            new(new(right, bottom), color, new(1, 1)),
            new(new(left, bottom), color, new(0, 1))
        ];

        public void Dispose()
        {
            First?.Dispose();
            Second?.Dispose();
        }
    }
}
