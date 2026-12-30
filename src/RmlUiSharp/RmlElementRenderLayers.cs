using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Selects a layer by its position in the active custom drawing stack.</summary>
/// <remarks>Each composite resolves the selector against the stack at the time of the call.
/// A selector can refer to a different layer after a push or pop.</remarks>
public readonly record struct RmlElementLayerTarget
{
    internal int Depth { get; }

    private RmlElementLayerTarget(int depth) => Depth = depth;

    /// <summary>Selects the current drawing target. This is also the default selector.</summary>
    public static RmlElementLayerTarget Current => default;

    /// <summary>Selects the layer immediately below the current target.</summary>
    public static RmlElementLayerTarget Parent => new(1);

    /// <summary>Selects the base drawing target regardless of the current stack depth.</summary>
    public static RmlElementLayerTarget Base => new(-1);

    /// <summary>Selects an enclosing layer relative to the current drawing target.</summary>
    /// <param name="depth">Zero selects the current target, one its parent, and so on.</param>
    public static RmlElementLayerTarget AtDepth(int depth)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(depth);
        return new(depth);
    }
}

/// <summary>Draws custom element geometry inside a temporary native render layer.</summary>
/// <param name="context">The drawing context with the temporary layer active.</param>
public delegate void RmlElementLayerDraw(scoped RmlElementRenderContext context);

