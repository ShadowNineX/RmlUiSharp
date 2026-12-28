using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Describes a data binding declared on an element when RmlUi attaches it to a model.</summary>
/// <param name="Expression">The native view expression or controller destination address.</param>
/// <param name="Modifier">The optional view modifier or the controller event name.</param>
/// <param name="TagName">The tag of the element declaring the binding.</param>
/// <param name="ElementId">The element's ID at binding time, or an empty string.</param>
public readonly record struct RmlDataBindingContext(string Expression, string Modifier, string TagName, string ElementId);

/// <summary>Projects a native data expression onto its element.</summary>
/// <remarks>Callbacks are synchronous on the session thread and cannot re-enter RmlUi.</remarks>
public interface IRmlCustomDataView
{
    /// <summary>Receives the evaluated value when RmlUi updates the binding.</summary>
    /// <param name="value">The native expression result as a managed value.</param>
    /// <returns>An element change, or null to leave the element alone.</returns>
    RmlDataViewMutation? Update(object? value);

    /// <summary>Releases resources owned by this binding when its native instance is destroyed.</summary>
    void OnRelease() { }
}

/// <summary>Handles the configured native event for an element and optionally writes its data variable.</summary>
/// <remarks>Callbacks are synchronous on the session thread and cannot re-enter RmlUi.</remarks>
public interface IRmlCustomDataController
{
    /// <summary>Receives an event targeting the bound element.</summary>
    /// <param name="eventData">A snapshot of the event at the controller's dispatch phase.</param>
    /// <param name="currentValue">The current value of the resolved data variable.</param>
    /// <returns>A replacement variant, or null to leave the variable alone.</returns>
    object? ProcessEvent(RmlEvent eventData, object? currentValue);

    /// <summary>Releases resources owned by this binding when its native instance is destroyed.</summary>
    void OnRelease() { }
}

/// <summary>A local element change that a data view can return to RmlUi.</summary>
public sealed class RmlDataViewMutation
{
    internal enum Operation { SetAttribute = 1, RemoveAttribute, ToggleClass }

    internal Operation Kind { get; }
    internal string Name { get; }
    internal string Text { get; }
    internal bool Enabled { get; }

    private RmlDataViewMutation(Operation kind, string name, string text = "", bool enabled = false)
    {
        Kind = kind;
        Name = name;
        Text = text;
        Enabled = enabled;
    }

    /// <summary>Sets a string attribute on the bound element.</summary>
    /// <param name="name">Attribute name. Inline handlers and data-binding attributes are reserved.</param>
    /// <param name="value">The string value to set.</param>
    public static RmlDataViewMutation SetAttribute(string name, string value) =>
        new(Operation.SetAttribute, AttributeName(name), RmlUi.Text(value));

    /// <summary>Removes an attribute from the bound element.</summary>
    /// <param name="name">Attribute name. Inline handlers and data-binding attributes are reserved.</param>
    public static RmlDataViewMutation RemoveAttribute(string name) =>
        new(Operation.RemoveAttribute, AttributeName(name));

    /// <summary>Sets whether the bound element has a class.</summary>
    /// <param name="name">Class name.</param>
    /// <param name="enabled">Whether to add or remove the class.</param>
    public static RmlDataViewMutation ToggleClass(string name, bool enabled) =>
        new(Operation.ToggleClass, RmlUi.Name(name), enabled: enabled);

    private static string AttributeName(string name)
    {
        RmlUi.Name(name);
        if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase) || name.StartsWith("data-", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Inline handlers and data-binding attributes are reserved.", nameof(name));
        return name;
    }
}

public sealed partial class RmlUi
{
    private readonly Dictionary<ulong, Func<RmlDataBindingContext, IRmlCustomDataView?>> _dataViewFactories = [];
    private readonly Dictionary<ulong, Func<RmlDataBindingContext, IRmlCustomDataController?>> _dataControllerFactories = [];
    private readonly Dictionary<ulong, IRmlCustomDataView> _customDataViews = [];
    private readonly Dictionary<ulong, IRmlCustomDataController> _customDataControllers = [];

    /// <summary>Registers a nonstructural native data view for XML elements attached to a data model.</summary>
    /// <param name="type">Binding type used in <c>data-type-modifier</c>. Use lowercase ASCII letters, digits and underscores.</param>
    /// <param name="factory">Creates per-element state, or returns null to decline the binding.</param>
    /// <returns>This session.</returns>
    /// <remarks>Register before loading documents with the custom binding. The session owns the registration.</remarks>
    public RmlUi RegisterDataViewInstancer(string type, Func<RmlDataBindingContext, IRmlCustomDataView?> factory)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(factory);
        ulong token = checked(++_nextToken);
        _dataViewFactories.Add(token, factory);
        try
        {
            Check(Native.RegisterDataBinding(RmlUi.Name(type), token, Callbacks.DataViewCreateCallback,
                Callbacks.DataViewReleaseCallback, Callbacks.DataViewUpdateCallback, 0));
        }
        catch
        {
            _dataViewFactories.Remove(token);
            throw;
        }
        return this;
    }

    /// <summary>Registers a native data controller for target-local events on model-bound elements.</summary>
    /// <param name="type">Binding type used in <c>data-type-event</c>. Use lowercase ASCII letters, digits and underscores.</param>
    /// <param name="factory">Creates per-element state, or returns null to decline the binding.</param>
    /// <returns>This session.</returns>
    /// <remarks>Register before loading documents that use it. The attribute value specifies a native model address.</remarks>
    public RmlUi RegisterDataControllerInstancer(string type, Func<RmlDataBindingContext, IRmlCustomDataController?> factory)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(factory);
        ulong token = checked(++_nextToken);
        _dataControllerFactories.Add(token, factory);
        try
        {
            Check(Native.RegisterDataBinding(RmlUi.Name(type), token, Callbacks.DataControllerCreateCallback,
                Callbacks.DataControllerReleaseCallback, 0, Callbacks.DataControllerProcessCallback));
        }
        catch
        {
            _dataControllerFactories.Remove(token);
            throw;
        }
        return this;
    }

    internal ulong CreateDataView(ulong registration, RmlDataBindingContext binding)
    {
        if (_dataViewFactories[registration](binding) is not { } view) return 0;
        ulong token = checked(++_nextToken);
        _customDataViews.Add(token, view);
        return token;
    }

    internal ulong CreateDataController(ulong registration, RmlDataBindingContext binding)
    {
        if (_dataControllerFactories[registration](binding) is not { } controller) return 0;
        ulong token = checked(++_nextToken);
        _customDataControllers.Add(token, controller);
        return token;
    }

    internal void ReleaseDataView(ulong token)
    {
        if (_customDataViews.Remove(token, out var view)) view.OnRelease();
    }

    internal void ReleaseDataController(ulong token)
    {
        if (_customDataControllers.Remove(token, out var controller)) controller.OnRelease();
    }

    internal RmlDataViewMutation? UpdateDataView(ulong token, object? value) =>
        _callbackError is null ? _customDataViews[token].Update(value) : null;
    internal object? ProcessDataController(ulong token, RmlEvent eventData, object? value) =>
        _callbackError is null ? _customDataControllers[token].ProcessEvent(eventData, value) : null;

    private void ClearDataInstancers()
    {
        _dataViewFactories.Clear();
        _dataControllerFactories.Clear();
        _customDataViews.Clear();
        _customDataControllers.Clear();
    }
}
