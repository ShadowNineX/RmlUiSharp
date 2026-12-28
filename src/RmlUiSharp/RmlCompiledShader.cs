using System.Runtime.InteropServices;
using RmlUiSharp.Interop;
using Parameters = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace RmlUiSharp;

public sealed partial class RmlRenderManager
{
    /// <summary>Compiles a native shader for custom element drawing on this manager.</summary>
    /// <param name="name">Name understood by the active render backend.</param>
    /// <param name="parameters">Named, typed shader parameters accepted by the variant bridge.</param>
    /// <returns>A unique shader, or null if the backend rejects the request.</returns>
    /// <remarks>Compile before entering a render callback. Use <see cref="RmlElementRenderContext.DrawWithShader(RmlCompiledShader, RmlElementGeometry)"/>
    /// to draw with the shader from a custom element. Built-in gradients require ordered stops, a usable linear axis,
    /// and a positive repeat period within the first 16 stops when repeating. Dispose the shader when finished.</remarks>
    public RmlCompiledShader? CompileShader(string name, Parameters? parameters = null)
    {
        _context.Guard();
        name = RmlUi.Name(name);
        using var source = parameters is null ? default : new GCHandle<Parameters>(parameters);
        var ui = _context.Ui;
        long id = ui.Check(Native.CompileManagerShader(_context.Name, _id, name,
            parameters is null ? 0 : (nuint)GCHandle<Parameters>.ToIntPtr(source)));
        return id == 0 ? null : new(this, ui, _id, id);
    }
}

/// <summary>Owns a compiled shader on the native render manager that created it.</summary>
/// <remarks>Use on the session thread. A context sharing its owner manager can use the shader when the originating
/// context closes. Retiring the manager or ending the session releases the native resource.</remarks>
public sealed class RmlCompiledShader : IDisposable
{
    private readonly RmlUi _ui;
    private readonly long _managerId;
    private long _id;

    internal RmlCompiledShader(RmlRenderManager manager, RmlUi ui, long managerId, long id) =>
        (Manager, _ui, _managerId, _id) = (manager, ui, managerId, id);

    /// <summary>Gets the reference to the manager that compiled this shader.</summary>
    public RmlRenderManager Manager { get; }

    internal long GetDrawHandle(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(_id == 0 || _ui.IsDisposed, this);
        if (!ReferenceEquals(ui, _ui)) throw new ArgumentException("The shader belongs to another RmlUi session.");
        return _id;
    }

    /// <summary>Releases the compiled native resource. Call outside the render callback.</summary>
    public void Dispose()
    {
        if (_id == 0) return;
        if (!_ui.IsDisposed)
        {
            _ui.Guard();
            var status = Native.ReleaseManagerShader(_managerId, _id);
            _id = 0;
            _ui.Check(status);
        }
        else _id = 0;
    }
}
