using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Specifies the phases in which an element processes a registered event's default action.</summary>
public enum RmlDefaultActionPhase
{
    /// <summary>No default action.</summary>
    None,
    /// <summary>Only the target processes the default action.</summary>
    Target = 2,
    /// <summary>The target and its ancestors process the default action.</summary>
    TargetAndBubble = 6
}

public sealed partial class RmlUi
{
    private readonly Dictionary<string, RmlContext> _contexts = [];

    private RmlContext TrackContext(string name, IRmlRenderBackend? renderer, IRmlTextInputHandler? handler)
    {
        if (!_contexts.TryGetValue(name, out var context))
            _contexts.Add(name, context = new(this, name, renderer) { TextInputHandler = handler });
        return context;
    }

    private RmlContext TrackNativeContext(string name)
    {
        if (_contexts.TryGetValue(name, out var context)) return context;
        int binding = checked((int)Check(Native.ContextTextInputBinding(name)));
        return TrackContext(name, null, _defaultTextInputHandlers[binding]);
    }

    internal void ForgetContext(string name) => _contexts.Remove(name);

    /// <summary>Gets the number of registered native contexts.</summary>
    public int ContextCount
    {
        get { Guard(); return checked((int)Check(Native.ContextCount())); }
    }

    /// <summary>Returns a registered context by name or null when none exists.</summary>
    /// <exception cref="System.Text.EncoderFallbackException"><paramref name="name"/> contains invalid UTF-16.</exception>
    public RmlContext? GetContext(string name)
    {
        Guard();
        return Check(Native.ContextExists(Utf8Text(Name(name), nameof(name)))) != 0 ? TrackNativeContext(name) : null;
    }

    /// <summary>Gets a context in native enumeration order. The order can change as contexts are added or removed.</summary>
    public RmlContext GetContext(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ContextCount);
        return TrackNativeContext(Read(Native.ContextAt(index)));
    }

    /// <summary>Removes the context and invalidates its managed documents. Returns false if the name is absent.</summary>
    public bool RemoveContext(string name)
    {
        if (GetContext(name) is not { } context) return false;
        context.Dispose();
        return true;
    }

    /// <summary>Returns a snapshot of texture source URLs known to native render managers.</summary>
    public IReadOnlyList<string> GetTextureSourceList()
    {
        Guard();
        var result = new string[checked((int)Check(Native.SnapshotTextures()))];
        for (int i = 0; i < result.Length; ++i)
            result[i] = Read(Native.TextureSource(i));
        return result;
    }

    /// <summary>Releases a matching texture. Returns false if no matching texture was released.</summary>
    /// <param name="source">The resolved texture source reported by <see cref="GetTextureSourceList"/>.</param>
    /// <param name="renderer">A renderer used by this session, or null to target all renderers.</param>
    public bool ReleaseTexture(string source, IRmlRenderBackend? renderer = null)
    {
        Guard();
        return Check(Native.ReleaseTexture(Name(source), MatchRenderer(renderer))) != 0;
    }

    /// <summary>Releases loaded and generated textures.</summary>
    /// <param name="renderer">A renderer used by this session, or null to target all renderers.</param>
    public RmlUi ReleaseTextures(IRmlRenderBackend? renderer = null)
    {
        Guard();
        Check(Native.ReleaseTextures(MatchRenderer(renderer)));
        return this;
    }

    /// <summary>Releases compiled geometry so it can be rebuilt on demand.</summary>
    /// <param name="renderer">A renderer used by this session, or null to target all renderers.</param>
    public RmlUi ReleaseCompiledGeometry(IRmlRenderBackend? renderer = null)
    {
        Guard();
        Check(Native.ReleaseCompiledGeometry(MatchRenderer(renderer)));
        return this;
    }

    /// <summary>Releases unused render managers and invalidates cached font faces.</summary>
    public RmlUi ReleaseRenderManagers()
    {
        Guard();
        Check(Native.ReleaseRenderManagers());
        return this;
    }

    /// <summary>Registers a custom event specification and returns the event identifier assigned by RmlUi.</summary>
    public int RegisterEventType(string name, bool interruptible, bool bubbles,
        RmlDefaultActionPhase defaultAction = RmlDefaultActionPhase.None)
    {
        Guard();
        if (!Enum.IsDefined(defaultAction)) throw new ArgumentOutOfRangeException(nameof(defaultAction));
        return checked((int)Check(Native.RegisterEventType(Name(name), interruptible, bubbles, (int)defaultAction)));
    }
}

public sealed partial class RmlElement
{
    /// <summary>Dispatches a named event with an optional string value, then drains managed listeners.</summary>
    /// <returns>True when native dispatch completed without cancellation or target destruction.</returns>
    public bool DispatchEvent(string type, string? value = null)
    {
        var result = Ui.Check(Native.DispatchEvent(Id, RmlUi.Name(type), RmlUi.Text(value ?? ""), value is not null));
        Ui.DispatchEvents();
        return result != 0;
    }
}
