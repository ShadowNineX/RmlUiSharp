namespace RmlUiSharp;

/// <summary>A renderer supplied by an optional native backend. Its resources are owned by the active session.</summary>
/// <remarks>Keep the host graphics device and context alive until session disposal or successful
/// retirement through <see cref="RmlUi.TryReleaseRenderer"/> for a secondary backend.
/// The host is responsible for GPU synchronization.</remarks>
public abstract class RmlNativeRenderer : IRmlRenderBackend, IRmlRendererRetirementState
{
    private nint _handle;
    private RmlUi? _session;
    internal RmlNativeRenderer() { }

    /// <summary>Gets the features supported by this backend.</summary>
    public abstract RmlRendererCapabilities Capabilities { get; }

    internal abstract nint CreateRenderer();
    internal abstract void DestroyRenderer(nint handle);
    internal virtual bool IsReadyToRetire => false;
    bool IRmlRendererRetirementState.IsReadyToRetire => IsReadyToRetire;

    internal nint Handle
    {
        get
        {
            if (_session is null)
                throw new InvalidOperationException("The renderer requires an active RmlUi session.");
            _session.Guard();
            return _handle;
        }
    }

    internal nint Attach(RmlUi session)
    {
        if (_session is not null)
            throw new InvalidOperationException("The renderer is already in use.");
        var handle = CreateRenderer();
        if (handle == 0)
            throw new RmlException($"Could not create {GetType().Name}. Check the host graphics device and context.");
        _handle = handle;
        _session = session;
        return handle;
    }

    internal void Detach(RmlUi session)
    {
        if (session != _session) return;
        _session = null;
        var handle = _handle;
        _handle = 0;
        DestroyRenderer(handle);
    }
}
