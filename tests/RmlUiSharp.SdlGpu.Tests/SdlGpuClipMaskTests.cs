using System.Runtime.InteropServices;
using RmlUiSharp.SdlGpu;

namespace RmlUiSharp.SdlGpu.Tests;

public sealed partial class SdlGpuRendererTests
{
    private const int ReadbackPitch = 256;
    private static readonly byte[] Black = [0, 0, 0, 255];
    private static readonly byte[] Green = [0, 255, 0, 255];
    private static readonly byte[] Magenta = [255, 0, 255, 255];

    [Fact]
    public void StencilClipsNestedRmlGeometryAndResetsBetweenFrames() => WithGpuWindow(CheckStencilPixels);

    private static void CheckStencilPixels(nint device, nint window)
    {
        var renderer = SdlGpuRenderer.CreateWithClipMasks(device, window);
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.ClipMask));
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("sdl-clip-test", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #outer { position:absolute; left:4px; top:4px; width:24px; height:24px; border-radius:10px; overflow:hidden; }
            #inner { position:absolute; left:9px; top:1px; width:16px; height:20px; border-radius:4px; overflow:hidden; }
            #fill { display:block; width:32px; height:32px; background-color:#00ff00; }
            </style></head><body><div id="outer"><div id="inner"><div id="fill"/></div></div></body></rml>
            """).Show();

        byte[] clipped = RenderPixels(device, window, renderer, context, 32, 32);
        AssertPixel(clipped, 13, 5, Magenta); // Outside the inner curve, inside both boxes and the outer curve.
        AssertPixel(clipped, 25, 6, Magenta); // Outside the outer curve, inside both boxes and the inner curve.
        AssertPixel(clipped, 19, 10, Green);

        document["inner"].SetStyle("overflow", "visible");
        document["outer"].SetStyle("overflow", "visible");
        byte[] unclipped = RenderPixels(device, window, renderer, context, 28, 24);
        AssertPixel(unclipped, 13, 5, Green);
        AssertPixel(unclipped, 25, 6, Green);
        AssertPixel(unclipped, 2, 2, Magenta);
    }

    [Fact]
    public void LayersCaptureRmlBoxShadowAndPreserveHostPixelsAfterResize() => WithGpuWindow(CheckLayerBoxShadowPixels);

    private static void CheckLayerBoxShadowPixels(nint device, nint window)
    {
        var renderer = SdlGpuRenderer.CreateWithLayers(device, window, enableStencilClipMask: true);
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Layers | RmlRendererCapabilities.ClipMask));
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Filters));
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("sdl-layer-test", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body {margin:0}
            #box {position:absolute; left:4px; top:4px; width:12px; height:12px; background-color:#000;
                box-shadow:#00ff00 6px 0px 0px 0px;}
            </style></head><body><div id="box"/></body></rml>
            """).Show();

        byte[] rightShadow = RenderPixels(device, window, renderer, context, 32, 32);
        AssertPixel(rightShadow, 5, 9, Black);
        AssertPixel(rightShadow, 17, 9, Green);
        AssertPixel(rightShadow, 23, 9, Magenta);

        document["box"].SetStyle("box-shadow", "#00ff00 -4px 0px 0px 0px");
        byte[] leftShadow = RenderPixels(device, window, renderer, context, 28, 24);
        AssertPixel(leftShadow, 5, 9, Black);
        AssertPixel(leftShadow, 2, 9, Green);
        AssertPixel(leftShadow, 17, 9, Magenta);
    }

    [Fact]
    public void LayersApplyRmlOpacityAndAlphaMasksOverHostPixels() => WithGpuWindow(CheckLayerOpacityAndMaskPixels);

    private static void CheckLayerOpacityAndMaskPixels(nint device, nint window)
    {
        var renderer = SdlGpuRenderer.CreateWithLayers(device, window);
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters));
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Shaders));
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("sdl-filter-test", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body {margin:0}
            div {position:absolute; left:4px; top:4px; width:24px; height:8px; background-color:#00ff00;}
            #opacity {filter:opacity(0.5);}
            #mask {top:16px; filter:opacity(0.5); mask-image:horizontal-gradient(black transparent);}
            </style></head><body><div id="opacity"/><div id="mask"/></body></rml>
            """).Show();

        byte[] filtered = RenderPixels(device, window, renderer, context, 32, 32);
        AssertFiltered(12, 8, 128);
        AssertFiltered(6, 20, 114);
        AssertFiltered(25, 20, 14);
        AssertPixel(filtered, 28, 20, Magenta);

        document["mask"].SetStyle("filter", "none");
        document["mask"].SetStyle("mask-image", "none");
        byte[] resized = RenderPixels(device, window, renderer, context, 28, 24);
        AssertPixel(resized, 6, 20, Green);
        AssertPixel(resized, 25, 20, Green);
        AssertPixel(resized, 3, 20, Magenta);

        void AssertFiltered(int x, int y, int green)
        {
            int offset = y * ReadbackPitch + x * 4;
            Assert.InRange((int)filtered[offset], 253 - green, 257 - green);
            Assert.InRange((int)filtered[offset + 1], green - 2, green + 2);
            Assert.InRange((int)filtered[offset + 2], 253 - green, 257 - green);
            Assert.Equal(255, filtered[offset + 3]);
        }
    }

    [Fact]
    public void GradientsRenderWithTheDefaultRenderer() => WithGpuWindow(CheckGradientPixels);

    private static void CheckGradientPixels(nint device, nint window)
    {
        var renderer = new SdlGpuRenderer(device, window);
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Shaders));
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("sdl-gradient-test", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body {margin:0}
            #gradient {position:absolute; left:4px; top:4px; width:10px; height:12px;
                decorator:linear-gradient(to right,#000000,#00ff00);}
            </style></head><body><div id="gradient"/></body></rml>
            """).Show();

        byte[] pixels = RenderPixels(device, window, renderer, context, 32, 32);
        Assert.InRange((int)pixels[9 * ReadbackPitch + 6 * 4 + 1], 38, 42);
        Assert.InRange((int)pixels[9 * ReadbackPitch + 11 * 4 + 1], 213, 217);
        AssertPixel(pixels, 3, 9, Magenta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CreationUsesTheManagedClockWhenQueued(bool withLayers) =>
        WithGpuWindow((device, window) => CheckCreationClockPixels(device, window, withLayers));

    private static void CheckCreationClockPixels(nint device, nint window, bool withLayers)
    {
        var clock = new CreationClock();
        var renderer = withLayers ? SdlGpuRenderer.CreateWithLayers(device, window, enableStencilClipMask: true)
            : new SdlGpuRenderer(device, window);
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.Shaders));
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("sdl-creation-test", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body {margin:0}
            #clip {position:absolute; left:5px; top:5px; width:22px; height:22px; border-radius:5px; overflow:hidden;}
            #effect {display:block; width:26px; height:22px; decorator:shader("creation");}
            </style></head><body><div id="clip"><div id="effect"/></div></body></rml>
            """).Show();
        if (withLayers) document["effect"].SetStyle("filter", "opacity(0.5)");

        clock.Elapsed = 0.25;
        byte[] first = RenderPixels(device, window, renderer, context, 32, 32);
        byte[] queued = RenderPixels(device, window, renderer, context, 32, 32, () => clock.Elapsed = 1);
        byte[] later = RenderPixels(device, window, renderer, context, 32, 32);
        Assert.Equal<byte>(first, queued);

        const int green = 9 * ReadbackPitch + 9 * 4 + 1;
        Assert.InRange((int)first[green], withLayers ? 8 : 17, withLayers ? 12 : 21);
        Assert.InRange((int)later[green], withLayers ? 3 : 8, withLayers ? 7 : 12);
        Assert.True(first[green] > later[green]);
        AssertPixel(later, 28, 16, Magenta);
        if (withLayers) AssertPixel(later, 5, 5, Magenta);
    }

    private sealed class CreationClock : IRmlSystemInterface
    {
        public double Elapsed { get; set; }
        public double? GetElapsedTime() => Elapsed;
    }

    private static void AssertPixel(byte[] pixels, int x, int y, byte[] expected) =>
        Assert.Equal<byte>(expected, pixels.AsSpan(y * ReadbackPitch + 4 * x, 4).ToArray());

    private static byte[] RenderPixels(nint device, nint window, SdlGpuRenderer renderer, RmlContext context, int width, int height,
        Action? afterRender = null)
    {
        const uint colorTarget = 1u << 1;
        uint format = Sdl.GetWindowFormat(device, window);
        nint color = Sdl.CreateTexture(device, new(0, format, colorTarget, (uint)width, (uint)height, 1, 1, 0, 0));
        Assert.True(color != 0, Sdl.Error());
        nint transfer = 0;
        nint command = 0;
        try
        {
            const uint download = 1;
            var pixels = new byte[ReadbackPitch * height];
            transfer = Sdl.CreateTransferBuffer(device, new(download, (uint)pixels.Length, 0));
            Assert.True(transfer != 0, Sdl.Error());
            context.Resize(width, height).Update();

            command = Sdl.Acquire(device);
            Assert.True(command != 0, Sdl.Error());
            var target = new Sdl.ColorTargetInfo { Texture = color, Red = 1, Blue = 1, Alpha = 1, LoadOperation = 1 };
            nint clear = Sdl.BeginRenderPass(command, target, 1, 0);
            Assert.True(clear != 0, Sdl.Error());
            Sdl.EndRenderPass(clear);

            renderer.BeginFrame(command, color, width, height);
            try
            {
                context.Render();
                afterRender?.Invoke();
            }
            finally { renderer.EndFrame(); }

            nint copy = Sdl.BeginCopyPass(command);
            Assert.True(copy != 0, Sdl.Error());
            Sdl.DownloadTexture(copy, new(color, 0, 0, 0, 0, 0, (uint)width, (uint)height, 1),
                new(transfer, 0, ReadbackPitch / 4, (uint)height));
            Sdl.EndCopyPass(copy);
            nint submitted = command;
            command = 0;
            Assert.True(Sdl.Submit(submitted) != 0, Sdl.Error());
            Assert.True(Sdl.Wait(device) != 0, Sdl.Error());
            nint data = Sdl.MapTransferBuffer(device, transfer, 0);
            Assert.True(data != 0, Sdl.Error());
            try { Marshal.Copy(data, pixels, 0, pixels.Length); }
            finally { Sdl.UnmapTransferBuffer(device, transfer); }
            return pixels;
        }
        finally
        {
            if (command != 0) Sdl.Cancel(command);
            if (transfer != 0) Sdl.ReleaseTransferBuffer(device, transfer);
            Sdl.ReleaseTexture(device, color);
        }
    }

    private static partial class Sdl
    {
        [StructLayout(LayoutKind.Sequential)]
        internal readonly record struct TextureCreateInfo(uint Type, uint Format, uint Usage, uint Width, uint Height,
            uint Layers, uint Levels, uint SampleCount, uint Properties);

        [StructLayout(LayoutKind.Sequential)]
        internal readonly record struct TransferBufferCreateInfo(uint Usage, uint Size, uint Properties);

        [StructLayout(LayoutKind.Sequential)]
        internal readonly record struct TextureRegion(nint Texture, uint MipLevel, uint Layer, uint X, uint Y, uint Z,
            uint Width, uint Height, uint Depth);

        [StructLayout(LayoutKind.Sequential)]
        internal readonly record struct TextureTransferInfo(nint TransferBuffer, uint Offset, uint PixelsPerRow, uint RowsPerLayer);

        [StructLayout(LayoutKind.Sequential)]
        internal struct ColorTargetInfo
        {
            internal nint Texture;
            internal uint MipLevel, Layer;
            internal float Red, Green, Blue, Alpha;
            internal uint LoadOperation, StoreOperation;
            internal nint ResolveTexture;
            internal uint ResolveMipLevel, ResolveLayer;
            internal byte Cycle, CycleResolveTexture, Padding1, Padding2;
        }

        [DllImport(Library, EntryPoint = "SDL_GetGPUSwapchainTextureFormat", CallingConvention = CallingConvention.Cdecl)]
        internal static extern uint GetWindowFormat(nint device, nint window);
        [DllImport(Library, EntryPoint = "SDL_CreateGPUTexture", CallingConvention = CallingConvention.Cdecl)]
        internal static extern nint CreateTexture(nint device, in TextureCreateInfo info);
        [DllImport(Library, EntryPoint = "SDL_ReleaseGPUTexture", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void ReleaseTexture(nint device, nint texture);
        [DllImport(Library, EntryPoint = "SDL_CreateGPUTransferBuffer", CallingConvention = CallingConvention.Cdecl)]
        internal static extern nint CreateTransferBuffer(nint device, in TransferBufferCreateInfo info);
        [DllImport(Library, EntryPoint = "SDL_ReleaseGPUTransferBuffer", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void ReleaseTransferBuffer(nint device, nint transfer);
        [DllImport(Library, EntryPoint = "SDL_MapGPUTransferBuffer", CallingConvention = CallingConvention.Cdecl)]
        internal static extern nint MapTransferBuffer(nint device, nint transfer, byte cycle);
        [DllImport(Library, EntryPoint = "SDL_UnmapGPUTransferBuffer", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void UnmapTransferBuffer(nint device, nint transfer);
        [DllImport(Library, EntryPoint = "SDL_BeginGPURenderPass", CallingConvention = CallingConvention.Cdecl)]
        internal static extern nint BeginRenderPass(nint command, in ColorTargetInfo target, uint targetCount, nint depthStencil);
        [DllImport(Library, EntryPoint = "SDL_EndGPURenderPass", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void EndRenderPass(nint renderPass);
        [DllImport(Library, EntryPoint = "SDL_BeginGPUCopyPass", CallingConvention = CallingConvention.Cdecl)]
        internal static extern nint BeginCopyPass(nint command);
        [DllImport(Library, EntryPoint = "SDL_EndGPUCopyPass", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void EndCopyPass(nint copyPass);
        [DllImport(Library, EntryPoint = "SDL_DownloadFromGPUTexture", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void DownloadTexture(nint copyPass, in TextureRegion source, in TextureTransferInfo destination);
    }
}
