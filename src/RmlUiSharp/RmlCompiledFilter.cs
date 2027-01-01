using System.Runtime.InteropServices;
using RmlUiSharp.Interop;
using Parameters = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace RmlUiSharp;

public sealed partial class RmlRenderManager
{
    /// <summary>Compiles a native filter for scoped layer compositing on this manager.</summary>
    /// <param name="name">Name understood by the active render backend.</param>
    /// <param name="parameters">Named, typed filter parameters accepted by the variant bridge.</param>
    /// <returns>A unique filter with a session-owned native handle, or null if the backend rejects the filter.</returns>
    /// <remarks>Compile before entering a render callback. Apply on the same manager with
    /// <see cref="RmlElementRenderContext.TryDrawLayer"/> or <see cref="RmlDecoratorRenderContext.TryDrawRetainedMeshWithFilters"/>.
    /// Dispose the returned filter when it is no longer needed.</remarks>
    public RmlCompiledFilter? CompileFilter(string name, Parameters? parameters = null)
    {
        _context.Guard();
        name = RmlUi.Name(name);
        using var source = parameters is null ? default : new GCHandle<Parameters>(parameters);
        var ui = _context.Ui;
        long id = ui.Check(Native.CompileManagerFilter(_context.Name, _id, name,
            parameters is null ? 0 : (nuint)GCHandle<Parameters>.ToIntPtr(source)));
        return id == 0 ? null : new(this, ui, _id, id);
    }
}

/// <summary>Owns one compiled filter on the native render manager that created it.</summary>
/// <remarks>Use on the session thread. Closing all contexts and releasing the owner manager also releases this filter.
/// A context sharing its owner manager can use the filter even after the originating context closes.</remarks>
public sealed class RmlCompiledFilter : IDisposable
{
    private readonly RmlUi _ui;
    private readonly long _managerId;
    private long _id;

    internal RmlCompiledFilter(RmlRenderManager manager, RmlUi ui, long managerId, long id) =>
        (Manager, _ui, _managerId, _id) = (manager, ui, managerId, id);

    /// <summary>Gets the reference to the manager that compiled this filter.</summary>
    public RmlRenderManager Manager { get; }

    internal long GetDrawHandle(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(_id == 0 || _ui.IsDisposed, this);
        if (!ReferenceEquals(ui, _ui)) throw new ArgumentException("The filter belongs to another RmlUi session.");
        return _id;
    }

    /// <summary>Releases the compiled native resource. Call outside the render callback.</summary>
    public void Dispose()
    {
        if (_id == 0) return;
        if (!_ui.IsDisposed)
        {
            _ui.Guard();
            var status = Native.ReleaseManagerFilter(_managerId, _id);
            _id = 0;
            _ui.Check(status);
        }
        else _id = 0;
    }
}
