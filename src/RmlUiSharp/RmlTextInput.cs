using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Receives native text editor lifetime notifications for a host input method editor (IME).</summary>
/// <remarks>Callbacks are synchronous. Save or clear the input reference here, then read or edit it
/// on the session thread after RmlUi returns control to the host.</remarks>
public interface IRmlTextInputHandler
{
    /// <summary>Called when a text editor becomes active. Refocusing reuses the same input context.</summary>
    void OnActivate(RmlTextInputContext input);
    /// <summary>Called when the editor loses focus. The input remains valid until destruction.</summary>
    void OnDeactivate(RmlTextInputContext input);
    /// <summary>Called when the editor is destroyed. The input no longer accepts operations.</summary>
    void OnDestroy(RmlTextInputContext input);
}

/// <summary>Provides selection, composition and editing operations for one native text editor.</summary>
/// <remarks>Offsets count Unicode scalar values. Ranges include the first offset and exclude the last.
/// RmlUi owns the editor. Its lifetime can span several focus changes.</remarks>
public sealed class RmlTextInputContext
{
    private readonly RmlUi _ui;
    private readonly long _id;

    internal RmlTextInputContext(RmlUi ui, long id) => (_ui, _id) = (ui, id);

    /// <summary>Gets whether the native editor is currently active.</summary>
    public bool IsActive { get; internal set; }
    /// <summary>Gets whether RmlUi has destroyed the underlying editor.</summary>
    public bool IsDestroyed { get; internal set; }

    private void Guard()
    {
        ObjectDisposedException.ThrowIf(IsDestroyed, this);
        _ui.Guard();
    }

    /// <summary>Gets the projected screen-space bounds in pixels, or null if projection failed.</summary>
    public RmlBounds? BoundingBox
    {
        get
        {
            Guard();
            return _ui.Check(Native.InputBounds(_id, out var x, out var y, out var width, out var height)) != 0
                ? new RmlBounds(x, y, width, height) : null;
        }
    }

    /// <summary>Gets the current character selection, with an exclusive end offset.</summary>
    public (int Start, int End) SelectionRange
    {
        get
        {
            Guard();
            _ui.Check(Native.InputSelection(_id, out var start, out var end));
            return (start, end);
        }
    }

    private void ValidateRange(int start, int end)
    {
        Guard();
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);
    }

    private RmlTextInputContext Changed(long status)
    {
        _ui.Check(status);
        _ui.DispatchEvents();
        return this;
    }

    /// <summary>Selects the characters in the specified half-open range.</summary>
    public RmlTextInputContext SetSelectionRange(int start, int end)
    {
        ValidateRange(start, end);
        return Changed(Native.InputSetSelection(_id, start, end));
    }

    /// <summary>Moves the caret to a character offset and clears the selection.</summary>
    public RmlTextInputContext SetCursorPosition(int position)
    {
        Guard();
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        return Changed(Native.InputSetCursor(_id, position));
    }

    /// <summary>Replaces the specified character range directly, bypassing native input restrictions such as maximum length.</summary>
    public RmlTextInputContext SetText(string text, int start, int end)
    {
        ValidateRange(start, end);
        return Changed(Native.InputSetText(_id, RmlUi.Text(text), start, end));
    }

    /// <summary>Marks an existing range for composition. An empty range clears the composition.</summary>
    public RmlTextInputContext SetCompositionRange(int start, int end)
    {
        ValidateRange(start, end);
        return Changed(Native.InputSetComposition(_id, start, end));
    }

    /// <summary>Commits the replacement through RmlUi's input restrictions. An empty composition range has no effect.</summary>
    public RmlTextInputContext CommitComposition(string composition)
    {
        Guard();
        return Changed(Native.InputCommitComposition(_id, RmlUi.Text(composition)));
    }
}

public sealed partial class RmlContext
{
    /// <summary>Gets this context's effective managed text input handler, or null for the upstream default.</summary>
    public IRmlTextInputHandler? TextInputHandler { get; internal set; }
}

public sealed partial class RmlUi
{
    private readonly Dictionary<long, (IRmlTextInputHandler Handler, RmlTextInputContext Input)> _inputs = [];

    /// <summary>Gets the session's managed text input handler, or null for the upstream default.</summary>
    public IRmlTextInputHandler? TextInputHandler { get; }

    internal void NotifyTextInput(string owner, long id, int action)
    {
        if (!_inputs.TryGetValue(id, out var entry))
        {
            var handler = owner.Length == 0 ? TextInputHandler : _contexts[owner].TextInputHandler;
            if (action != 0 || handler is null) throw new RmlException("Unknown text input context.");
            entry = (handler, new(this, id));
            _inputs.Add(id, entry);
        }
        var (receiver, input) = entry;
        input.IsActive = action == 0;
        switch (action)
        {
            case 0:
                receiver.OnActivate(input);
                break;
            case 1:
                receiver.OnDeactivate(input);
                break;
            case 2:
                _inputs.Remove(id);
                input.IsDestroyed = true;
                receiver.OnDestroy(input);
                break;
        }
    }
}
