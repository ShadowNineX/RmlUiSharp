using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlRenderManager
{
    /// <summary>Creates native geometry that can be shared by custom elements on this render manager.</summary>
    /// <param name="mesh">An immutable mesh description. The vertices and indices are copied into native storage.</param>
    /// <returns>Owned geometry. Dispose it outside the render callback after its final draw.</returns>
    /// <remarks>The origin of the optional relative file texture is the document of each drawing element.
    /// Drawing can compile the geometry on first use when the backend supports it.</remarks>
    // Pins the two buffers for the native copy; no managed addresses are retained.
    public unsafe RmlGeometry MakeGeometry(RmlElementGeometry mesh) // sonda-ignore: cs/unsafe-code
    {
        _context.Guard();
        ArgumentNullException.ThrowIfNull(mesh);
        var geometry = new RmlGeometry(this, _context.Ui, _id, mesh);
        var vertices = MemoryMarshal.AsBytes(mesh.Vertices);
        fixed (byte* v = vertices)
        fixed (int* i = mesh.Indices)
            geometry.SetId(_context.Ui.Check(Native.MakeManagerGeometry(_context.Name, _id, v, (nuint)vertices.Length,
                i, (nuint)mesh.Indices.Length)));
        return geometry;
    }
}

/// <summary>Owns native geometry that multiple custom elements can draw on the same render manager.</summary>
/// <remarks>Use on the session thread. The resource can also be drawn by a sibling context after the
/// originating context closes if the manager is still in use. Retiring the manager or ending the session releases it.</remarks>
public sealed class RmlGeometry : IDisposable
{
    private readonly RmlUi _ui;
    private readonly long _managerId;
    private RmlElementGeometry? _mesh;
    private long _id;

    internal RmlGeometry(RmlRenderManager manager, RmlUi ui, long managerId, RmlElementGeometry mesh) =>
        (Manager, _ui, _managerId, _mesh) = (manager, ui, managerId, mesh);

    /// <summary>Gets the reference to the manager that made this geometry.</summary>
    public RmlRenderManager Manager { get; }

    /// <summary>Gets the immutable managed description of the current native mesh.</summary>
    /// <exception cref="ObjectDisposedException">A successful call to <see cref="ReleaseMesh"/> returned this description.</exception>
    public RmlElementGeometry Mesh => _mesh ?? throw new ObjectDisposedException(nameof(RmlGeometry));

    internal void SetId(long id) => _id = id;

    internal (long ManagerId, long GeometryId) GetDrawingIdentity(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(_id == 0 || _ui.IsDisposed, this);
        if (!ReferenceEquals(ui, _ui)) throw new ArgumentException("The geometry belongs to another RmlUi session.");
        return (_managerId, _id);
    }

    /// <summary>Replaces the mesh and releases its old compiled renderer resource.</summary>
    /// <param name="mesh">An immutable mesh description copied into native storage.</param>
    /// <remarks>Call on the session thread outside a render callback. Existing references keep drawing this geometry.
    /// The replacement compiles on its first draw. A renderer exception during release of the old handle can be
    /// reported after the replacement has committed and <see cref="Mesh"/> has changed.</remarks>
    // Both spans remain pinned until the native copy is complete.
    public unsafe void ReplaceMesh(RmlElementGeometry mesh) // sonda-ignore: cs/unsafe-code
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var (manager, geometry) = GetDrawingIdentity(_ui);
        _ui.Guard();
        var vertices = MemoryMarshal.AsBytes(mesh.Vertices);
        long status;
        fixed (byte* v = vertices)
        fixed (int* i = mesh.Indices)
            status = Native.ReplaceManagerGeometry(manager, geometry, v, (nuint)vertices.Length, i, (nuint)mesh.Indices.Length);

        // Native publication precedes the renderer release callback and its possible managed error.
        if (status >= 0) _mesh = mesh;
        _ui.Check(status);
    }

    /// <summary>Releases this geometry and returns its current immutable mesh description for reuse.</summary>
    /// <returns>The existing mesh description, including its optional file texture source.</returns>
    /// <remarks>Call on the session thread outside a render callback while the session is active.
    /// Automatic manager or session retirement leaves the description available to take.
    /// If the renderer throws while releasing the compiled resource, the geometry is consumed and the
    /// description remains available through <see cref="Mesh"/>.</remarks>
    /// <exception cref="ObjectDisposedException">This geometry already released its mesh or was explicitly disposed.</exception>
    public RmlElementGeometry ReleaseMesh()
    {
        ObjectDisposedException.ThrowIf(_id == 0, this);
        var mesh = Mesh;
        Dispose();
        _mesh = null;
        return mesh;
    }

    /// <summary>Releases the native geometry and its compiled renderer resource. Call outside the render callback.</summary>
    public void Dispose()
    {
        if (_id == 0) return;
        if (!_ui.IsDisposed)
        {
            _ui.Guard();
            var status = Native.ReleaseManagerGeometry(_managerId, _id);
            _id = 0;
            _ui.Check(status);
        }
        else _id = 0;
    }
}
