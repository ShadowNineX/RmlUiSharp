using System.Numerics;
using System.Runtime.Versioning;
using RmlUiSharp.Direct3D12;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace RmlUiSharp.Direct3D12.Tests;

[Collection("Direct3D12 WARP")]
public sealed class LayerRenderingTests
{
    private static readonly int[] Indices = [0, 1, 2, 0, 2, 3];

    private static RmlVertex[] Quad(float x, float y, float width, float height, RmlColor color) =>
    [
        new(new(x, y), color, new(0, 0)), new(new(x + width, y), color, new(1, 0)),
        new(new(x + width, y + height), color, new(1, 1)), new(new(x, y + height), color, new(0, 1))
    ];

    [Fact]
    public void WarpCompositesNestedLayersFiltersSnapshotsAndStencil()
    {
        if (OperatingSystem.IsWindows()) RunLayerPixels();
        else Assert.Skip("Direct3D 12 requires Windows.");
    }

    [SupportedOSPlatform("windows")]
    private static void RunLayerPixels()
    {
        Render(renderer =>
        {
            Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Layers));
            Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Filters));
            Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.ClipMask));
            Assert.Throws<InvalidOperationException>(() => renderer.PopLayer());
            var opacity = renderer.CompileFilter("opacity", new(.5f, 0, default, default));
            Assert.NotEqual((nuint)0, opacity);
            var outer = renderer.PushLayer();
            var inner = renderer.PushLayer();
            Assert.NotEqual((nuint)0, outer);
            Assert.NotEqual(outer, inner);
            renderer.Draw(Quad(0, 0, 16, 16, new(255, 0, 0)), Indices, default, 0);
            renderer.CompositeLayers(inner, outer, RmlBlendMode.Replace, [opacity]);
            renderer.PopLayer();
            renderer.SetScissor(new(4, 4, 8, 8));
            renderer.CompositeLayers(outer, 0, RmlBlendMode.Blend, []);
            renderer.SetScissor(null);
            renderer.PopLayer();
            renderer.ReleaseFilter(opacity);

            var layer = renderer.PushLayer();
            Assert.Throws<ArgumentException>(() => renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [nuint.MaxValue]));
            renderer.Draw(Quad(20, 0, 8, 8, new(0, 255, 0)), Indices, default, 0);
            Assert.Equal((nuint)0, renderer.SaveLayerAsTexture());
            renderer.SetScissor(new(20, 0, 8, 8));
            var texture = renderer.SaveLayerAsTexture();
            Assert.NotEqual((nuint)0, texture);
            renderer.SetScissor(null);
            renderer.PopLayer();
            renderer.Draw(Quad(32, 0, 8, 8, new(255, 255, 255)), Indices, default, texture);
            renderer.ReleaseTexture(texture);

            var self = renderer.PushLayer();
            renderer.Draw(Quad(0, 20, 8, 8, new(255, 0, 0)), Indices, default, 0);
            var selfOpacity = renderer.CompileFilter("opacity", new(.5f, 0, default, default));
            renderer.CompositeLayers(self, self, RmlBlendMode.Replace, [selfOpacity]);
            renderer.SetScissor(new(0, 20, 8, 8));
            renderer.CompositeLayers(self, 0, RmlBlendMode.Replace, []);
            renderer.SetScissor(null);
            renderer.PopLayer();
            renderer.ReleaseFilter(selfOpacity);

            renderer.PushLayer();
            renderer.Draw(Quad(16, 20, 4, 8, new(128, 128, 128, 128)), Indices, default, 0);
            var mask = renderer.SaveLayerAsMaskImage();
            Assert.NotEqual((nuint)0, mask);
            renderer.PopLayer();
            var masked = renderer.PushLayer();
            renderer.Draw(Quad(16, 20, 8, 8, new(255, 0, 0)), Indices, default, 0);
            renderer.SetScissor(new(16, 20, 8, 8));
            renderer.CompositeLayers(masked, 0, RmlBlendMode.Replace, [mask]);
            renderer.SetScissor(null);
            renderer.PopLayer();
            renderer.ReleaseFilter(mask);

            var clipped = renderer.PushLayer();
            renderer.Draw(Quad(48, 0, 16, 16, new(0, 0, 255)), Indices, default, 0);
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, Quad(52, 4, 8, 8, new(255, 255, 255)), Indices, default);
            renderer.CompositeLayers(clipped, 0, RmlBlendMode.Replace, []);
            renderer.EnableClipMask(false);
            renderer.PopLayer();
        }, pixel =>
        {
            var red = pixel(6, 6);
            Assert.InRange(red[0], (byte)126, (byte)129);
            Assert.InRange(red[3], (byte)126, (byte)129);
            Assert.Equal(new byte[4], pixel(2, 2));
            Assert.Equal(new byte[] { 0, 255, 0, 255 }, pixel(35, 3));
            Assert.Equal(new byte[4], pixel(42, 3));
            Assert.Equal(new byte[] { 0, 0, 255, 255 }, pixel(54, 6));
            Assert.Equal(new byte[4], pixel(49, 2));
            Assert.InRange(pixel(3, 23)[3], (byte)126, (byte)129);
            Assert.InRange(pixel(17, 23)[3], (byte)126, (byte)129);
            Assert.Equal(new byte[4], pixel(22, 23));
        });
    }

    [Fact]
    public void WarpFiltersRealRcssDocument()
    {
        if (OperatingSystem.IsWindows()) RunDocument();
        else Assert.Skip("Direct3D 12 requires Windows.");
    }

    [Fact]
    public void WarpAppliesColorBlurAndDropShadowFilters()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("Direct3D 12 requires Windows."); return; }
        RunFilters();
    }

    [SupportedOSPlatform("windows")]
    private static void RunFilters()
    {
        Render(renderer =>
        {
            void DrawFiltered(int left, RmlVertex[] vertices, string name, RmlFilterParameters parameters)
            {
                var layer = renderer.PushLayer();
                renderer.Draw(vertices, Indices, default, 0);
                var filter = renderer.CompileFilter(name, parameters);
                Assert.NotEqual((nuint)0, filter);
                renderer.SetScissor(new(left, 0, 16, 16));
                renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [filter]);
                renderer.SetScissor(null);
                renderer.PopLayer();
                renderer.ReleaseFilter(filter);
            }
            DrawFiltered(0, Quad(0, 0, 16, 16, new(64, 0, 0, 128)), "brightness", new(4, 0, default, default));
            DrawFiltered(16, Quad(20, 4, 4, 4, new(255, 255, 255)), "blur", new(0, 1, default, default));
            DrawFiltered(32, Quad(34, 4, 4, 4, new(255, 0, 0)), "drop-shadow", new(0, 0, new(0, 0, 255, 255), new(5, 0)));
            DrawFiltered(48, Quad(48, 0, 16, 16, new(0, 255, 0)), "invert", new(1, 0, default, default));
        }, pixel =>
        {
            Assert.Equal(new byte[] { 255, 0, 0, 128 }, pixel(4, 4));
            Assert.InRange(pixel(21, 5)[3], (byte)180, (byte)255);
            Assert.InRange(pixel(19, 5)[3], (byte)1, (byte)100);
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, pixel(35, 5));
            Assert.Equal(new byte[] { 0, 0, 255, 255 }, pixel(40, 5));
            Assert.Equal(new byte[] { 255, 0, 255, 255 }, pixel(52, 4));
        });
    }

    [Fact]
    public void WarpMatchesColorMatrixFilterValues()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("Direct3D 12 requires Windows."); return; }
        RunColorMatrices();
    }

    [Fact]
    public void WarpReusesIntermediatesAcrossRepeatedComposites()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("Direct3D 12 requires Windows."); return; }
        RunRepeatedComposites();
    }

    [SupportedOSPlatform("windows")]
    private static void RunRepeatedComposites()
    {
        Render(renderer =>
        {
            var opacity = renderer.CompileFilter("opacity", new(.5f, 0, default, default));
            var blur = renderer.CompileFilter("blur", new(0, 1, default, default));
            for (int i = 0; i < 48; i++)
            {
                var layer = renderer.PushLayer();
                var color = i == 47 ? new RmlColor(0, 0, 255) : new RmlColor(255, 0, 0);
                renderer.Draw(Quad(0, 0, 16, 16, color), Indices, default, 0);
                renderer.SetScissor(new(0, 0, 16, 16));
                renderer.CompositeLayers(layer, layer, RmlBlendMode.Replace, [opacity, blur]);
                renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, []);
                renderer.SetScissor(null);
                renderer.PopLayer();
            }
            renderer.ReleaseFilter(opacity);
            renderer.ReleaseFilter(blur);
        }, pixel =>
        {
            var color = pixel(8, 8);
            Assert.Equal((byte)0, color[0]);
            Assert.InRange(color[2], (byte)126, (byte)129);
            Assert.InRange(color[3], (byte)126, (byte)129);
            Assert.Equal(new byte[4], pixel(20, 8));
        });
    }

    [SupportedOSPlatform("windows")]
    private static void RunColorMatrices()
    {
        Render(renderer =>
        {
            (string Name, float Value)[] cases = [("contrast", 0), ("grayscale", 1), ("sepia", 1), ("saturate", 0), ("hue-rotate", 0)];
            for (int i = 0; i < cases.Length; i++)
            {
                int left = i * 12;
                var layer = renderer.PushLayer();
                renderer.Draw(Quad(left, 0, 12, 12, new(128, 64, 32, 128)), Indices, default, 0);
                var filter = renderer.CompileFilter(cases[i].Name, new(cases[i].Value, 0, default, default));
                Assert.NotEqual((nuint)0, filter);
                renderer.SetScissor(new(left, 0, 12, 12));
                renderer.CompositeLayers(layer, 0, RmlBlendMode.Replace, [filter]);
                renderer.SetScissor(null);
                renderer.PopLayer();
                renderer.ReleaseFilter(filter);
            }
        }, pixel =>
        {
            void Near(int x, int r, int g, int b)
            {
                var color = pixel(x, 4);
                Assert.InRange((int)color[0], r - 2, r + 2);
                Assert.InRange((int)color[1], g - 2, g + 2);
                Assert.InRange((int)color[2], b - 2, b + 2);
                Assert.Equal((byte)128, color[3]);
            }
            Near(4, 64, 64, 64);
            Near(16, 75, 75, 75);
            Near(28, 106, 94, 73);
            Near(40, 75, 75, 75);
            Near(52, 128, 64, 32);
        });
    }

    [SupportedOSPlatform("windows")]
    private static void RunDocument()
    {
        Render(renderer =>
        {
            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            using var context = ui.CreateContext("d3d12-layer-rcss", 64, 32);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>body { margin:0; } #box { display:block; width:16px; height:16px;
                background-color:red; filter:opacity(0.5); }</style></head><body><div id="box"/></body></rml>
                """).Show();
            context.Update().Render();
        }, pixel =>
        {
            var color = pixel(8, 8);
            Assert.InRange(color[0], (byte)125, (byte)130);
            Assert.InRange(color[3], (byte)125, (byte)130);
            Assert.Equal(new byte[4], pixel(20, 8));
        });
    }

    [Fact]
    public void LayerCommandsRejectInvalidSequences()
    {
        if (OperatingSystem.IsWindows()) CheckErrors();
        else Assert.Skip("Direct3D 12 requires Windows.");
    }

    [SupportedOSPlatform("windows")]
    private static void CheckErrors()
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory4>();
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter>();
        using var device = D3D12.D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_11_0);
        using var renderer = Direct3D12Renderer.CreateWithLayers(device, Format.R8G8B8A8_UNorm);
        Assert.Equal((nuint)0, renderer.CompileFilter("not-a-filter", default));
        Assert.Throws<InvalidOperationException>(() => renderer.PushLayer());
        Assert.Throws<InvalidOperationException>(() => renderer.PopLayer());
        Assert.Throws<InvalidOperationException>(() => renderer.SaveLayerAsTexture());
        Assert.Throws<InvalidOperationException>(() => renderer.SaveLayerAsMaskImage());
        Assert.Throws<InvalidOperationException>(() => renderer.CompositeLayers(0, 0, RmlBlendMode.Replace, []));
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void Render(Action<Direct3D12Renderer> draw, Action<Func<int, int, byte[]>> verify)
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory4>();
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter>();
        using var device = D3D12.D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_11_0);
        using var queue = device.CreateCommandQueue(new CommandQueueDescription(CommandListType.Direct));
        using var allocator = device.CreateCommandAllocator(CommandListType.Direct);
        using var list = device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, allocator, null);
        using var fence = device.CreateFence(0, FenceFlags.None);
        using var target = device.CreateCommittedResource(HeapType.Default,
            ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, 64, 32, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget), ResourceStates.RenderTarget);
        using var stencil = device.CreateCommittedResource(HeapType.Default,
            ResourceDescription.Texture2D(Format.D24_UNorm_S8_UInt, 64, 32, 1, 1, 1, 0, ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite);
        using var targetHeap = device.CreateDescriptorHeap(new DescriptorHeapDescription { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 });
        using var stencilHeap = device.CreateDescriptorHeap(new DescriptorHeapDescription { Type = DescriptorHeapType.DepthStencilView, DescriptorCount = 1 });
        var rtv = targetHeap.GetCPUDescriptorHandleForHeapStart();
        var dsv = stencilHeap.GetCPUDescriptorHandleForHeapStart();
        device.CreateRenderTargetView(target, null, rtv);
        device.CreateDepthStencilView(stencil, null, dsv);
        list.OMSetRenderTargets(rtv, dsv);
        list.ClearRenderTargetView(rtv, new Color4(0, 0, 0, 0));
        using var renderer = Direct3D12Renderer.CreateWithLayers(device, Format.R8G8B8A8_UNorm, Format.D24_UNorm_S8_UInt);
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginLayerFrame(list, 16385, 32, 1, 0, rtv, dsv));
        Assert.Throws<ArgumentException>(() => renderer.BeginLayerFrame(list, 64, 32, 1, 0, rtv));
        renderer.BeginLayerFrame(list, 64, 32, 1, 0, rtv, dsv);
        renderer.EnableClipMask(true);
        Assert.Throws<InvalidOperationException>(() => renderer.CompositeLayers(0, 0, RmlBlendMode.Replace, []));
        renderer.EnableClipMask(false);
        draw(renderer);
        renderer.EndFrame();
        list.ResourceBarrierTransition(target, ResourceStates.RenderTarget, ResourceStates.CopySource);
        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(target.Description, 0, 1, 0, footprints, new uint[1], new ulong[1], out ulong size);
        using var readback = device.CreateCommittedResource(HeapType.Readback, ResourceDescription.Buffer(size), ResourceStates.CopyDest);
        list.CopyTextureRegion(new TextureCopyLocation(readback, footprints[0]), 0, 0, 0, new TextureCopyLocation(target, 0), null);
        list.Close();
        queue.ExecuteCommandList(list);
        queue.Signal(fence, 1).CheckError();
        using var ready = new AutoResetEvent(false);
        fence.SetEventOnCompletion(1, ready).CheckError();
        Assert.True(ready.WaitOne(TimeSpan.FromSeconds(15)), "WARP fence timed out.");
        renderer.Collect(fence.CompletedValue);
        byte* data = readback.Map<byte>(0);
        try
        {
            int pitch = (int)footprints[0].Footprint.RowPitch;
            var pixels = new ReadOnlySpan<byte>(data, checked(pitch * 32)).ToArray();
            verify((x, y) => pixels[(y * pitch + x * 4)..(y * pitch + x * 4 + 4)]);
        }
        finally { readback.Unmap(0); }
    }
}
