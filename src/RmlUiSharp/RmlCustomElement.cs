using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Immutable initial attributes and proposed parent information for a factory-created element.</summary>
public sealed record RmlElementInstantiation(string Tag, string? ParentTag, string? ParentId,
    IReadOnlyDictionary<string, object?> Attributes);

/// <summary>Identifies the node involved in a custom element's native child notification.</summary>
/// <param name="Tag">The node's tag name.</param>
/// <param name="Id">The node's ID, or an empty string when it has none.</param>
/// <param name="Depth">Zero for the custom element itself, one for its child, or two for its grandchild.</param>
public readonly record struct RmlElementChildChange(string Tag, string Id, int Depth);

/// <summary>Geometry supplied to a custom element's hit test.</summary>
/// <param name="Position">The point in pixels relative to the top-left corner of the main border box.</param>
/// <param name="BorderSize">The size of the main border box in pixels.</param>
public readonly record struct RmlElementHitTest(Vector2 Position, Vector2 BorderSize);

/// <summary>Intrinsic dimensions of a replaced custom element in pixels, and its optional width/height aspect ratio.</summary>
/// <remarks>Use -1 for an unspecified dimension or ratio. A specified ratio must be positive.</remarks>
public readonly record struct RmlIntrinsicDimensions(Vector2 Size, float Ratio = -1)
{
    internal void Validate()
    {
        if (!float.IsFinite(Size.X) || !float.IsFinite(Size.Y) || !float.IsFinite(Ratio) ||
            (Size.X < 0 && Size.X != -1) || (Size.Y < 0 && Size.Y != -1) || (Ratio <= 0 && Ratio != -1))
            throw new ArgumentOutOfRangeException(nameof(Size), "Intrinsic dimensions must be finite and non-negative or -1; the ratio must be positive or -1.");
    }
}

/// <summary>Managed behavior for one custom native element instance.</summary>
/// <remarks>Callbacks are synchronous on the UI thread. Do not re-enter RmlUi from a callback.
/// Instances are retained until their native element is released. Return a separate behavior per element.
/// Use the render-context overload for custom geometry.</remarks>
public interface IRmlCustomElement
{
    /// <summary>Gets the CLR object associated with the native element for script hosts, or null.</summary>
    /// <remarks>RmlUiSharp reads this property once at creation and retains the returned object for the element's lifetime.
    /// The association is available through <see cref="RmlElement.GetScriptObject"/>. Lua uses its own userdata registry.</remarks>
    object? ScriptObject => null;

    /// <summary>Called after the native element's ordinary update handling.</summary>
    void OnUpdate() { }
    /// <summary>Called during native layout.</summary>
    void OnLayout() { }
    /// <summary>Called when native layout changes the element's dimensions.</summary>
    void OnResize() { }
    /// <summary>Called during native rendering, before child elements render.</summary>
    void OnRender() { }
    /// <summary>Called during native rendering, with a temporary context for drawing indexed triangles.</summary>
    void OnRender(RmlElementRenderContext context) => OnRender();
    /// <summary>Called when the display density ratio changes.</summary>
    void OnDpRatioChange() { }
    /// <summary>Called when the document's compiled stylesheet changes.</summary>
    void OnStyleSheetChange() { }
    /// <summary>Called with a snapshot of changed attributes. A null value means the attribute was unset.</summary>
    void OnAttributesChanged(IReadOnlyDictionary<string, object?> attributes) { }
    /// <summary>Called with the IDs of RCSS properties that changed. The span is valid only during the callback.</summary>
    void OnPropertiesChanged(ReadOnlySpan<RmlPropertyId> properties) { }
    /// <summary>Called when a pseudo-class on this element is activated or deactivated.</summary>
    void OnPseudoClassChanged(string name, bool enabled) { }
    /// <summary>Called when this element or a descendant up to two levels deep is inserted into the native tree.</summary>
    void OnChildAdded(RmlElementChildChange child) { }
    /// <summary>Called before this element or a descendant up to two levels deep is removed from the native tree.</summary>
    void OnChildRemoved(RmlElementChildChange child) { }
    /// <summary>Returns intrinsic dimensions for a replaced element, or null for ordinary native layout.</summary>
    RmlIntrinsicDimensions? GetIntrinsicDimensions() => null;
    /// <summary>Returns a finite baseline offset in pixels above the bottom margin edge, or null for native layout.</summary>
    /// <remarks>Negative values place the baseline below the edge. RmlUi can query this during inline layout
    /// and when reading <see cref="RmlElement.Layout"/>. Do not re-enter the session from this callback.</remarks>
    float? GetBaseline() => null;
    /// <summary>Tests a point against the custom element's shape. Return null for native box hit testing.</summary>
    /// <remarks>Context hit testing projects screen coordinates onto the element's plane before calling this method.
    /// RmlUi still applies its native visibility, pointer-events and ancestor clipping rules.
    /// Do not re-enter the session from this callback. An exception rejects the hit and is reported to the calling operation.</remarks>
    bool? IsPointWithinElement(RmlElementHitTest hit) => null;
    /// <summary>Observes the event after the base default action has run or been skipped by <see cref="IRmlDefaultActionPolicy"/>.</summary>
    void OnDefaultAction(RmlEvent value) { }
    /// <summary>Releases the behavior when its element is destroyed or setup fails after the factory returns it.</summary>
    void OnRelease() { }
}

