using System.Numerics;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Draws custom element geometry inside a nested drawing-state scope.</summary>
/// <param name="context">The drawing context with the scoped state active.</param>
public delegate void RmlElementStateDraw(scoped RmlElementRenderContext context);

/// <summary>Identifies a saved scissor, transform and ordered clip masks within one custom element render callback.</summary>
/// <remarks>The saved state expires when its layer is popped or its callback returns.
/// Copies of this value do not retain geometry or keep the session alive.</remarks>
public readonly record struct RmlElementDrawingState
{
    private readonly object _session;
    private readonly long _id;

    internal RmlElementDrawingState(RmlUi owner, long id) => (_session, _id) = (owner.RenderManagerSessionIdentity, id);
    internal long GetId(RmlUi owner) => ReferenceEquals(_session, owner.RenderManagerSessionIdentity) ? _id : 0;
}

public sealed partial class RmlUi
{
    // Callback stack addresses and renderer layer handles are both reusable.
    private long _nextDrawingStateId;
    internal long NextDrawingStateId() => checked(++_nextDrawingStateId);
}

// The checkpoint lives in the active native element writer.
public readonly unsafe ref partial struct RmlElementRenderContext // sonda-ignore: cs/unsafe-code
{
    /// <summary>Saves the current scissor, transform and clip masks without submitting renderer work.</summary>
    /// <returns>A value reusable on the same target during this callback.</returns>
    /// <remarks>The native drawing context borrows the original geometry and preserves absolute mask offsets.
    /// Capture once and reuse the result. Saved states occupy memory until the layer or callback ends.</remarks>
    public RmlElementDrawingState CaptureDrawingState()
    {
        Guard();
        long id = _owner.NextDrawingStateId();
        if (_operations->CaptureDrawingState(_writer, id) == 0)
            throw new RmlException("RmlUi could not capture the custom element's drawing state.");
        return new(_owner, id);
    }

    /// <summary>Applies a previously captured scissor, transform and clip masks on the current target.</summary>
    /// <param name="state">A state captured in this callback on the same layer.</param>
    /// <returns>False without changing state for an invalid or expired capture, a different target,
    /// or a scissor that exceeds the initialized area of an offscreen layer.</returns>
    /// <remarks>This leaves the layer stack, viewport and surrounding drawing-state checkpoints intact.
    /// A parent layer's capture becomes usable again after its child layer is popped.
    /// If the renderer rejects rollback, the bridge attempts to resubmit the previous state once. A renderer that
    /// also rejects that recovery must restore its own state before the next frame.</remarks>
    public bool TryApplyDrawingState(RmlElementDrawingState state)
    {
        Guard();
        long id = state.GetId(_owner);
        if (id == 0) return false;
        uint initialFailure = _owner.CallbackFailureVersion;
        int status = _operations->ApplyDrawingState(_writer, id);
        if (status == 0) return false;
        if (status > 0)
        {
            uint beforeFinish = _owner.CallbackFailureVersion;
            var action = initialFailure == beforeFinish ? DrawingStateFinish.Commit : DrawingStateFinish.Rollback;
            int finished = _operations->FinishDrawingStateApply(_writer, action);
            if (finished == 0) throw new RmlException("RmlUi could not finish the drawing-state change.");
            if (action == DrawingStateFinish.Commit) return true;
            uint afterRollback = _owner.CallbackFailureVersion;
            if (beforeFinish != afterRollback &&
                (_operations->FinishDrawingStateApply(_writer, DrawingStateFinish.Reassert) == 0 ||
                 afterRollback != _owner.CallbackFailureVersion))
                throw new RmlException("The renderer rejected drawing-state recovery. Its state may be inconsistent.");
        }
        throw new RmlException("RmlUi could not apply the custom element's drawing state.");
    }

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
