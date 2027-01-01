using System.Numerics;

namespace RmlUiSharp;

/// <summary>Draws custom element geometry inside a nested drawing-state scope.</summary>
/// <param name="context">The drawing context with the scoped state active.</param>
public delegate void RmlElementStateDraw(scoped RmlElementRenderContext context);

// The checkpoint lives in the active native element writer.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Disables scissoring and clip masks and sets the transform to identity on the current target.</summary>
    /// <remarks>The viewport, layer stack and drawing-state checkpoints are unchanged.
    /// Use <see cref="RestoreDrawingState"/> to return to the state inherited by this scope.</remarks>
    public void ResetDrawingState()
    {
        Guard();
        uint initialFailure = _owner.CallbackFailureVersion;
        // Widening a scissor first would replay the old mask into the newly exposed area.
        DisableClipMask();
        SetScissor(null);
        SetTransform(Matrix4x4.Identity);
        if (initialFailure != _owner.CallbackFailureVersion)
            throw new RmlException("RmlUi could not reset the custom element's drawing state.");
    }

    /// <summary>Draws on the current target and restores the current scissor, clip mask and transform on exit.</summary>
    /// <param name="draw">A synchronous draw action that may create nested state scopes or draw layers.</param>
    /// <remarks>Draws remain on the target when the scope exits. State is restored even if the action throws.</remarks>
    public void WithDrawingState(RmlElementStateDraw draw)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(draw);
        uint initialFailure = _owner.CallbackFailureVersion;
        if (_operations->BeginStateScope(_writer) == 0) throw new RmlException("RmlUi could not save the drawing state.");

        int restored;
        try { draw(this); }
        finally { restored = _operations->EndStateScope(_writer); }
        if (restored == 0 || initialFailure != _owner.CallbackFailureVersion)
            throw new RmlException("RmlUi could not complete the drawing-state scope.");
    }
}