/// <summary>Lets a custom element decide whether to run RmlUi's base default action for each event.</summary>
public interface IRmlDefaultActionPolicy : IRmlCustomElement
{
    /// <summary>Decides whether to apply the base behavior before <see cref="IRmlCustomElement.OnDefaultAction"/>.</summary>
    /// <param name="value">An owned snapshot of the event at this element's default-action phase.</param>
    /// <returns>True to run the base action. False skips it for this element only.</returns>
    /// <remarks>This decision does not stop propagation. The observer still runs in either case.
    /// Do not re-enter RmlUi. If the callback throws, the base action runs and the calling operation reports the exception.</remarks>
    bool ShouldRunBaseDefaultAction(RmlEvent value);
}

/// <summary>Lets a custom element provide or consume its own inner markup.</summary>
/// <remarks>Callbacks are synchronous on the session thread and must avoid re-entering RmlUi.
/// A callback exception is reported by the calling operation.</remarks>
public interface IRmlCustomElementMarkup : IRmlCustomElement
{
    /// <summary>Returns the inner RML, or null to serialize the native DOM children.</summary>
    /// <remarks>An empty string overrides the native markup with empty content. When serializing an ancestor,
    /// RmlUi emits a self-closing tag for elements without DOM children.</remarks>
    string? GetInnerRml() => null;

    /// <summary>Returns true after consuming the supplied markup, or false to let RmlUi parse it into DOM children.</summary>
    /// <remarks>Handled writes and callback exceptions leave the native DOM children intact.</remarks>
    bool TrySetInnerRml(string markup) => false;
}

[Flags]
internal enum CustomElementFeatures
{
    None = 0,
    ScriptObject = 1,
    DefaultActionPolicy = 2,
    InnerMarkup = 4
}

/// <summary>Immutable indexed triangles that a custom element can draw across multiple frames.</summary>
/// <remarks>The render context caches native geometry per element. Share the mesh description across elements if needed.
/// To change the mesh, submit a new instance. Stop submitting a mesh to release its native geometry on the next render.
/// The mesh description has no native handle and can outlive an element or session.</remarks>
public sealed class RmlElementGeometry
{
    private static long _nextId;
    private readonly RmlVertex[] _vertices;
    private readonly int[] _indices;
    private readonly byte[] _source;

