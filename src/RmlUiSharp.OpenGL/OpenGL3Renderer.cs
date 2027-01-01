namespace RmlUiSharp.OpenGL;

/// <summary>RmlUi's OpenGL 3.3 renderer for an existing OpenGL context.</summary>
/// <remarks>The host must keep its OpenGL context current on the session thread through rendering and session disposal.</remarks>
public sealed class OpenGL3Renderer : RmlNativeRenderer
{
    private bool _frame;
    internal override bool IsReadyToRetire => !_frame;
    /// <inheritdoc />
    public override RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
        RmlRendererCapabilities.Transform | RmlRendererCapabilities.ClipMask | RmlRendererCapabilities.Layers |
        RmlRendererCapabilities.Filters | RmlRendererCapabilities.Shaders;

    internal override nint CreateRenderer()
    {
        _frame = false;
        return Native.Gl3Create();
    }

    internal override void DestroyRenderer(nint handle)
    {
        if (_frame) { Native.Gl3End(handle); _frame = false; }
        Native.Gl3Destroy(handle);
    }

    /// <summary>Begins a frame for the given viewport size and offset in pixels.</summary>
    public void BeginFrame(int width, int height, int x = 0, int y = 0)
    {
        var handle = Handle;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (_frame) throw new InvalidOperationException("A frame is already active.");
        if (Native.Gl3Begin(handle, width, height, x, y) == 0) throw new RmlException("OpenGL 3 could not begin the frame.");
        _frame = true;
    }

    /// <summary>Composites the active frame to the default framebuffer and restores the caller's framebuffer bindings.</summary>
    public void EndFrame()
    {
        var handle = Handle;
        if (!_frame) throw new InvalidOperationException("No frame is active.");
        if (Native.Gl3End(handle) == 0) throw new RmlException("OpenGL 3 could not end the frame.");
        _frame = false;
    }
}
