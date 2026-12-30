using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A context-owned RmlUi data model with scalar and collection bindings.</summary>
/// <remarks>All access belongs to the creating RmlUi thread. Disposing this model detaches it from documents.</remarks>
public sealed partial class RmlDataModel : IDisposable
{
    private readonly RmlContext _context;
    private readonly RmlDataModelRegistry _registry;
    private readonly long _id;
    private bool _disposed;

    internal RmlDataModel(RmlContext context, string name, long id, RmlDataModelRegistry registry) =>
        (_context, Name, _id, _registry) = (context, name, id, registry);

    /// <summary>Gets the model name used by the RML data-model attribute.</summary>
    public string Name { get; }
    /// <summary>Gets whether this model or its owning context has been disposed.</summary>
    public bool IsDisposed => _disposed || _context.IsDisposed;

    private void Guard()
    {
        _context.Guard();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private RmlDataModel Change(bool bind, string name, int kind, string text, double number, bool boolean)
    {
        Guard();
        name = RmlUi.Name(name);
        _context.Ui.Check(bind ? Native.ModelBind(_id, name, kind, text, number, boolean) :
            Native.ModelSet(_id, name, kind, text, number, boolean));
        return this;
    }

    private static double Finite(double value)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        return value;
    }

    /// <summary>Binds a string variable to this model.</summary>
    public RmlDataModel Bind(string name, string value) => Change(true, name, 0, RmlUi.Text(value), 0, false);
    /// <summary>Binds a numeric variable to this model.</summary>
    public RmlDataModel Bind(string name, double value) => Change(true, name, 1, "", Finite(value), false);
    /// <summary>Binds a Boolean variable to this model.</summary>
    public RmlDataModel Bind(string name, bool value) => Change(true, name, 2, "", 0, value);
    /// <summary>Binds a read-only native 32-bit integer to this model.</summary>
    /// <remarks>Read the value through <see cref="Variable(string)"/> to retain its native integer type.</remarks>
    public RmlDataModel BindIntConstant(string name, int value)
    {
        Guard();
        _context.Ui.Check(Native.ModelBindIntConstant(_id, RmlUi.Name(name), value));
        return this;
    }

    /// <summary>Sets a string variable and marks it dirty for the next update.</summary>
    public RmlDataModel Set(string name, string value) => Change(false, name, 0, RmlUi.Text(value), 0, false);
    /// <summary>Sets a numeric variable and marks it dirty for the next update.</summary>
    public RmlDataModel Set(string name, double value) => Change(false, name, 1, "", Finite(value), false);
    /// <summary>Sets a Boolean variable and marks it dirty for the next update.</summary>
    public RmlDataModel Set(string name, bool value) => Change(false, name, 2, "", 0, value);

    /// <summary>Gets the current string value, including updates from RML controls.</summary>
    public string GetString(string name)
    {
        Guard(); return _context.Ui.Read(Native.ModelText(_id, RmlUi.Name(name)));
    }
    /// <summary>Gets the current numeric value, including updates from RML controls.</summary>
    public double GetNumber(string name)
    {
        Guard(); _context.Ui.Check(Native.ModelNumber(_id, RmlUi.Name(name), out var value)); return value;
    }
    /// <summary>Gets the current Boolean value, including updates from RML controls.</summary>
    public bool GetBoolean(string name)
    {
        Guard(); return _context.Ui.Check(Native.ModelBool(_id, RmlUi.Name(name))) != 0;
    }
    /// <summary>Checks whether a bound variable is dirty.</summary>
    public bool IsDirty(string name)
    {
        Guard();
        ApplyNotifications();
        return _context.Ui.Check(Native.ModelDirty(_id, RmlUi.Name(name))) != 0;
    }
    /// <summary>Marks all variables dirty for the next context update.</summary>
    public RmlDataModel DirtyAll()
    {
        Guard(); _context.Ui.Check(Native.ModelDirtyAll(_id)); return this;
    }
    internal bool MarkNativeDestroyed(long id)
    {
        if (_id != id || _disposed) return false;

        _disposed = true;
        return true;
    }

    /// <summary>Removes the model and detaches it from any documents that reference it.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (!_context.IsDisposed)
        {
            Guard();
            var status = Native.ModelRemove(_id);
            if (status >= 0 && !_disposed)
            {
                _disposed = true;
                _context.ForgetModel(this);
                DetachProperties();
            }
            _context.Ui.Check(status);
        }
        _disposed = true;
    }
}
