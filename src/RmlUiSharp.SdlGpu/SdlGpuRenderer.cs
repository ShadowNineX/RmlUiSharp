using System.Runtime.InteropServices;

namespace RmlUiSharp.SdlGpu;

/// <summary>Upstream RmlUi SDL GPU renderer using a host-owned SDL3 GPU device and window.</summary>
/// <param name="device">A valid SDL_GPUDevice pointer from the same SDL3 library as this backend.</param>
/// <param name="window">A valid SDL_Window pointer claimed by the device.</param>
public sealed class SdlGpuRenderer(nint device, nint window) : RmlNativeRenderer
{
    private readonly nint _device = device != 0 ? device : throw new ArgumentException("Expected an SDL GPU device.", nameof(device));
    private readonly nint _window = window != 0 ? window : throw new ArgumentException("Expected an SDL window.", nameof(window));
    private bool _frame;

    /// <inheritdoc />
    public override RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures |
        RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform;

    internal override nint CreateRenderer()
    {
        nint handle = Native.Create(_device, _window);
        return handle != 0 ? handle : throw new RmlException("Could not create the SDL GPU renderer.");
    }

    internal override void DestroyRenderer(nint handle)
    {
        try
        {
            if (_frame) Native.End(handle);
        }
        finally
        {
            _frame = false;
            Native.Destroy(handle);
        }
    }

    /// <summary>Begins capturing UI draw calls for the host's current SDL GPU command buffer and swapchain texture.</summary>
    /// <param name="commandBuffer">A recording SDL_GPUCommandBuffer pointer.</param>
    /// <param name="swapchainTexture">An acquired SDL_GPUTexture pointer for this window.</param>
    /// <param name="width">Swapchain texture width in pixels.</param>
    /// <param name="height">Swapchain texture height in pixels.</param>
    public void BeginFrame(nint commandBuffer, nint swapchainTexture, int width, int height)
    {
        nint handle = Handle;
        if (_frame) throw new InvalidOperationException("End the active SDL GPU frame first.");
        if (commandBuffer == 0) throw new ArgumentException("Expected an SDL GPU command buffer.", nameof(commandBuffer));
        if (swapchainTexture == 0) throw new ArgumentException("Expected an acquired swapchain texture.", nameof(swapchainTexture));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (Native.Begin(handle, commandBuffer, swapchainTexture, (uint)width, (uint)height) == 0)
            throw new RmlException("Could not begin the SDL GPU frame.");
        _frame = true;
    }

    /// <summary>Records the captured UI commands into the host command buffer.</summary>
    public void EndFrame()
    {
        nint handle = Handle;
        if (!_frame) throw new InvalidOperationException("Begin an SDL GPU frame first.");
        try
        {
            if (Native.End(handle) == 0) throw new RmlException("Could not finish the SDL GPU frame.");
        }
        finally { _frame = false; }
    }

    private static partial class Native
    {
        private const string Library = "rmlui_sdlgpu";
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_create", CallingConvention = CallingConvention.Cdecl)]
        internal static extern nint Create(nint device, nint window);
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_destroy", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void Destroy(nint renderer);
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_begin", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int Begin(nint renderer, nint command, nint target, uint width, uint height);
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_end", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int End(nint renderer);
    }
}