    /// <summary>Copies the supplied vertices and indices to create retained custom-element geometry.</summary>
    /// <param name="vertices">Finite vertex positions and texture coordinates in content-box pixels.</param>
    /// <param name="indices">A nonempty list of triangle indices into <paramref name="vertices"/>.</param>
    /// <param name="textureSource">An optional file texture source. Relative paths resolve against the element's document when drawn.</param>
    public RmlElementGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, string? textureSource = null)
    {
        _vertices = vertices.ToArray();
        _indices = indices.ToArray();
        Validate(_vertices, _indices);
        _source = EncodeSource(textureSource);
        Id = (ulong)Interlocked.Increment(ref _nextId);
    }

    internal ulong Id { get; }
    internal ReadOnlySpan<RmlVertex> Vertices => _vertices;
    internal ReadOnlySpan<int> Indices => _indices;
    internal ReadOnlySpan<byte> Source => _source;

    internal static byte[] EncodeSource(string? source) => source is null ? [] : Encoding.UTF8.GetBytes(RmlUi.Text(source));

    internal static void Validate(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
    {
        if (indices.IsEmpty || indices.Length % 3 != 0)
            throw new ArgumentException("Expected a non-empty list of triangles.", nameof(indices));
        foreach (var index in indices)
            if ((uint)index >= (uint)vertices.Length)
                throw new ArgumentOutOfRangeException(nameof(indices));
        foreach (var vertex in vertices)
            if (!float.IsFinite(vertex.Position.X) || !float.IsFinite(vertex.Position.Y) ||
                !float.IsFinite(vertex.TexCoord.X) || !float.IsFinite(vertex.TexCoord.Y))
                throw new ArgumentException("Vertex positions and texture coordinates must be finite.", nameof(vertices));
    }
}

/// <summary>Identifies a layer in the renderer used by a custom element.</summary>
/// <remarks>Compare identifiers from the same render callback. Renderers can reuse layer handles.</remarks>
public readonly record struct RmlElementRenderLayer
{
    private readonly nuint _handle;

    internal RmlElementRenderLayer(nuint handle) => _handle = handle;

    /// <summary>Gets whether this identifies the renderer's base layer.</summary>
    public bool IsBaseLayer => _handle == 0;

    /// <summary>Checks whether this layer matches a handle already supplied by the renderer.</summary>
    /// <param name="rendererHandle">Handle from this callback's renderer, with zero identifying the base layer.</param>
    /// <returns>Whether both values identify the same layer.</returns>
    public bool Matches(nuint rendererHandle) => _handle == rendererHandle;
}

/// <summary>A snapshot of the native drawing state for a custom element.</summary>
/// <param name="ViewportSize">Render manager viewport size in pixels.</param>
/// <param name="Scissor">The effective viewport-relative scissor rectangle, or null when disabled.</param>
/// <param name="Transform">The matrix applied after the native geometry translation.</param>
/// <param name="HasClipMask">Whether the native render manager has an active clip mask.</param>
public readonly record struct RmlElementRenderState(Vector2 ViewportSize, RmlClip? Scissor, Matrix4x4 Transform, bool HasClipMask)
{
    /// <summary>Gets the target for the current draw, or the base layer when no offscreen handle is active.</summary>
    public RmlElementRenderLayer TopLayer { get; internal init; }

    /// <summary>Gets the layer immediately below the current target, or the base layer when there is no offscreen layer underneath.</summary>
    public RmlElementRenderLayer NextLayer { get; internal init; }
}

