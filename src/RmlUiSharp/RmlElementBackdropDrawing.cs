namespace RmlUiSharp;

/// <summary>Chooses which active native layer supplies pixels for custom backdrop compositing.</summary>
public enum RmlBackdropSource
{
    /// <summary>Samples the drawing target that will also receive the composite.</summary>
    CurrentLayer,
    /// <summary>Samples the layer immediately below the current target.</summary>
    EnclosingLayer
}

// Native operations copy the checked filter IDs before the span is unpinned.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Filters the chosen backdrop and blends it into the current drawing target.</summary>
    /// <param name="readRegion">The viewport-relative read area, including any extra pixels needed by effects such as blur.
    /// The area is clamped to the viewport.</param>
    /// <param name="filters">Filter handles from this render manager in application order.</param>
    /// <param name="source">The current drawing target or its enclosing layer.</param>
    /// <returns>False for an empty read region, unavailable source or unsupported temporary layer.</returns>
    /// <remarks>The helper applies filters in a temporary layer with stencil disabled and blends the result through the
    /// current drawing scissor and clip mask. A pooled offscreen source is usable only if this callback owns it and it
    /// was initialized throughout the viewport. The base source is the current UI backend target.</remarks>
    public bool TryCompositeBackdrop(RmlClip readRegion, scoped ReadOnlySpan<RmlCompiledFilter> filters = default,
        RmlBackdropSource source = RmlBackdropSource.CurrentLayer)
    {
        Guard();
        if (readRegion.Width <= 0 || readRegion.Height <= 0) throw new ArgumentOutOfRangeException(nameof(readRegion));
        if (!Enum.IsDefined(source)) throw new ArgumentOutOfRangeException(nameof(source));
        Span<long> ids = filters.Length <= 16 ? stackalloc long[filters.Length] : new long[filters.Length];
        CopyFilterIds(filters, ids);
        uint initialFailure = _owner.CallbackFailureVersion;
        int started;
        fixed (long* pointer = ids)
            started = _operations->BeginBackdrop(_writer, pointer, (nuint)ids.Length, (int)source,
                readRegion.X, readRegion.Y, readRegion.Width, readRegion.Height);
        if (started < 0) throw new RmlException("RmlUi could not prepare the custom backdrop.");
        if (started == 0) return false;

        int drawn = 0;
        int restored;
        int finished;
        try
        {
            if (initialFailure == _owner.CallbackFailureVersion)
                drawn = _operations->DrawBackdrop(_writer);
        }
        finally { (restored, finished) = FinishLayer(initialFailure, drawn != 0); }
        if (initialFailure != _owner.CallbackFailureVersion) return false;
        if (drawn == 0 || restored == 0 || finished == 0)
            throw new RmlException("RmlUi could not composite the custom backdrop.");
        return true;
    }
}