// Filters are validated before the native call and their IDs are pinned only long enough to copy native handles.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    private enum LayerMode { Color, MaskedColor, Alpha }

    /// <summary>Draws into a temporary layer and composites it onto the enclosing layer using native filters.</summary>
    /// <param name="draw">Synchronous drawing action. It can open further temporary layers.</param>
    /// <param name="filters">Ordered compiled filters owned by this render manager.</param>
    /// <param name="blendMode">How the filtered result combines with the enclosing layer.</param>
    /// <returns>False if the backend cannot supply a layer, in which case the drawing action is skipped.</returns>
    /// <remarks>A failed drawing action discards the layer. The surrounding scissor, transform and clip mask are restored
    /// before compositing. Renderers must support native layer operations.</remarks>
    /// <exception cref="RmlException">A filter belongs to another manager or has an invalid native handle.</exception>
    public bool TryDrawLayer(RmlElementLayerDraw draw, scoped ReadOnlySpan<RmlCompiledFilter> filters = default,
        RmlBlendMode blendMode = RmlBlendMode.Blend) => TryDrawLayerCore(draw, null, filters, blendMode);

    /// <summary>Draws into a temporary offscreen render layer and discards the layer on exit.</summary>
    /// <param name="draw">Synchronous drawing action with the temporary layer active.</param>
    /// <returns>Whether the layer was available and drawing completed.</returns>
    /// <remarks>Use <see cref="TryCaptureLayerTexture"/> inside the callback to keep the result as an owned texture.
    /// The surrounding scissor, transform and clip mask are restored before the temporary layer is popped.</remarks>
    public bool TryDrawOffscreenLayer(RmlElementLayerDraw draw) =>
        TryDrawLayerCore(draw, null, default, RmlBlendMode.Blend, compositeResult: false);

    /// <summary>Composites a source onto a destination that can be the same layer.</summary>
    /// <param name="source">The base layer or an active layer opened by this drawing context.</param>
    /// <param name="destination">The base layer, an active layer opened by this context or one of the
    /// two layers exposed by the native render manager at callback entry.</param>
    /// <param name="filters">Ordered compiled filters owned by this render manager.</param>
    /// <param name="blendMode">How the filtered result combines with the destination.</param>
    /// <returns>False if a layer is unavailable, the scissor is empty or the operation would use an
    /// uncleared region of a temporary layer.</returns>
    /// <remarks>The current scissor and clip mask apply. Filters on a temporary source require a
    /// viewport-wide clear at layer creation, since filters can sample beyond the scissor. Open the source
    /// with the scissor disabled or covering the viewport to allow filtered compositing. A native layer
    /// inherited at callback entry can be a destination. Its initialized region is unavailable for use as
    /// a source. The draw takes effect immediately and preserves the active stack. If a later drawing action
    /// throws, a composite already written to the base or an enclosing layer remains there. Requires
    /// renderer support for layer compositing and sampling the selected source.</remarks>
    /// <exception cref="RmlException">A filter belongs to another manager or has an invalid native handle.</exception>
    public bool TryCompositeLayers(RmlElementLayerTarget source, RmlElementLayerTarget destination,
        scoped ReadOnlySpan<RmlCompiledFilter> filters = default, RmlBlendMode blendMode = RmlBlendMode.Blend)
    {
        const int needsViewportScissor = 2;
        Guard();
        if (!Enum.IsDefined(blendMode)) throw new ArgumentOutOfRangeException(nameof(blendMode));
        Span<long> ids = filters.Length <= 16 ? stackalloc long[filters.Length] : new long[filters.Length];
        CopyFilterIds(filters, ids);
        uint initialFailure = _owner.CallbackFailureVersion;
        int status;
        fixed (long* pointer = ids)
        {
            status = _operations->CompositeLayers(_writer, source.Depth, destination.Depth, pointer, (nuint)ids.Length, (int)blendMode);
            if (status == needsViewportScissor)
            {
                ElementRenderStateData state = default;
                CheckState(_operations->ReadState(_writer, &state));
                try
                {
                    if (_operations->ReplaceScissor(_writer, 1, 0, 0, state.ViewportWidth, state.ViewportHeight) == 0)
                        status = -1;
                    else if (initialFailure == _owner.CallbackFailureVersion)
                        status = _operations->CompositeLayers(_writer, source.Depth, destination.Depth, pointer, (nuint)ids.Length, (int)blendMode);
                }
                finally
                {
                    if (_operations->ReplaceScissor(_writer, 0, 0, 0, 0, 0) == 0) status = -1;
                }
            }
        }
        if (initialFailure != _owner.CallbackFailureVersion) return false;
        if (status < 0) throw new RmlException("RmlUi could not composite the selected layers.");
        return status == 1;
    }

    /// <summary>Applies filters in place to the current offscreen layer.</summary>
    /// <param name="filters">Ordered compiled filters owned by this render manager.</param>
    /// <returns>False when there is no eligible layer or the current scissor is empty.</returns>
    /// <remarks>The layer must have been opened by this drawing context and cleared across the viewport.
    /// The current scissor and clip mask apply to the filtered output. Use <see cref="TryCaptureLayerTexture"/>
    /// afterward to capture the filtered pixels, or keep drawing into the same layer.</remarks>
    /// <exception cref="RmlException">A filter belongs to another manager or has an invalid native handle.</exception>
    public bool TryFilterCurrentLayer(scoped ReadOnlySpan<RmlCompiledFilter> filters)
    {
        Guard();
        Span<long> ids = filters.Length <= 16 ? stackalloc long[filters.Length] : new long[filters.Length];
        CopyFilterIds(filters, ids);
        uint initialFailure = _owner.CallbackFailureVersion;
        fixed (long* pointer = ids)
        {
            int status = _operations->FilterCurrentLayer(_writer, pointer, (nuint)ids.Length);
            if (status < 0) throw new RmlException("RmlUi could not filter this layer.");
            return status != 0 && initialFailure == _owner.CallbackFailureVersion;
        }
    }

    /// <summary>Draws content and an alpha mask into separate layers and composites the masked result.</summary>
    /// <param name="draw">Draws the content to be filtered and masked.</param>
    /// <param name="drawMask">Draws the mask. Only its alpha controls the final coverage.</param>
    /// <param name="filters">Ordered filters owned by this manager and applied before masking.</param>
    /// <param name="blendMode">How the masked result combines with the enclosing layer.</param>
    /// <returns>False if the backend cannot allocate either layer or capture a mask. No content is composited in that case.</returns>
    /// <remarks>Both layers start transparent and inherit the enclosing drawing state. Mask artwork is discarded after capture.
    /// A failed drawing action discards both layers. The mask exists through this one composite and is released before returning.</remarks>
    public bool TryDrawMaskedLayer(RmlElementLayerDraw draw, RmlElementLayerDraw drawMask,
        scoped ReadOnlySpan<RmlCompiledFilter> filters = default, RmlBlendMode blendMode = RmlBlendMode.Blend)
    {
        ArgumentNullException.ThrowIfNull(drawMask);
        return TryDrawLayerCore(draw, drawMask, filters, blendMode);
    }

    private bool TryDrawLayerCore(RmlElementLayerDraw draw, RmlElementLayerDraw? drawMask,
        scoped ReadOnlySpan<RmlCompiledFilter> filters, RmlBlendMode blendMode, bool compositeResult = true)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(draw);
        if (!Enum.IsDefined(blendMode)) throw new ArgumentOutOfRangeException(nameof(blendMode));
        Span<long> ids = filters.Length <= 16 ? stackalloc long[filters.Length] : new long[filters.Length];
        CopyFilterIds(filters, ids);

        uint initialFailure = _owner.CallbackFailureVersion;
        int started;
        var mode = drawMask is null ? LayerMode.Color : LayerMode.MaskedColor;
        fixed (long* pointer = ids)
            started = _operations->BeginLayer(_writer, pointer, (nuint)ids.Length, (int)blendMode, (int)mode);
        if (started < 0) throw new RmlException("RmlUi could not start a layer with these filters.");
        if (started == 0) return false;

        bool completed = false;
        int restored;
        int finished;
        try
        {
            if (initialFailure == _owner.CallbackFailureVersion)
            {
                draw(this);
                completed = initialFailure == _owner.CallbackFailureVersion &&
                    (drawMask is null || DrawAlphaMask(drawMask, initialFailure));
            }
        }
        finally { (restored, finished) = FinishLayer(initialFailure, completed && compositeResult); }
        if (initialFailure != _owner.CallbackFailureVersion) return false;
        if (restored == 0 || finished == 0) throw new RmlException("RmlUi could not restore or composite the drawing layer.");
        return completed;
    }

    private void CopyFilterIds(ReadOnlySpan<RmlCompiledFilter> filters, Span<long> ids)
    {
        for (int i = 0; i < filters.Length; i++)
        {
            var filter = filters[i];
            ArgumentNullException.ThrowIfNull(filter);
            ids[i] = filter.GetDrawHandle(_owner);
        }
    }

    private (int Restored, int Finished) FinishLayer(uint initialFailure, bool composite)
    {
        bool apply = composite && initialFailure == _owner.CallbackFailureVersion;
        int restored = _operations->RestoreLayerState(_writer, apply ? 1 : 0);
        apply = apply && restored != 0 && initialFailure == _owner.CallbackFailureVersion;
        return (restored, _operations->EndLayer(_writer, apply ? 1 : 0));
    }

    private bool DrawAlphaMask(RmlElementLayerDraw draw, uint initialFailure)
    {
        // The separate mask starts with the same inherited state as the content.
        int restored = _operations->RestoreLayerState(_writer, 0);
        if (initialFailure != _owner.CallbackFailureVersion) return false;
        if (restored == 0) throw new RmlException("RmlUi could not restore drawing state before masking.");

        int started = _operations->BeginLayer(_writer, null, 0, (int)RmlBlendMode.Blend, (int)LayerMode.Alpha);
        if (started < 0) throw new RmlException("RmlUi could not start the alpha mask layer.");
        if (started == 0) return false;
        int captured = 0;
        int finished;
        try
        {
            if (initialFailure == _owner.CallbackFailureVersion)
            {
                draw(this);
                if (initialFailure == _owner.CallbackFailureVersion) captured = _operations->CaptureMask(_writer);
            }
        }
        finally
        {
            restored = _operations->RestoreLayerState(_writer, 0);
            finished = _operations->EndLayer(_writer, 0);
        }
        if (initialFailure != _owner.CallbackFailureVersion) return false;
        if (captured < 0 || restored == 0 || finished == 0)
            throw new RmlException("RmlUi could not capture or clean up the alpha mask layer.");
        return captured != 0;
    }
}
