namespace RmlUiSharp.Vulkan.Tests;

[Collection("Vulkan")]
public sealed class VulkanLayerTests
{
    private static readonly int[] Indices = [0, 1, 2, 0, 2, 3];

    private static RmlVertex[] Quad(float x, float y, float width, float height, RmlColor color) =>
    [
        new(new(x, y), color, new(0, 0)), new(new(x + width, y), color, new(1, 0)),
        new(new(x + width, y + height), color, new(1, 1)), new(new(x, y + height), color, new(0, 1))
    ];

    private static byte[] Pixel(byte[] pixels, int x, int y) => pixels.AsSpan((y * 32 + x) * 4, 4).ToArray();

    [Fact]
    public void NestedLayersBlendPremultipliedPixelsAndRespectScissor()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Layers));
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Filters));
        var red = Quad(0, 0, 32, 32, new(255, 0, 0));
        var blue = Quad(0, 0, 16, 16, new(0, 0, 128, 128));
        var pixels = host.Submit(frame, () =>
        {
            renderer.Draw(red, Indices, default, 0);
            var outer = renderer.PushLayer();
            Assert.NotEqual((nuint)0, outer);
            var inner = renderer.PushLayer();
            Assert.NotEqual((nuint)0, inner);
            Assert.NotEqual(outer, inner);
            renderer.Draw(blue, Indices, default, 0);
            renderer.CompositeLayers(inner, outer, RmlBlendMode.Replace, []);
            renderer.PopLayer();
            renderer.SetScissor(new(4, 4, 8, 8));
            renderer.CompositeLayers(outer, 0, RmlBlendMode.Blend, []);
            renderer.SetScissor(null);
            renderer.PopLayer();
        });
        var inside = Pixel(pixels, 6, 6);
        Assert.InRange(inside[0], (byte)126, (byte)129);
        Assert.InRange(inside[2], (byte)126, (byte)129);
        Assert.Equal(255, inside[3]);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 2, 2));
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 14, 14));
    }

    [Fact]
    public void SelfReplaceAppliesFilterWithoutLosingSource()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var opacity = renderer.CompileFilter("opacity", new(.5f, 0, default, default));
        Assert.NotEqual((nuint)0, opacity);
        var pixels = host.Submit(frame, () =>
        {
            var layer = renderer.PushLayer();
            renderer.Draw(Quad(0, 0, 16, 16, new(255, 0, 0)), Indices, default, 0);
            renderer.CompositeLayers(layer, layer, RmlBlendMode.Replace, [opacity]);
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, []);
            renderer.PopLayer();
        });
        var color = Pixel(pixels, 6, 6);
        Assert.InRange(color[0], (byte)126, (byte)129);
        Assert.InRange(color[3], (byte)126, (byte)129);
        renderer.ReleaseFilter(opacity);
    }

    [Theory]
    [InlineData("opacity", 0.5f)]
    [InlineData("brightness", 0.5f)]
    [InlineData("brightness", 4f)]
    [InlineData("contrast", 0.5f)]
    [InlineData("invert", 1f)]
    [InlineData("grayscale", 1f)]
    [InlineData("sepia", 1f)]
    [InlineData("hue-rotate", 1.5707964f)]
    [InlineData("saturate", 0f)]
    public void ColorFiltersUseTheNativeColorMatrixAndAlpha(string name, float value)
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var filter = renderer.CompileFilter(name, new(value, 0, default, default));
        Assert.NotEqual((nuint)0, filter);
        var pixels = host.Submit(frame, () =>
        {
            var layer = renderer.PushLayer();
            renderer.Draw(Quad(0, 0, 16, 16, new(128, 64, 32, 128)), Indices, default, 0);
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [filter]);
            renderer.PopLayer();
        });
        var color = Pixel(pixels, 6, 6);
        Assert.NotEqual(new byte[] { 128, 64, 32, 128 }, color);
        Assert.InRange(color[3], (byte)1, (byte)128);
        if (name == "brightness")
            Assert.Equal(value > 1 ? new byte[] { 255, 255, 128, 128 } : [64, 32, 16, 128], color);
        else Assert.True(color[0] <= color[3] && color[1] <= color[3] && color[2] <= color[3]);
        if (name == "opacity") Assert.InRange(color[3], (byte)63, (byte)65);
        if (name is "grayscale" or "saturate")
        {
            Assert.InRange(Math.Abs(color[0] - color[1]), 0, 2);
            Assert.InRange(Math.Abs(color[1] - color[2]), 0, 2);
        }
        renderer.ReleaseFilter(filter);
    }

    [Theory]
    [InlineData("blur")]
    [InlineData("drop-shadow")]
    public void SpatialFiltersSpreadBeyondTheSource(string name)
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var filter = renderer.CompileFilter(name, new(0, 2, new(0, 0, 255, 255), new(5, 0)));
        Assert.NotEqual((nuint)0, filter);
        var pixels = host.Submit(frame, () =>
        {
            var layer = renderer.PushLayer();
            renderer.Draw(Quad(8, 8, 8, 8, new(255, 0, 0)), Indices, default, 0);
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [filter]);
            renderer.PopLayer();
        });
        Assert.True(Pixel(pixels, 18, 12)[3] > 0);
        Assert.True(Pixel(pixels, 12, 12)[3] > 0);
        renderer.ReleaseFilter(filter);
    }

    [Fact]
    public void MaskImageUsesCurrentLayerAndCanFilterAnotherLayer()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        nuint mask = 0;
        var pixels = host.Submit(frame, () =>
        {
            renderer.PushLayer();
            renderer.Draw(Quad(0, 0, 8, 16, new(128, 128, 128, 128)), Indices, default, 0);
            mask = renderer.SaveLayerAsMaskImage();
            Assert.NotEqual((nuint)0, mask);
            renderer.PopLayer();
            var source = renderer.PushLayer();
            renderer.Draw(Quad(0, 0, 16, 16, new(255, 0, 0)), Indices, default, 0);
            renderer.CompositeLayers(source, 0, RmlBlendMode.Replace, [mask]);
            renderer.PopLayer();
            renderer.ReleaseFilter(mask);
        });
        Assert.InRange(Pixel(pixels, 4, 4)[3], (byte)126, (byte)129);
        Assert.Equal(new byte[4], Pixel(pixels, 12, 4));
    }

    [Fact]
    public void CroppedTextureSurvivesReleaseBeforeBothFrameSlotsSubmit()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var first = renderer.CreateFrame();
        using var second = renderer.CreateFrame();
        nuint saved = 0;
        var (_, pixels) = host.SubmitPair(first, second, () =>
        {
            var layer = renderer.PushLayer();
            renderer.Draw(Quad(4, 4, 8, 8, new(255, 0, 0)), Indices, default, 0);
            Assert.Equal((nuint)0, renderer.SaveLayerAsTexture());
            renderer.SetScissor(new(4, 4, 8, 8));
            saved = renderer.SaveLayerAsTexture();
            Assert.NotEqual((nuint)0, saved);
            renderer.SetScissor(null);
            renderer.PopLayer();
        }, () =>
        {
            renderer.Draw(Quad(0, 0, 8, 8, new(255, 255, 255)), Indices, default, saved);
            renderer.ReleaseTexture(saved);
        });
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 3, 3));
        Assert.Equal(new byte[4], Pixel(pixels, 10, 3));
    }

    [Fact]
    public void StencilClipsLayerComposites()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var pixels = host.Submit(frame, () =>
        {
            var layer = renderer.PushLayer();
            renderer.Draw(Quad(0, 0, 16, 16, new(255, 0, 0)), Indices, default, 0);
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, Quad(4, 4, 8, 8, new(255, 255, 255)), Indices, default);
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, []);
            renderer.EnableClipMask(false);
            renderer.PopLayer();
        });
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 6, 6));
        Assert.Equal(new byte[4], Pixel(pixels, 2, 2));
    }

    [Fact]
    public void RcssFiltersRenderThroughNativeContext()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("layer-rcss", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; } #box { display:block; width:16px; height:16px;
            background-color:red; filter:opacity(0.5); }</style></head><body><div id="box"/></body></rml>
            """).Show();
        context.Update();
        var pixels = host.Submit(frame, () => context.Render());
        Assert.InRange(Pixel(pixels, 8, 8)[0], (byte)125, (byte)130);
        Assert.InRange(Pixel(pixels, 8, 8)[3], (byte)125, (byte)130);
        Assert.Equal(new byte[4], Pixel(pixels, 20, 8));
    }

    [Fact]
    public void InvalidSequencesAndUnknownFiltersFailAndNextFrameRecovers()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        Assert.Equal((nuint)0, renderer.CompileFilter("unsupported", default));
        Assert.Throws<InvalidOperationException>(() => renderer.PushLayer());
        Assert.Throws<InvalidOperationException>(() => renderer.PopLayer());
        Assert.Throws<InvalidOperationException>(() => renderer.SaveLayerAsTexture());
        Assert.Throws<InvalidOperationException>(() => renderer.SaveLayerAsMaskImage());
        Assert.Throws<InvalidOperationException>(() => renderer.CompositeLayers(0, 0, RmlBlendMode.Replace, []));
        Assert.Throws<ArgumentException>(() => host.Submit(frame, () =>
        {
            var layer = renderer.PushLayer();
            renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [nuint.MaxValue]);
        }));
        Assert.Throws<InvalidOperationException>(() => host.Submit(frame, () => renderer.PopLayer()));
        Assert.Throws<InvalidOperationException>(() => host.Submit(frame, () => renderer.PushLayer()));
        var pixels = host.Submit(frame, () => renderer.Draw(Quad(0, 0, 8, 8, new(255, 0, 0)), Indices, default, 0));
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 2, 2));
    }

    [Fact]
    public void ReusesAndResizesLayerPoolWithoutLeakingPreviousPixels()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var invert = renderer.CompileFilter("invert", new(1, 0, default, default));
        var dim = renderer.CompileFilter("brightness", new(.5f, 0, default, default));
        var noBlur = renderer.CompileFilter("blur", default);
        foreach (var size in new[] { 32, 32, 16, 32 })
        {
            var pixels = host.Submit(frame, () =>
            {
                var layer = renderer.PushLayer();
                renderer.Draw(Quad(0, 0, size, size, new(255, 0, 0)), Indices, default, 0);
                renderer.CompositeLayers(layer, layer, RmlBlendMode.Replace, []);
                renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [invert, dim, noBlur]);
                renderer.PopLayer();
                var blank = renderer.PushLayer();
                renderer.SetScissor(new(-2, -2, 6, 6));
                renderer.CompositeLayers(blank, 0, RmlBlendMode.Replace, []);
                renderer.SetScissor(null);
                renderer.PopLayer();
            }, size, size);
            Assert.Equal(new byte[4], Pixel(pixels, 2, 2));
            var color = Pixel(pixels, 8, 8);
            Assert.Equal(0, color[0]);
            Assert.InRange(color[1], (byte)127, (byte)128);
            Assert.Equal(color[1], color[2]);
            Assert.Equal(255, color[3]);
            if (size == 16) Assert.Equal(new byte[4], Pixel(pixels, 20, 20));
        }
        renderer.ReleaseFilter(invert);
        renderer.ReleaseFilter(dim);
        renderer.ReleaseFilter(noBlur);
    }

    [Fact]
    public void AbortedCaptureInvalidatesNewSnapshotsAndKeepsEarlierOnes()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var quad = Quad(0, 0, 8, 8, new(255, 255, 255));
        nuint saved = 0, aborted = 0, mask = 0;
        host.Submit(frame, () =>
        {
            renderer.Draw(quad, Indices, default, 0);
            renderer.SetScissor(new(0, 0, 8, 8));
            saved = renderer.SaveLayerAsTexture();
            renderer.SetScissor(null);
        });
        Assert.Throws<InvalidOperationException>(() => host.Submit(frame, () =>
        {
            renderer.SetScissor(new(1, 1, 5, 5));
            aborted = renderer.SaveLayerAsTexture();
            renderer.SetScissor(null);
            mask = renderer.SaveLayerAsMaskImage();
            renderer.PushLayer();
        }));
        Assert.NotEqual((nuint)0, mask);
        Assert.NotEqual((nuint)0, aborted);
        Assert.Throws<InvalidOperationException>(frame.RecordDraws);
        var pixels = host.Submit(frame, () =>
        {
            Assert.Throws<ArgumentException>(() => renderer.Draw(quad, Indices, default, aborted));
            Assert.Throws<ArgumentException>(() => renderer.CompositeLayers(0, 0, RmlBlendMode.Blend, [mask]));
            renderer.Draw(quad, Indices, default, saved);
            renderer.ReleaseTexture(saved);
        });
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(pixels, 6, 6));
    }

    [Fact]
    public void RejectsInvalidParametersAndIgnoresEmptyScissors()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        Assert.Throws<ArgumentNullException>(() => renderer.CompileFilter(null!, default));
        Assert.Equal((nuint)0, renderer.CompileFilter("opacity", new(float.NaN, 0, default, default)));
        Assert.Equal((nuint)0, renderer.CompileFilter("blur", new(0, -1, default, default)));
        Assert.Equal((nuint)0, renderer.CompileFilter("drop-shadow", new(0, 1, default, new(float.PositiveInfinity, 0))));
        var pixels = host.Submit(frame, () =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.CompositeLayers(1, 0, RmlBlendMode.Replace, []));
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.CompositeLayers(0, 1, RmlBlendMode.Replace, []));
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.CompositeLayers(0, 0, (RmlBlendMode)99, []));
            renderer.SetScissor(new(int.MaxValue, 0, 15, 15));
            Assert.Equal((nuint)0, renderer.SaveLayerAsTexture());
            renderer.CompositeLayers(0, 0, RmlBlendMode.Blend, []);
            renderer.SetScissor(null);
        });
        Assert.Equal(new byte[32 * 32 * 4], pixels);
    }

    [Fact]
    public void RcssBoxShadowSurvivesItsProducingFrameSlot()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var second = renderer.CreateFrame();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("shadow", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
                body { margin: 0; }
                #box { display: block; width: 10px; height: 10px; background-color: #ff0000;
                       box-shadow: #0000ff 6px 0px 2px 0px; }
            </style></head><body><div id="box"/></body></rml>
            """).Show();
        context.Update();
        byte[] initial;
        using (var first = renderer.CreateFrame())
            initial = host.Submit(first, () => context.Render());
        var cached = host.Submit(second, () => context.Render());
        Assert.Equal(initial, cached);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(cached, 7, 5));
        Assert.InRange(Pixel(cached, 13, 5)[2], (byte)230, (byte)255);
        Assert.Equal(new byte[4], Pixel(cached, 21, 5));
    }
}