/// <summary>Temporary drawing context for a custom element.</summary>
/// <remarks>Only valid during the synchronous render callback. Coordinates are relative to the element's content box.
/// The native render manager applies the element's current transform and clipping state.</remarks>
// Native callback pointers are borrowed in this ref struct; Draw pins validated spans only for the call.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    private readonly RmlUi _owner;
    private readonly nint _writer;
    private readonly delegate* unmanaged[Cdecl]<nint, ulong, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> _draw;
    private readonly ElementRenderOperations* _operations;

    internal RmlElementRenderContext(RmlUi owner, Vector2 size, nint writer,
        delegate* unmanaged[Cdecl]<nint, ulong, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> draw,
        ElementRenderOperations* operations)
    {
        _owner = owner;
        Size = size;
        _writer = writer;
        _draw = draw;
        _operations = operations;
    }

    /// <summary>Computed content box size in pixels.</summary>
    public Vector2 Size { get; }

    /// <summary>Reads the current viewport, clipping, transform and layer identifiers without borrowing native resources.</summary>
    public RmlElementRenderState State
    {
        get
        {
            Guard();
            ElementRenderStateData data = default;
            CheckState(_operations->ReadState(_writer, &data));
            return data.Snapshot();
        }
    }

    /// <summary>Restricts subsequent draws to a viewport-relative rectangle in pixels.</summary>
    /// <param name="region">The rectangle to intersect with the current scissor and viewport. A zero width or height draws nothing.</param>
    /// <remarks>The callback's original drawing state is restored after the callback returns.</remarks>
    public void IntersectScissor(RmlClip region)
    {
        Guard();
        if (region.Width < 0 || region.Height < 0) throw new ArgumentOutOfRangeException(nameof(region));
        CheckState(_operations->IntersectScissor(_writer, region.X, region.Y, region.Width, region.Height));
    }

    /// <summary>Replaces the transform for subsequent custom draws.</summary>
    /// <param name="transform">A finite matrix using the <see cref="Matrix4x4"/> convention.</param>
    /// <remarks>Geometry is still translated to the element's content box before this matrix is applied. The callback's original transform is restored after the callback returns.</remarks>
    public void SetTransform(Matrix4x4 transform)
    {
        Guard();
        foreach (float component in MemoryMarshal.CreateReadOnlySpan(ref transform.M11, 16))
            if (!float.IsFinite(component)) throw new ArgumentOutOfRangeException(nameof(transform));
        CheckState(_operations->SetTransform(_writer, &transform));
    }

    /// <summary>Replaces the current scissor and clip mask with those of this element or its ancestor.</summary>
    /// <param name="ancestorDepth">Zero for this element, one for its parent, and so on, up to the owning document.</param>
    /// <param name="forceClipSelf">Whether to also clip to the target's border box, including rounded or transformed masks.</param>
    /// <returns>False if the requested ancestor is not in this document or has no render context.</returns>
    /// <remarks>This replaces, rather than intersects with, the current clip. RestoreDrawingState restores the inherited clip and mask.
    /// Geometry still draws relative to this custom element's content box.</remarks>
    public bool TryApplyElementClipping(int ancestorDepth = 0, bool forceClipSelf = false)
    {
        Guard();
        if (ancestorDepth < 0) throw new ArgumentOutOfRangeException(nameof(ancestorDepth));
        var result = _operations->ApplyElementClip(_writer, ancestorDepth, forceClipSelf ? 1 : 0);
        if (result < 0) throw new RmlException("RmlUi could not apply the element's clipping region.");
        return result != 0;
    }

    /// <summary>Replaces the current scissor and clip mask with those of an element rendered in this pass.</summary>
    /// <param name="target">An attached element in the same context and render manager.</param>
    /// <param name="forceClipSelf">Whether to also clip to the target's border box, including rounded or transformed masks.</param>
    /// <returns>False if the target has not rendered in this pass or is unavailable.</returns>
    /// <remarks>An offscreen drawing target remains clipped to the region cleared at its creation.
    /// Geometry still draws relative to this custom element's content box. Use <see cref="RestoreDrawingState"/>
    /// to restore the inherited state.</remarks>
    public bool TryApplyElementClipping(RmlElement target, bool forceClipSelf = false)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(target);
        var id = target.GetRenderStateTargetId(_owner);
        if (id == 0) return false;
        var result = _operations->ApplyTargetClip(_writer, id, forceClipSelf ? 1 : 0);
        if (result < 0) throw new RmlException("RmlUi could not apply the element's clipping region.");
        return result != 0;
    }

    /// <summary>Applies the accumulated native CSS transform of this element or its ancestor for subsequent draws.</summary>
    /// <param name="ancestorDepth">Zero for this element, one for its parent, and so on, up to the owning document.</param>
    /// <returns>False if the requested ancestor is not in this document or has no render context.</returns>
    /// <remarks>Geometry translation remains relative to the custom element's content box.</remarks>
    public bool TryApplyElementTransform(int ancestorDepth = 0)
    {
        Guard();
        if (ancestorDepth < 0) throw new ArgumentOutOfRangeException(nameof(ancestorDepth));
        var result = _operations->ApplyElementTransform(_writer, ancestorDepth);
        if (result < 0) throw new RmlException("RmlUi could not apply the element's transform.");
        return result != 0;
    }

    /// <summary>Applies the accumulated native CSS transform of an element rendered in this pass.</summary>
    /// <param name="target">An attached element in the same context and render manager.</param>
    /// <returns>False if the target has not rendered in this pass or is unavailable.</returns>
    /// <remarks>Geometry translation remains relative to the custom element's content box.</remarks>
    public bool TryApplyElementTransform(RmlElement target)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(target);
        var id = target.GetRenderStateTargetId(_owner);
        if (id == 0) return false;
        var result = _operations->ApplyTargetTransform(_writer, id);
        if (result < 0) throw new RmlException("RmlUi could not apply the element's transform.");
        return result != 0;
    }

    /// <summary>Restores the scissor, clip mask and transform inherited by the current drawing-state scope, layer or callback.</summary>
    public void RestoreDrawingState()
    {
        Guard();
        CheckState(_operations->ResetState(_writer));
    }

    private static void CheckState(int status)
    {
        if (status == 0) throw new RmlException("The custom element drawing state is unavailable.");
    }

    /// <summary>Draws indexed triangles in this element's content coordinates, optionally with a file texture.</summary>
    /// <remarks>This draw creates temporary native geometry. The spans are copied synchronously.
    /// A relative texture source is resolved against the document.</remarks>
    public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, string? textureSource = null)
    {
        Guard();
        RmlElementGeometry.Validate(vertices, indices);
        Draw(0, vertices, indices, RmlElementGeometry.EncodeSource(textureSource));
    }

    /// <summary>Draws a mesh and retains its native geometry for reuse by this element.</summary>
    /// <param name="geometry">Retained mesh description to draw in the element's content coordinates.</param>
    public void Draw(RmlElementGeometry geometry)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(geometry);
        Draw(geometry.Id, geometry.Vertices, geometry.Indices, geometry.Source);
    }

    private void Guard()
    {
        if (_writer == 0) throw new InvalidOperationException("The render context is available only during the custom element render callback.");
    }

    private void Draw(ulong id, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, ReadOnlySpan<byte> source)
    {
        fixed (RmlVertex* v = vertices)
        fixed (int* i = indices)
        fixed (byte* s = source)
            if (_draw(_writer, id, v, (nuint)vertices.Length, i, (nuint)indices.Length, s, (nuint)source.Length) == 0)
                throw new RmlException("RmlUi rejected the custom element geometry or its texture.");
    }
}

