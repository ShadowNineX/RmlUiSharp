using System.Numerics;
using System.Runtime.Versioning;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace RmlUiSharp.Direct3D12.Tests;

[Collection("Direct3D12 WARP")]
public sealed class RmlContextRenderingTests
{
    [Fact]
    public void ContextRendersClippingTransformsTextAndGradientsIntoWarpTarget()
    {
        if (OperatingSystem.IsWindows()) RenderContext();
        else Assert.Skip("Direct3D 12 requires Windows.");
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void RenderContext()
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory4>();
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter>();
        using var device = D3D12.D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_11_0);
        using var queue = device.CreateCommandQueue(new CommandQueueDescription(CommandListType.Direct));
        using var allocator = device.CreateCommandAllocator(CommandListType.Direct);
        using var list = device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, allocator, null);
        using var fence = device.CreateFence(0, FenceFlags.None);
        using var target = device.CreateCommittedResource(HeapType.Default,
            ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, 96, 48, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget), ResourceStates.RenderTarget);
        using var stencil = device.CreateCommittedResource(HeapType.Default,
            ResourceDescription.Texture2D(Format.D24_UNorm_S8_UInt, 96, 48, 1, 1, 1, 0, ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite);
        using var stencilHeap = device.CreateDescriptorHeap(new DescriptorHeapDescription { Type = DescriptorHeapType.DepthStencilView, DescriptorCount = 1 });
        var dsv = stencilHeap.GetCPUDescriptorHandleForHeapStart();
        device.CreateDepthStencilView(stencil, null, dsv);
        var heapDescription = new DescriptorHeapDescription { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 };
        using var heap = device.CreateDescriptorHeap(heapDescription);
        var rtv = heap.GetCPUDescriptorHandleForHeapStart();
        device.CreateRenderTargetView(target, null, rtv);
        list.OMSetRenderTargets(rtv, dsv);
        list.ClearRenderTargetView(rtv, new Color4(0, 0, 0, 0));
        var renderer = Direct3D12Renderer.CreateWithStencil(device, Format.R8G8B8A8_UNorm, Format.D24_UNorm_S8_UInt, textureLoader: _ =>
            (new byte[] { 0, 255, 0, 255 }, 1, 1));
        var recorder = new RecordingRenderer(renderer);
        renderer.BeginFrame(list, 96, 48, 1, 0, dsv);
        using (var ui = RmlUi.CreateBuilder().WithSystemInterface(new FixedClock()).WithRenderer(recorder).Build())
        using (var context = ui.LoadFont(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"), "demo").CreateContext("d3d12-integration", 96, 48))
        using (var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body { margin: 0; padding: 0; }
              #clip { display: block; position: absolute; left: 2px; top: 2px; width: 8px; height: 8px; overflow: hidden; }
              #red { display: block; width: 16px; height: 8px; background-color: #ff0000; }
              #image { position: absolute; left: 16px; top: 2px; width: 8px; height: 8px; transform: translateX(8px); }
              #text { position: absolute; left: 2px; top: 16px; font-family: demo; font-size: 12px; color: white; }
              #rounded { position:absolute; left:72px; top:2px; width:16px; height:16px; border-radius:8px; overflow:hidden; }
              #round-inner { display:block; width:16px; height:16px; decorator:linear-gradient(to right, red, blue); }
              #creation-clip { position:absolute; left:48px; top:2px; width:16px; height:16px; border-radius:8px; overflow:hidden; }
              #creation { display:block; width:16px; height:16px; decorator:shader("creation"); }
              .gradient { position:absolute; top:32px; width:16px; height:16px; }
              #linear { left:0; decorator:linear-gradient(to right, #f008, #00f8); }
              #radial { left:16px; decorator:radial-gradient(circle closest-side, #f008, #00f8); }
              #conic { left:32px; decorator:conic-gradient(from 0deg, #f008, #00f8); }
              #repeat-linear { left:48px; decorator:repeating-linear-gradient(to right, #f008 0%, #00f8 25%, #f008 50%); }
              #repeat-radial { left:64px; decorator:repeating-radial-gradient(circle closest-side, #f008 0%, #00f8 25%, #f008 50%); }
              #repeat-conic { left:80px; decorator:repeating-conic-gradient(from 0deg, #f008 0deg, #00f8 90deg, #f008 180deg); }
            </style></head><body><div id="clip"><div id="red"></div></div><img id="image" src="green" /><div id="text">Hi</div><div id="rounded"><div id="round-inner"/></div><div id="creation-clip"><div id="creation"/></div>
            <div class="gradient" id="linear"/><div class="gradient" id="radial"/><div class="gradient" id="conic"/>
            <div class="gradient" id="repeat-linear"/><div class="gradient" id="repeat-radial"/><div class="gradient" id="repeat-conic"/></body></rml>
            """).Show())
        {
            context.Update().Render();
        }
        renderer.EndFrame();
        Assert.True(recorder.Loads > 0);
        Assert.True(recorder.TexturedDraws > 0);
        Assert.True(recorder.Generated > 0);
        Assert.True(recorder.Scissors > 0);
        Assert.True(recorder.Transforms > 0);
        Assert.True(recorder.ClipMasks > 0);
        Assert.Equal(3.25, recorder.CreationTime);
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
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, new ReadOnlySpan<byte>(data + 4 * pitch + 4 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 4 * pitch + 12 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 255, 0, 255 }, new ReadOnlySpan<byte>(data + 4 * pitch + 26 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 4 * pitch + 18 * 4, 4).ToArray());
            bool hasGlyphPixel = false;
            for (int y = 16; y < 32; y++)
                for (int x = 2; x < 20; x++)
                    hasGlyphPixel |= data[y * pitch + x * 4 + 3] != 0;
            Assert.True(hasGlyphPixel, "Expected visible glyph atlas pixels in the text area.");
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 2 * pitch + 72 * 4, 4).ToArray());
            Assert.Equal((byte)255, data[10 * pitch + 79 * 4 + 3]);
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 2 * pitch + 48 * 4, 4).ToArray());
            Assert.Equal((byte)255, data[10 * pitch + 55 * 4 + 3]);
            Assert.True(data[10 * pitch + 55 * 4] > 0);
            GradientRenderingTests.AssertGradientPixels(new ReadOnlySpan<byte>(data, checked((int)size)).ToArray(), pitch, 32);
        }
        finally { readback.Unmap(0); renderer.Dispose(); }
    }

    private sealed class FixedClock : IRmlSystemInterface
    {
        public double? GetElapsedTime() => 3.25;
    }

    [SupportedOSPlatform("windows")]
    private sealed class RecordingRenderer(Direct3D12Renderer inner) : IRmlRenderer
    {
        public int Loads, TexturedDraws, Generated, Scissors, Transforms, ClipMasks;
        public double CreationTime = double.NaN;
        private readonly HashSet<nuint> creationShaders = [];
        public RmlRendererCapabilities Capabilities => inner.Capabilities;
        public RmlTexture LoadTexture(string source) { Loads++; return inner.LoadTexture(source); }
        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height) { Generated++; return inner.GenerateTexture(pixels, width, height); }
        public void ReleaseTexture(nuint texture) => inner.ReleaseTexture(texture);
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (texture != 0) TexturedDraws++;
            inner.Draw(vertices, indices, translation, texture);
        }
        public void SetScissor(RmlClip? region) { if (region is not null) Scissors++; inner.SetScissor(region); }
        public void SetTransform(Matrix4x4 transform) { if (transform != Matrix4x4.Identity) Transforms++; inner.SetTransform(transform); }
        public void EnableClipMask(bool enable) => inner.EnableClipMask(enable);
        public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation)
        { ClipMasks++; inner.RenderToClipMask(operation, vertices, indices, translation); }
        public nuint CompileShader(string name, RmlShaderParameters parameters)
        {
            var handle = inner.CompileShader(name, parameters);
            if (name == "shader" && parameters.Value == "creation") creationShaders.Add(handle);
            return handle;
        }
        public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture, double elapsedTime = 0)
        {
            if (creationShaders.Contains(shader)) CreationTime = elapsedTime;
            inner.RenderShader(shader, vertices, indices, translation, texture, elapsedTime);
        }
        public void ReleaseShader(nuint shader) => inner.ReleaseShader(shader);
    }
}
