namespace RmlUiSharp.Direct3D11;

/// <summary>RmlUi's Direct3D 11 renderer for a host-owned device on Windows.</summary>
/// <remarks>The device must support ID3D11Device1 and remain valid during session creation. The native renderer retains its own reference.</remarks>
public sealed class Direct3D11Renderer : RmlNativeRenderer
{
    private readonly nint _device;
    private bool _frame;

    /// <summary>Creates a renderer configuration for the supplied ID3D11Device pointer.</summary>
    public Direct3D11Renderer(nint device)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Direct3D 11 is available only on Windows.");
        if (device == 0) throw new ArgumentException("A valid ID3D11Device is required.", nameof(device));
        _device = device;
    }

    /// <inheritdoc />
    public override RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
        RmlRendererCapabilities.Transform | RmlRendererCapabilities.ClipMask | RmlRendererCapabilities.Layers |
        RmlRendererCapabilities.Filters | RmlRendererCapabilities.Shaders;

    internal override nint CreateRenderer()
    {
        _frame = false;
        return Native.Create(_device);
    }

    internal override void DestroyRenderer(nint handle)
    {
        Native.Destroy(handle);
        _frame = false;
    }

    /// <summary>Begins a frame for the given render target dimensions in pixels.</summary>
    public void BeginFrame(int width, int height)
    {
        var handle = Handle;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (_frame) throw new InvalidOperationException("A frame is already active.");
        if (Native.Begin(handle, width, height) == 0) throw new RmlException("Direct3D 11 could not begin the frame.");
        _frame = true;
    }

    /// <summary>Composites the active frame into a host-owned ID3D11RenderTargetView and restores the host color targets and depth-stencil view.</summary>
    /// <remarks>The renderer also restores the upstream-tracked state, including pixel-shader input slot zero.</remarks>
    public void EndFrame(nint renderTargetView)
    {
        var handle = Handle;
        if (!_frame) throw new InvalidOperationException("No frame is active.");
        if (renderTargetView == 0) throw new ArgumentException("A render target view is required.", nameof(renderTargetView));
        if (Native.End(handle, renderTargetView) == 0) throw new RmlException("Direct3D 11 could not end the frame.");
        _frame = false;
    }
}
