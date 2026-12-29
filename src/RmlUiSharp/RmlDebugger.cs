using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Controls the process-wide RmlUi debugger hosted by a context.</summary>
/// <remarks>The debugger is automatically shut down when its host context or session is disposed.</remarks>
public sealed class RmlDebugger : IDisposable
{
    private readonly RmlContext _host;
    private readonly long _generation;
    private bool _disposed;

    private RmlDebugger(RmlContext host, long generation) => (_host, _generation) = (host, generation);

    /// <summary>Initializes the debugger in the given host context.</summary>
    public static RmlDebugger Initialize(RmlContext host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.Guard();
        var generation = Native.DebuggerInit(host.Name);
        try { return new(host, host.Ui.Check(generation)); }
        catch when (generation > 0)
        {
            // Native initialization can succeed while a managed callback fails.
            try { host.Ui.Check(Native.DebuggerShutdown(generation)); }
            catch { /* Report the original initialization failure. */ }
            throw;
        }
    }

    private void Guard()
    {
        _host.Guard();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Gets or sets debugger visibility. The getter reflects computed visibility after the host context updates.</summary>
    /// <remarks>If the host unloads the debugger menu, this reports false and ignores writes.
    /// Dispose the debugger and initialize it again to restore the tools.</remarks>
    public bool IsVisible
    {
        get { Guard(); return _host.Ui.Check(Native.DebuggerVisible(_generation)) != 0; }
        set { Guard(); _host.Ui.Check(Native.DebuggerSetVisible(_generation, value)); }
    }

    /// <summary>Changes the context inspected by the debugger.</summary>
    public void SetContext(RmlContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Guard();
        context.Guard();
        if (!ReferenceEquals(_host.Ui, context.Ui)) throw new ArgumentException("The context belongs to another session.", nameof(context));
        _host.Ui.Check(Native.DebuggerContext(_generation, context.Name));
    }

    /// <summary>Stops inspecting the current context and keeps the debugger open on its host.</summary>
    /// <remarks>Removes the inspection hook without updating the target. Call <see cref="SetContext"/>
    /// to resume inspection. Calling this method again while detached is harmless.</remarks>
    public void ClearContext()
    {
        Guard();
        _host.Ui.Check(Native.DebuggerClearContext(_generation));
    }

    /// <summary>Shuts down the debugger early. Repeated disposal is harmless.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (!_host.IsDisposed)
        {
            Guard();
            var status = Native.DebuggerShutdown(_generation);
            if (status >= 0) _disposed = true;
            _host.Ui.Check(status);
        }
        _disposed = true;
    }
}
