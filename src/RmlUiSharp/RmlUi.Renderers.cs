using System.Runtime.ExceptionServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlUi
{
    // Slot zero is the default, including sessions that only use the DOM.
    // RmlUi can release cached resources after the last context has been removed.
    private readonly List<IRmlRenderBackend?> _renderers = [];

    internal static void ValidateRenderer(IRmlRenderBackend renderer)
    {
        if (renderer is not (IRmlRenderer or RmlNativeRenderer or RmlLegacyRendererAdapter.NativeInterface))
            throw new ArgumentException("Supply an IRmlRenderer implementation or a native backend.", nameof(renderer));
    }

    internal IRmlRenderBackend? BackendFor(int id) => _renderers[id];

    internal IRmlRenderer? RendererFor(int id) => BackendFor(id) switch
    {
        RmlLegacyRendererAdapter.NativeInterface legacy => legacy.Receiver,
        IRmlRenderer renderer => renderer,
        _ => null
    };

    internal nint AttachRenderer(int id) =>
        _renderers[id] is RmlNativeRenderer native ? native.Attach(this) : 0;

    private int FindRenderer(IRmlRenderBackend renderer)
    {
        for (int i = 0; i < _renderers.Count; i++)
            if (ReferenceEquals(_renderers[i], renderer)) return i;
        return -1;
    }

    private int RegisterRenderer(IRmlRenderBackend renderer, string contextName)
    {
        var existing = FindRenderer(renderer);
        if (existing >= 0) return existing;
        ValidateRenderer(renderer);
        if (Check(Native.ContextExists(contextName)) != 0)
            throw new RmlException($"Context already exists: {contextName}");

        var id = _renderers.Count;
        _renderers.Add(renderer);
        try
        {
            Check(Native.RegisterRenderer(id));
            return id;
        }
        catch
        {
            _renderers.RemoveAt(id);
            if (renderer is RmlNativeRenderer native) native.Detach(this);
            throw;
        }
    }

    private int MatchRenderer(IRmlRenderBackend? renderer)
    {
        if (renderer is null) return -1;
        var id = FindRenderer(renderer);
        return id >= 0 ? id : throw new ArgumentException("This session has not used the renderer.", nameof(renderer));
    }

    private void DetachRenderers()
    {
        ExceptionDispatchInfo? failure = null;
        foreach (var renderer in _renderers)
        {
            if (renderer is not RmlNativeRenderer native) continue;
            try { native.Detach(this); }
            catch (Exception ex) { failure ??= ExceptionDispatchInfo.Capture(ex); }
        }
        _renderers.Clear();
        failure?.Throw();
    }
}
