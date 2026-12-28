namespace RmlUiSharp;

/// <summary>Draws custom element geometry inside a temporary native render layer.</summary>
/// <param name="context">The drawing context with the temporary layer active.</param>
public delegate void RmlElementLayerDraw(scoped RmlElementRenderContext context);

// Filters are validated before the native call and their IDs are pinned only long enough to copy native handles.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Draws into a temporary layer and composites it onto the enclosing layer using native filters.</summary>
    /// <param name="draw">Synchronous drawing action. It can open further temporary layers.</param>
    /// <param name="filters">Ordered compiled filters owned by this render manager.</param>
    /// <param name="blendMode">How the filtered result combines with the enclosing layer.</param>
    /// <returns>False if the backend cannot supply a layer, in which case the drawing action is skipped.</returns>
    /// <remarks>A failed drawing action discards the layer. The surrounding scissor, transform and clip mask are restored
    /// before compositing. Renderers must support native layer operations.</remarks>
    /// <exception cref="RmlException">A filter belongs to another manager or has an invalid native handle.</exception>
    public bool TryDrawLayer(RmlElementLayerDraw draw, scoped ReadOnlySpan<RmlCompiledFilter> filters = default,
        RmlBlendMode blendMode = RmlBlendMode.Blend)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(draw);
        if (!Enum.IsDefined(blendMode)) throw new ArgumentOutOfRangeException(nameof(blendMode));
        Span<long> ids = filters.Length <= 16 ? stackalloc long[filters.Length] : new long[filters.Length];
        for (int i = 0; i < filters.Length; i++)
        {
            var filter = filters[i];
            ArgumentNullException.ThrowIfNull(filter);
            ids[i] = filter.GetDrawHandle(_owner);
        }

        uint initialFailure = _owner.CallbackFailureVersion;
        int started;
        fixed (long* pointer = ids)
            started = _operations->BeginLayer(_writer, pointer, (nuint)ids.Length, (int)blendMode);
        if (started < 0) throw new RmlException("RmlUi could not start a layer with these filters.");
        if (started == 0) return false;

        bool composite = false;
        int restored;
        int finished;
        try
        {
            if (initialFailure == _owner.CallbackFailureVersion)
            {
                draw(this);
                composite = initialFailure == _owner.CallbackFailureVersion;
            }
        }
        finally
        {
            bool apply = composite && initialFailure == _owner.CallbackFailureVersion;
            restored = _operations->RestoreLayerState(_writer, apply ? 1 : 0);
            apply = apply && restored != 0 && initialFailure == _owner.CallbackFailureVersion;
            finished = _operations->EndLayer(_writer, apply ? 1 : 0);
        }
        if (initialFailure != _owner.CallbackFailureVersion) return false;
        if (restored == 0 || finished == 0) throw new RmlException("RmlUi could not restore or composite the drawing layer.");
        return composite;
    }
}
