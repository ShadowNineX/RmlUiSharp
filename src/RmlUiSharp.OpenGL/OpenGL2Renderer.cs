namespace RmlUiSharp.OpenGL;

/// <summary>RmlUi's OpenGL 2 renderer for an existing compatibility-profile context.</summary>
/// <remarks>The host must keep its OpenGL context current on the session thread through rendering and session disposal.</remarks>
public sealed class OpenGL2Renderer : RmlNativeRenderer
{
    private bool _frame;
    internal override bool IsReadyToRetire => !_frame;
    /// <inheritdoc />
    public override RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
        RmlRendererCapabilities.Transform | RmlRendererCapabilities.ClipMask;

    internal override nint CreateRenderer()
    {
        _frame = false;
        return Native.Gl2Create();
    }

    internal override void DestroyRenderer(nint handle)
    {
        if (_frame) { Native.Gl2End(handle); _frame = false; }
        Native.Gl2Destroy(handle);
    }

    /// <summary>Begins a frame for the given viewport dimensions in pixels.</summary>
    public void BeginFrame(int width, int height)
    {
        var handle = Handle;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (_frame) throw new InvalidOperationException("A frame is already active.");
        if (Native.Gl2Begin(handle, width, height) == 0) throw new RmlException("OpenGL 2 could not begin the frame.");
        _frame = true;
    }

    /// <summary>Ends the active frame.</summary>
    public void EndFrame()
    {
        var handle = Handle;
        if (!_frame) throw new InvalidOperationException("No frame is active.");
        if (Native.Gl2End(handle) == 0) throw new RmlException("OpenGL 2 could not end the frame.");
        _frame = false;
    }
}
