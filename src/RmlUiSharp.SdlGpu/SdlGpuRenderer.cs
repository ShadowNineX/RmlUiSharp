using System.Runtime.InteropServices;

namespace RmlUiSharp.SdlGpu;

/// <summary>Renders RmlUi geometry and built-in decorator shaders on a host-owned SDL3 GPU device and window.</summary>
/// <param name="device">A valid SDL_GPUDevice pointer from the same SDL3 library as this backend.</param>
/// <param name="window">A valid SDL_Window pointer claimed by the device.</param>
public sealed class SdlGpuRenderer(nint device, nint window) : RmlNativeRenderer
{
    private readonly nint _device = device != 0 ? device : throw new ArgumentException("Expected an SDL GPU device.", nameof(device));
    private readonly nint _window = window != 0 ? window : throw new ArgumentException("Expected an SDL window.", nameof(window));
    private readonly bool _clipMasks;
    private readonly bool _layers;
    private bool _frame;
    internal override bool IsReadyToRetire => !_frame;

    private SdlGpuRenderer(nint device, nint window, bool clipMasks, bool layers = false) : this(device, window)
    {
        _clipMasks = clipMasks;
        _layers = layers;
    }

    /// <summary>Creates a renderer with stencil clip masks on a backend-owned attachment.</summary>
    /// <param name="device">A valid SDL_GPUDevice pointer from the same SDL3 library as this backend.</param>
    /// <param name="window">A valid SDL_Window pointer claimed by the device.</param>
    /// <returns>A renderer that requires an SDL GPU stencil texture format.</returns>
    public static SdlGpuRenderer CreateWithClipMasks(nint device, nint window) => new(device, window, true);

    /// <summary>Creates a renderer with offscreen layers, GPU texture capture, opacity, color transforms, blur, drop shadows, layer masks, and optional stencil clip masks.</summary>
    /// <param name="device">A valid SDL_GPUDevice pointer from the same SDL3 library as this backend.</param>
    /// <param name="window">A valid SDL_Window pointer claimed by the device.</param>
    /// <param name="enableStencilClipMask">Whether to use a backend-owned stencil attachment for clip masks.</param>
    /// <returns>A renderer that composites a private UI layer onto the host color target.</returns>
    public static SdlGpuRenderer CreateWithLayers(nint device, nint window, bool enableStencilClipMask = false) =>
        new(device, window, enableStencilClipMask, layers: true);

    /// <inheritdoc />
    public override RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures |
        RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Transform | RmlRendererCapabilities.Shaders |
        (_clipMasks ? RmlRendererCapabilities.ClipMask : RmlRendererCapabilities.None) |
        (_layers ? RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters : RmlRendererCapabilities.None);

    internal override nint CreateRenderer()
    {
        if (_layers)
        {
            nint layered = Native.CreateWithLayers(_device, _window, _clipMasks ? 1 : 0);
            return layered != 0 ? layered : throw new RmlException("Could not create the SDL GPU renderer with layers. The device must support a sampleable color target in the window format and a depth-stencil target when clip masks are enabled.");
        }
        nint handle = _clipMasks ? Native.CreateWithClipMasks(_device, _window) : Native.Create(_device, _window);
        return handle != 0 ? handle : throw new RmlException(_clipMasks
            ? "Could not create the SDL GPU renderer with clip masks. The device must support a depth-stencil target."
            : "Could not create the SDL GPU renderer.");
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

    /// <summary>Begins capturing UI draw calls for the host's SDL GPU command buffer and color target.</summary>
    /// <param name="commandBuffer">A recording SDL_GPUCommandBuffer pointer.</param>
    /// <param name="swapchainTexture">An acquired window texture or a single-sample color texture of the same format.</param>
    /// <param name="width">Color target width in pixels.</param>
    /// <param name="height">Color target height in pixels.</param>
    /// <exception cref="RmlException">The renderer could not prepare the frame resources.</exception>
    public void BeginFrame(nint commandBuffer, nint swapchainTexture, int width, int height)
    {
        nint handle = Handle;
        if (_frame) throw new InvalidOperationException("End the active SDL GPU frame first.");
        if (commandBuffer == 0) throw new ArgumentException("Expected an SDL GPU command buffer.", nameof(commandBuffer));
        if (swapchainTexture == 0) throw new ArgumentException("Expected an SDL GPU color texture.", nameof(swapchainTexture));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (Native.Begin(handle, commandBuffer, swapchainTexture, (uint)width, (uint)height) == 0)
            throw new RmlException("Could not begin the SDL GPU frame.");
        _frame = true;
    }

    /// <summary>Records the captured UI commands into the host command buffer.</summary>
    /// <exception cref="RmlException">The renderer could not record the complete frame.</exception>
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
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_create_with_clip_masks", CallingConvention = CallingConvention.Cdecl)]
        internal static extern nint CreateWithClipMasks(nint device, nint window);
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_create_with_layers", CallingConvention = CallingConvention.Cdecl)]
        internal static extern nint CreateWithLayers(nint device, nint window, int enableStencil);
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_destroy", CallingConvention = CallingConvention.Cdecl)]
        internal static extern void Destroy(nint renderer);
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_begin", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int Begin(nint renderer, nint command, nint target, uint width, uint height);
        [DllImport(Library, EntryPoint = "sharp_sdlgpu_end", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int End(nint renderer);
    }
}