public sealed partial class RmlUi
{
    private sealed record CustomElementInstance(IRmlCustomElement Behavior, object? ScriptObject);

    private readonly Dictionary<long, Func<RmlElementInstantiation, IRmlCustomElement?>> _elementFactories = [];
    private readonly Dictionary<long, CustomElementInstance> _customElements = [];
    private long _nextElementFactory;
    private long _nextCustomElement;

    /// <summary>Checks whether the given tag has an explicitly registered native instancer rather than the wildcard fallback.</summary>
    public bool HasElementInstancer(string tag)
    {
        Guard();
        return Check(Native.HasElementInstancer(Name(tag))) != 0;
    }

    /// <summary>Registers a factory for a custom native element tag for this session.</summary>
    /// <param name="tag">A unique lower-case element tag. Existing native instancers cannot be replaced.</param>
    /// <param name="factory">Creates per-element managed behavior, or returns null to reject creation.</param>
    /// <remarks>Register before loading documents using this tag. The registration remains until session shutdown.
    /// Both factory and behavior callbacks are synchronous and must not re-enter RmlUi.</remarks>
    public RmlUi RegisterElementInstancer(string tag, Func<RmlElementInstantiation, IRmlCustomElement?> factory) =>
        SetManagedElementInstancer(tag, factory, replace: false);

    /// <summary>Replaces the active managed factory for an existing custom tag for future element creation.</summary>
    /// <param name="tag">A lower-case tag with an active factory installed by this session.</param>
    /// <param name="factory">Creates per-element managed behavior, or returns null to reject creation.</param>
    /// <remarks>Existing elements and direct clones of them retain their original factory. Earlier factories stay alive until
    /// session shutdown. Callbacks are synchronous and must not re-enter RmlUi.</remarks>
    /// <exception cref="RmlException">The tag has no active managed instancer.</exception>
    public RmlUi ReplaceElementInstancer(string tag, Func<RmlElementInstantiation, IRmlCustomElement?> factory) =>
        SetManagedElementInstancer(tag, factory, replace: true);

