using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using RmlUiSharp.Direct3D12;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace RmlUiSharp.Direct3D12.Tests;

[Collection("Direct3D12 WARP")]
public class Direct3D12RendererTests
{
    [Fact]
    public void SecondaryRendererCannotRetireWhileRecording()
    {
        if (OperatingSystem.IsWindows()) CheckRetirementWhileRecording();
        else Assert.Skip("Direct3D 12 requires Windows.");
    }

    [SupportedOSPlatform("windows")]
    private static void CheckRetirementWhileRecording()
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory4>();
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter>();
        using var device = D3D12.D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_11_0);
        using var queue = device.CreateCommandQueue(new CommandQueueDescription(CommandListType.Direct));
        using var allocator = device.CreateCommandAllocator(CommandListType.Direct);
        using var list = device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, allocator, null);
        using var fence = device.CreateFence(0, FenceFlags.None);
        using var renderer = new Direct3D12Renderer(device, Format.R8G8B8A8_UNorm);
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("d3d12-retirement", 32, 32, renderer);

        renderer.BeginFrame(list, 32, 32, 1, 0);
        context.Dispose();
        var retiredDuringRecording = ui.TryReleaseRenderer(renderer);
        renderer.EndFrame();
        list.Close();
        queue.ExecuteCommandList(list);
        queue.Signal(fence, 1).CheckError();
        using var ready = new AutoResetEvent(false);
        fence.SetEventOnCompletion(1, ready).CheckError();
        Assert.True(ready.WaitOne(TimeSpan.FromSeconds(15)), "WARP fence timed out.");
        renderer.Collect(fence.CompletedValue);

        Assert.False(retiredDuringRecording);
        Assert.True(ui.TryReleaseRenderer(renderer));
    }

    [Fact]
    public void WarpRendersTexturedAndUntexturedTrianglesWithScissorAndTransform()
    {
        if (OperatingSystem.IsWindows()) RunWarp();
        else Assert.Skip("Direct3D 12 requires Windows.");
    }

    [SupportedOSPlatform("windows")]
    private static unsafe void RunWarp()
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory4>();
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter>();
        using var device = D3D12.D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_11_0);
        using var queue = device.CreateCommandQueue(new CommandQueueDescription(CommandListType.Direct));
        using var allocator = device.CreateCommandAllocator(CommandListType.Direct);
        using var list = device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, allocator, null);
        using var fence = device.CreateFence(0, FenceFlags.None);
        using var target = device.CreateCommittedResource(HeapType.Default,
            ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, 96, 16, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget), ResourceStates.RenderTarget);
        using var stencil = device.CreateCommittedResource(HeapType.Default,
            ResourceDescription.Texture2D(Format.D24_UNorm_S8_UInt, 96, 16, 1, 1, 1, 0, ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite);
        using var stencilHeap = device.CreateDescriptorHeap(new DescriptorHeapDescription { Type = DescriptorHeapType.DepthStencilView, DescriptorCount = 1 });
        var dsv = stencilHeap.GetCPUDescriptorHandleForHeapStart();
        device.CreateDepthStencilView(stencil, null, dsv);
        var heapDescription = new DescriptorHeapDescription { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 };
        using var heap = device.CreateDescriptorHeap(heapDescription);
        var rtv = heap.GetCPUDescriptorHandleForHeapStart();
        device.CreateRenderTargetView(target, null, rtv);
        list.OMSetRenderTargets(rtv);
        list.ClearRenderTargetView(rtv, new Color4(0, 0, 0, 0));
        using var renderer = new Direct3D12Renderer(device, Format.R8G8B8A8_UNorm);
        Assert.Equal(RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform | RmlRendererCapabilities.Shaders, renderer.Capabilities);
        renderer.BeginFrame(list, 16, 16, 1, 0);
        RmlVertex[] quad = [new(new(0, 0), new(128, 0, 0, 128), new(0, 0)), new(new(8, 0), new(128, 0, 0, 128), new(1, 0)), new(new(8, 8), new(128, 0, 0, 128), new(1, 1)), new(new(0, 8), new(128, 0, 0, 128), new(0, 1))];
        int[] indices = [0, 1, 2, 0, 2, 3];
        renderer.SetScissor(new RmlClip(2, 2, 4, 4));
        renderer.Draw(quad, indices, Vector2.Zero, 0);
        renderer.Draw(quad, indices, Vector2.Zero, 0);
        renderer.SetScissor(null);
        renderer.SetTransform(Matrix4x4.CreateTranslation(8, 0, 0));
        var file = Path.GetTempFileName();
        nuint texture;
        try
        {
            byte[] tga = [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 24, 0, 0, 255, 0];
            File.WriteAllBytes(file, tga[..^1]);
            Assert.Equal(default, renderer.LoadTexture(file));
            File.WriteAllBytes(file, tga);
            texture = renderer.LoadTexture(file).Handle;
            Assert.NotEqual((nuint)0, texture);
        }
        finally { File.Delete(file); }
        var whiteQuad = quad.Select(v => v with { Color = new RmlColor(255, 255, 255, 255) }).ToArray();
        renderer.Draw(whiteQuad, indices, Vector2.Zero, texture);
        renderer.ReleaseTexture(texture);
        renderer.EndFrame();
        list.OMSetRenderTargets(rtv, dsv);
        using var clipped = Direct3D12Renderer.CreateWithStencil(device, Format.R8G8B8A8_UNorm, Format.D24_UNorm_S8_UInt);
        Assert.True(clipped.Capabilities.HasFlag(RmlRendererCapabilities.ClipMask));
        Assert.Throws<ArgumentOutOfRangeException>(() => Direct3D12Renderer.CreateWithStencil(device, Format.R8G8B8A8_UNorm, Format.Unknown));
        Assert.Throws<ArgumentException>(() => clipped.BeginFrame(list, 64, 16, 1, 0));
        Assert.Throws<ArgumentException>(() => clipped.BeginFrame(list, 64, 16, 1, 0, default));
        Assert.Throws<InvalidOperationException>(() => clipped.EnableClipMask(true));
        clipped.BeginFrame(list, 96, 16, 1, 0, dsv);
        Assert.Throws<InvalidOperationException>(() => clipped.RenderToClipMask(RmlClipMaskOperation.Set, quad, indices, Vector2.Zero));
        clipped.EnableClipMask(true);
        Assert.Throws<InvalidOperationException>(() => clipped.RenderToClipMask(RmlClipMaskOperation.Intersect, quad, indices, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => clipped.RenderToClipMask((RmlClipMaskOperation)999, quad, indices, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => clipped.RenderToClipMask(RmlClipMaskOperation.Set, quad, [0, 1, 99], Vector2.Zero));
        Assert.Throws<ArgumentException>(() => clipped.RenderToClipMask(RmlClipMaskOperation.Set, quad, [0, 1], Vector2.Zero));
        DrawClipCases(clipped);
        DrawCreationCases(clipped);
        clipped.EndFrame();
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
        clipped.Collect(fence.CompletedValue);
        byte* data = readback.Map<byte>(0);
        try
        {
            int pitch = (int)footprints[0].Footprint.RowPitch;
            Assert.Equal(new byte[] { 192, 0, 0, 192 }, new ReadOnlySpan<byte>(data + 3 * pitch + 3 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 1 * pitch + 1 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 255, 0, 255 }, new ReadOnlySpan<byte>(data + 3 * pitch + 10 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, new ReadOnlySpan<byte>(data + 4 * pitch + 18 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 4 * pitch + 26 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 4 * pitch + 34 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 255, 0, 255 }, new ReadOnlySpan<byte>(data + 4 * pitch + 42 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 4 * pitch + 50 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 0, 255, 255 }, new ReadOnlySpan<byte>(data + 4 * pitch + 54 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, new ReadOnlySpan<byte>(data + 4 * pitch + 62 * 4, 4).ToArray());
            var firstCreation = new ReadOnlySpan<byte>(data + 4 * pitch + 68 * 4, 4).ToArray();
            var secondCreation = new ReadOnlySpan<byte>(data + 4 * pitch + 84 * 4, 4).ToArray();
            Assert.Equal((byte)255, firstCreation[3]);
            Assert.Equal((byte)255, secondCreation[3]);
            Assert.NotEqual(firstCreation, secondCreation);
        }
        finally { readback.Unmap(0); }
    }

    [SupportedOSPlatform("windows")]
    private static void DrawCreationCases(Direct3D12Renderer renderer)
    {
        var parameters = new RmlShaderParameters(false, default, default, default, default, 0, "creation", new Vector2(16, 16), []);
        var shader = renderer.CompileShader("shader", parameters);
        RmlColor white = new(255, 255, 255, 255);
        RmlVertex[] quad = [new(new(0, 0), white, new(0, 0)), new(new(16, 0), white, new(1, 0)),
            new(new(16, 16), white, new(1, 1)), new(new(0, 16), white, new(0, 1))];
        int[] indices = [0, 1, 2, 0, 2, 3];
        renderer.RenderShader(shader, quad, indices, new Vector2(64, 0), 0, 0);
        renderer.RenderShader(shader, quad, indices, new Vector2(80, 0), 0, 3.25);
        renderer.ReleaseShader(shader);
    }

    [SupportedOSPlatform("windows")]
    private static void DrawClipCases(Direct3D12Renderer renderer)
    {
        int[] indices = [0, 1, 2, 0, 2, 3];
        static RmlVertex[] Quad(float left, float right, RmlColor color) =>
            [new(new(left, 0), color), new(new(right, 0), color), new(new(right, 16), color), new(new(left, 16), color)];
        var mask = Quad(0, 8, new RmlColor(255, 255, 255));
        renderer.EnableClipMask(true);
        renderer.RenderToClipMask(RmlClipMaskOperation.Set, mask, indices, new Vector2(16, 0));
        renderer.Draw(Quad(0, 16, new RmlColor(255, 0, 0)), indices, new Vector2(16, 0), 0);
        renderer.RenderToClipMask(RmlClipMaskOperation.SetInverse, mask, indices, new Vector2(32, 0));
        renderer.Draw(Quad(0, 16, new RmlColor(0, 255, 0)), indices, new Vector2(32, 0), 0);
        renderer.RenderToClipMask(RmlClipMaskOperation.Set, Quad(0, 12, new RmlColor(255, 255, 255)), indices, new Vector2(48, 0));
        // Every covered pixel is rasterized twice, including pixels outside the initial mask.
        int[] overlapping = [0, 1, 2, 0, 2, 3, 0, 1, 2, 0, 2, 3];
        renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, Quad(4, 16, new RmlColor(255, 255, 255)), overlapping, new Vector2(48, 0));
        renderer.Draw(Quad(0, 16, new RmlColor(0, 0, 255)), indices, new Vector2(48, 0), 0);
        renderer.EnableClipMask(false);
    }

    [Fact]
    public void PublicSurfaceValidatesArgumentsAndFenceLifetime()
    {
        if (OperatingSystem.IsWindows()) RunPublicSurface();
        else Assert.Skip("Direct3D 12 requires Windows.");
    }

    [SupportedOSPlatform("windows")]
    private static void RunPublicSurface()
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory4>();
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter>();
        using var device = D3D12.D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_11_0);
        Assert.Throws<ArgumentNullException>(() => new Direct3D12Renderer(null!, Format.R8G8B8A8_UNorm));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Direct3D12Renderer(device, Format.R8G8B8A8_UNorm, 0));
        using var queue = device.CreateCommandQueue(new CommandQueueDescription(CommandListType.Direct));
        using var allocator = device.CreateCommandAllocator(CommandListType.Direct);
        using var list = device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, allocator, null);
        using var fence = device.CreateFence(0, FenceFlags.None);
        using (var withLoader = new Direct3D12Renderer(device, Format.R8G8B8A8_UNorm, textureLoader: source =>
            source == "found" ? (new byte[] { 1, 2, 3, 4 }, 1, 1) : null))
        {
            Assert.Equal(default, withLoader.LoadTexture("missing"));
            var loaded = withLoader.LoadTexture("found");
            Assert.NotEqual((nuint)0, loaded.Handle);
            Assert.Equal(1, loaded.Width);
            Assert.Equal(1, loaded.Height);
            withLoader.ReleaseTexture(loaded.Handle);
        }
        var renderer = new Direct3D12Renderer(device, Format.R8G8B8A8_UNorm);
        Assert.Equal(default, renderer.LoadTexture("missing.png"));
        Assert.Throws<ArgumentNullException>(() => renderer.LoadTexture(null!));
        Assert.Throws<ArgumentException>(() => renderer.GenerateTexture([1, 2, 3], 1, 1));
        Assert.Throws<ArgumentException>(() => renderer.GenerateTexture([], int.MaxValue, int.MaxValue));
        Assert.Throws<InvalidOperationException>(() => renderer.EndFrame());
        Assert.Throws<InvalidOperationException>(() => renderer.Draw([], [], Vector2.Zero, 0));
        Assert.Throws<ArgumentNullException>(() => renderer.BeginFrame(null!, 1, 1, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginFrame(list, 0, 1, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginFrame(list, 1, 1, 0, 0));
        renderer.BeginFrame(list, 1, 1, 1, 0);
        Assert.Throws<InvalidOperationException>(() => renderer.BeginFrame(list, 1, 1, 2, 0));
        Assert.Throws<InvalidOperationException>(() => renderer.Dispose());
        RmlVertex[] vertices = [new(Vector2.Zero, new RmlColor())];
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Draw(vertices, [0, 0, 1], Vector2.Zero, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Draw([], [0, 0, 0], Vector2.Zero, 0));
        Assert.Throws<ArgumentException>(() => renderer.Draw(vertices, [0], Vector2.Zero, 0));
        Assert.Throws<ArgumentException>(() => renderer.Draw(vertices, [0, 0, 0], Vector2.Zero, 99));
        renderer.SetScissor(new RmlClip(-1, -1, 0, 0));
        renderer.SetTransform(Matrix4x4.Identity);
        var texture = renderer.GenerateTexture([255, 255, 255, 255], 1, 1);
        renderer.ReleaseTexture(texture);
        renderer.ReleaseTexture(texture);
        renderer.EndFrame();
        Assert.Throws<InvalidOperationException>(() => renderer.Dispose());
        list.Close();
        queue.ExecuteCommandList(list);
        queue.Signal(fence, 1).CheckError();
        using var ready = new AutoResetEvent(false);
        fence.SetEventOnCompletion(1, ready).CheckError();
        Assert.True(ready.WaitOne(TimeSpan.FromSeconds(15)));
        renderer.Collect(fence.CompletedValue);
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.Collect(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginFrame(list, 1, 1, 1, 1));
        renderer.Dispose();
        renderer.Dispose();
        Assert.Throws<ObjectDisposedException>(() => renderer.SetScissor(null));
        Assert.Throws<ObjectDisposedException>(() => renderer.SetTransform(Matrix4x4.Identity));
        Assert.Throws<ObjectDisposedException>(() => renderer.LoadTexture("x"));
        Assert.Throws<ObjectDisposedException>(() => renderer.GenerateTexture([], 0, 0));
        Assert.Throws<ObjectDisposedException>(() => renderer.ReleaseTexture(0));
        Assert.Throws<ObjectDisposedException>(() => renderer.Collect(1));
        Assert.Throws<ObjectDisposedException>(() => renderer.EndFrame());
        Assert.Throws<ObjectDisposedException>(() => renderer.BeginFrame(list, 1, 1, 2, 1));
        Assert.Throws<ObjectDisposedException>(() => renderer.Draw([], [], Vector2.Zero, 0));
    }
}
