namespace RmlUiSharp;

// The operations table is borrowed only while rendering this element.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Copies a layer opened by this drawing context within its scissor into a native callback texture.</summary>
    /// <param name="manager">The render manager of this element or a sibling context sharing it.</param>
    /// <returns>An owned snapshot, or null when the layer, scissor or backend does not support capture.</returns>
    /// <remarks>The copy happens before this call returns. The scissor must have positive width and height
    /// and lie wholly within the layer's entry scissor. If that entry scissor was disabled, the viewport is the limit.
    /// The captured texture may be drawn later on the same render manager. Release it outside the render callback.
    /// A texture cache eviction expires the snapshot. Rendering a new layer requires a new capture.</remarks>
    /// <exception cref="RmlException">The manager does not match the render callback's native manager.</exception>
    public RmlCallbackTexture? TryCaptureLayerTexture(RmlRenderManager manager)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(manager);
        var (texture, managerId) = manager.PrepareLayerCapture(_owner);
        long id = _operations->CaptureLayerTexture(_writer, managerId);
        if (id < 0) throw new RmlException("RmlUi could not capture this layer with the supplied render manager.");
        if (id == 0) return null;
        texture.CompleteLayerCapture(id);
        return texture;
    }
}
