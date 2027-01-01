using RmlUiSharp.SdlGpu;
using System.Runtime.InteropServices;

namespace RmlUiSharp.SdlGpu.Tests;

public sealed partial class SdlGpuRendererTests
{
    private const uint MetalSource = 1u << 4;

    [Fact]
    public void RequiresDeviceAndWindow()
    {
        Assert.Throws<ArgumentException>(() => new SdlGpuRenderer(0, 1));
        Assert.Throws<ArgumentException>(() => new SdlGpuRenderer(1, 0));
        Assert.Throws<ArgumentException>(() => SdlGpuRenderer.CreateWithClipMasks(0, 1));
        Assert.Throws<ArgumentException>(() => SdlGpuRenderer.CreateWithClipMasks(1, 0));
        Assert.Throws<ArgumentException>(() => SdlGpuRenderer.CreateWithLayers(0, 1));
        Assert.Throws<ArgumentException>(() => SdlGpuRenderer.CreateWithLayers(1, 0));
    }

    [Fact]
    public void FrameOperationsRequireAnActiveSession()
    {
        // Nonzero placeholders are only stored, never passed to native code in this test.
        var renderer = new SdlGpuRenderer(1, 1);
        Assert.Equal(RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
            RmlRendererCapabilities.Transform | RmlRendererCapabilities.Shaders, renderer.Capabilities);
        Assert.Throws<InvalidOperationException>(() => renderer.BeginFrame(1, 1, 1, 1));
        Assert.Throws<InvalidOperationException>(renderer.EndFrame);
    }

    [Fact]
    public void RendersARealDocumentWithSdlGpu() => WithGpuWindow(CheckSwapchainFrame);

    internal static void QualifyMetal()
    {
        if (!OperatingSystem.IsMacOS() || RuntimeInformation.ProcessArchitecture != Architecture.Arm64)
            throw new PlatformNotSupportedException("The managed SDL GPU Metal probe requires macOS ARM64.");

        WithGpuWindow((device, window) =>
        {
            Assert.Equal("cocoa", Marshal.PtrToStringUTF8(Sdl.GetVideoDriver()));
            Assert.Equal("metal", Marshal.PtrToStringUTF8(Sdl.GetGpuDriver(device)));
            Assert.True((Sdl.GetGpuShaderFormats(device) & MetalSource) != 0, "The Metal device does not report MSL support.");
            CheckStencilPixels(device, window);
            CheckLayerBoxShadowPixels(device, window);
            CheckLayerOpacityAndMaskPixels(device, window);
            CheckGradientPixels(device, window);
            CheckCreationClockPixels(device, window, withLayers: false);
            CheckCreationClockPixels(device, window, withLayers: true);
            Sdl.PumpEvents();
            CheckSwapchainFrame(device, window);
        }, MetalSource);
    }