    private RmlUi SetManagedElementInstancer(string tag, Func<RmlElementInstantiation, IRmlCustomElement?> factory, bool replace)
    {
        Guard();
        Name(tag);
        ArgumentNullException.ThrowIfNull(factory);
        if (!char.IsAsciiLetterLower(tag[0]) ||
            tag.Any(c => !(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '-' or '_')))
            throw new ArgumentException("Expected a lower-case custom element tag.", nameof(tag));

        var token = checked(++_nextElementFactory);
        _elementFactories.Add(token, factory);
        try
        {
            if (replace)
                Check(Native.ReplaceElementInstancer(tag, token, Callbacks.ElementCreateCallback,
                    Callbacks.ElementReleaseCallback, Callbacks.ElementNotifyCallback,
                    Callbacks.ElementIntrinsicCallback, Callbacks.ElementDefaultActionCallback, Callbacks.ElementRenderCallback,
                    Callbacks.ElementBaselineCallback, Callbacks.ElementHitTestCallback));
            else
                Check(Native.RegisterElementInstancerWithHitTest(tag, token, Callbacks.ElementCreateCallback,
                    Callbacks.ElementReleaseCallback, Callbacks.ElementNotifyCallback,
                    Callbacks.ElementIntrinsicCallback, Callbacks.ElementDefaultActionCallback, Callbacks.ElementRenderCallback,
                    Callbacks.ElementBaselineCallback, Callbacks.ElementHitTestCallback));
        }
        catch
        {
            _elementFactories.Remove(token);
            throw;
        }
        return this;
    }

    internal long CreateCustomElement(long factory, RmlElementInstantiation instance, out CustomElementFeatures features)
    {
        features = CustomElementFeatures.None;
        var behavior = _elementFactories[factory](instance);
        if (behavior is null) return 0;
        try
        {
            var scriptObject = behavior.ScriptObject;
            var token = checked(++_nextCustomElement);
            _customElements.Add(token, new(behavior, scriptObject));
            if (scriptObject is not null) features |= CustomElementFeatures.ScriptObject;
            if (behavior is IRmlDefaultActionPolicy) features |= CustomElementFeatures.DefaultActionPolicy;
            if (behavior is IRmlCustomElementMarkup) features |= CustomElementFeatures.InnerMarkup;
            return token;
        }
        catch (Exception error)
        {
            Capture(error);
            try { behavior.OnRelease(); }
            catch (Exception cleanupError) { Capture(cleanupError); }
            return 0;
        }
    }

    internal IRmlCustomElement GetCustomElement(long token) => _customElements[token].Behavior;

    internal object? GetCustomElementScriptObject(long token) => token == 0 ? null : _customElements[token].ScriptObject;

    internal void ReleaseCustomElement(long token)
    {
        if (_customElements.Remove(token, out var instance)) instance.Behavior.OnRelease();
    }
}

public sealed partial class RmlElement
{
    /// <summary>Marks this managed custom element's owning document for layout.</summary>
    /// <remarks>Call after changing managed state that affects intrinsic dimensions or baseline, then update the
    /// context to reflow the document. Call on the session thread outside native callbacks.</remarks>
    /// <returns>This element.</returns>
    /// <exception cref="RmlException">The element is not a managed custom element or no longer exists.</exception>
    public RmlElement InvalidateCustomLayout() => Changed(Native.InvalidateCustomLayout(Id));

    /// <summary>Gets the CLR object associated with this custom element at creation, or null.</summary>
    /// <returns>The associated object by reference. Unassociated custom elements and built-in elements return null.</returns>
    /// <remarks>This operation follows the element's lifetime and session thread. The object can be retained
    /// independently. No native script pointer is exposed.</remarks>
    public object? GetScriptObject() => Ui.GetCustomElementScriptObject(Ui.Check(Native.ElementScriptObject(Id)));
}