    private static void CheckSwapchainFrame(nint device, nint window)
    {
        var renderer = new SdlGpuRenderer(device, window);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("sdl-test", 32, 32);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0;width:16px;height:16px;background-color:red"></body></rml>
            """).Show();
        Assert.Throws<ArgumentException>(() => renderer.BeginFrame(0, 1, 1, 1));
        Assert.Throws<ArgumentException>(() => renderer.BeginFrame(1, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginFrame(1, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => renderer.BeginFrame(1, 1, 1, 0));
        Assert.Throws<InvalidOperationException>(renderer.EndFrame);
        var command = Sdl.Acquire(device);
        Assert.True(command != 0, Sdl.Error());
        if (Sdl.AcquireSwapchain(command, window, out var texture, out uint width, out uint height) == 0)
        {
            string? error = Sdl.Error();
            Sdl.Cancel(command);
            Assert.Fail($"SDL could not acquire the swapchain texture: {error}");
        }
        if (texture == 0)
        {
            Sdl.Cancel(command);
            Assert.Skip("SDL did not provide a swapchain texture for the test window.");
            return;
        }
        byte submitted, idle;
        string? submitError;
        try
        {
            int frameWidth = checked((int)width);
            int frameHeight = checked((int)height);
            context.Resize(frameWidth, frameHeight).Update();
            renderer.BeginFrame(command, texture, frameWidth, frameHeight);
            try
            {
                Assert.Throws<InvalidOperationException>(() => renderer.BeginFrame(command, texture, frameWidth, frameHeight));
                context.Render();
            }
            finally { renderer.EndFrame(); }
            Assert.Throws<InvalidOperationException>(renderer.EndFrame);
        }
        finally
        {
            // SDL presents on submission and forbids canceling once a drawable is acquired.
            submitted = Sdl.Submit(command);
            submitError = submitted == 0 ? Sdl.Error() : null;
            idle = Sdl.Wait(device);
        }
        Assert.True(submitted != 0, submitError);
        Assert.True(idle != 0, Sdl.Error());
    }

    private static void WithGpuWindow(Action<nint, nint> draw, uint shaderFormats = (1u << 1) | (1u << 3) | MetalSource)
    {
        nint window = 0, device = 0;
        bool claimed = false, initialized = false;
        try
        {
            try
            {
                if (Sdl.Init(0x20) == 0) { Assert.Skip($"SDL video unavailable: {Sdl.Error()}"); return; }
                initialized = true;
            }
            catch (DllNotFoundException) { Assert.Skip("SDL3 runtime is not available."); return; }
            window = Sdl.CreateWindow("RmlUiSharp SDL GPU test", 32, 32, 8);
            if (window == 0) { Assert.Skip($"SDL window unavailable: {Sdl.Error()}"); return; }
            device = Sdl.CreateDevice(shaderFormats, 0, 0);
            if (device == 0) { Assert.Skip($"SDL GPU device unavailable: {Sdl.Error()}"); return; }
            if (Sdl.Claim(device, window) == 0) { Assert.Skip($"SDL GPU window unavailable: {Sdl.Error()}"); return; }
            claimed = true;
            if (Sdl.ShowWindow(window) == 0) { Assert.Skip($"SDL could not show the test window: {Sdl.Error()}"); return; }
            draw(device, window);
        }
        finally
        {
            if (claimed) Sdl.Release(device, window);
            if (device != 0) Sdl.DestroyDevice(device);
            if (window != 0) Sdl.DestroyWindow(window);
            if (initialized) Sdl.Quit();
        }
    }

    private static partial class Sdl
    {
        private const string Library = "SDL3";
        [DllImport(Library, EntryPoint = "SDL_Init", CallingConvention = CallingConvention.Cdecl)] internal static extern byte Init(uint flags);
        [DllImport(Library, EntryPoint = "SDL_Quit", CallingConvention = CallingConvention.Cdecl)] internal static extern void Quit();
        [DllImport(Library, EntryPoint = "SDL_GetError", CallingConvention = CallingConvention.Cdecl)] private static extern nint GetError();
        internal static string? Error() => Marshal.PtrToStringUTF8(GetError());
        [DllImport(Library, EntryPoint = "SDL_CreateWindow", CallingConvention = CallingConvention.Cdecl)] internal static extern nint CreateWindow([MarshalAs(UnmanagedType.LPUTF8Str)] string title, int width, int height, ulong flags);
        [DllImport(Library, EntryPoint = "SDL_DestroyWindow", CallingConvention = CallingConvention.Cdecl)] internal static extern void DestroyWindow(nint window);
        [DllImport(Library, EntryPoint = "SDL_ShowWindow", CallingConvention = CallingConvention.Cdecl)] internal static extern byte ShowWindow(nint window);
        [DllImport(Library, EntryPoint = "SDL_CreateGPUDevice", CallingConvention = CallingConvention.Cdecl)] internal static extern nint CreateDevice(uint formats, byte debug, nint name);
        [DllImport(Library, EntryPoint = "SDL_DestroyGPUDevice", CallingConvention = CallingConvention.Cdecl)] internal static extern void DestroyDevice(nint device);
        [DllImport(Library, EntryPoint = "SDL_ClaimWindowForGPUDevice", CallingConvention = CallingConvention.Cdecl)] internal static extern byte Claim(nint device, nint window);
        [DllImport(Library, EntryPoint = "SDL_ReleaseWindowFromGPUDevice", CallingConvention = CallingConvention.Cdecl)] internal static extern void Release(nint device, nint window);
        [DllImport(Library, EntryPoint = "SDL_AcquireGPUCommandBuffer", CallingConvention = CallingConvention.Cdecl)] internal static extern nint Acquire(nint device);
        [DllImport(Library, EntryPoint = "SDL_WaitAndAcquireGPUSwapchainTexture", CallingConvention = CallingConvention.Cdecl)] internal static extern byte AcquireSwapchain(nint command, nint window, out nint texture, out uint width, out uint height);
        [DllImport(Library, EntryPoint = "SDL_SubmitGPUCommandBuffer", CallingConvention = CallingConvention.Cdecl)] internal static extern byte Submit(nint command);
        [DllImport(Library, EntryPoint = "SDL_CancelGPUCommandBuffer", CallingConvention = CallingConvention.Cdecl)] internal static extern byte Cancel(nint command);
        [DllImport(Library, EntryPoint = "SDL_WaitForGPUIdle", CallingConvention = CallingConvention.Cdecl)] internal static extern byte Wait(nint device);

        [LibraryImport(Library, EntryPoint = "SDL_GetCurrentVideoDriver")]
        internal static partial nint GetVideoDriver();

        [LibraryImport(Library, EntryPoint = "SDL_GetGPUDeviceDriver")]
        internal static partial nint GetGpuDriver(nint device);

        [LibraryImport(Library, EntryPoint = "SDL_GetGPUShaderFormats")]
        internal static partial uint GetGpuShaderFormats(nint device);

        [LibraryImport(Library, EntryPoint = "SDL_PumpEvents")]
        internal static partial void PumpEvents();
    }
}
