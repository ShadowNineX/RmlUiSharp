using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Specifies the RML data-model name for a view model.</summary>
/// <param name="name">Name used in the document's data-model attribute.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface)]
public sealed class RmlModelAttribute(string name) : Attribute
{
    /// <summary>Gets the RML model name.</summary>
    public string Name { get; } = name;
}

/// <summary>Exposes a public instance property to RML. A public setter enables two-way binding.</summary>
/// <param name="name">Optional RML variable name. Defaults to the property's lower snake case name.</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RmlBindAttribute(string? name = null) : Attribute
{
    /// <summary>Gets the explicit variable name, or null to derive it from the property.</summary>
    public string? Name { get; } = name;
}

public sealed partial class RmlContext
{
    private readonly HashSet<RmlDataModel> _propertyModels = [];

    /// <summary>Creates a model named by <see cref="RmlModelAttribute"/> using only properties marked with <see cref="RmlBindAttribute"/>.</summary>
    /// <remarks>Public properties are discovered on the declared type. Bind before loading the corresponding documents.</remarks>
    public RmlDataModel CreateDataModel<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(T source)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(source);
        var name = typeof(T).GetCustomAttribute<RmlModelAttribute>()?.Name
            ?? throw new ArgumentException($"Specify [RmlModel] on {typeof(T).Name} or pass an explicit model name.", nameof(source));
        return CreateDataModel(name, source);
    }

    /// <summary>Creates a model with an explicit name and binds the marked properties of <paramref name="source"/>.</summary>
    /// <remarks>Changes reported through <see cref="INotifyPropertyChanged"/> are delivered on the next update. Otherwise use <see cref="RmlDataModel.DirtyVariable"/> or <see cref="RmlDataModel.DirtyAll"/>.</remarks>
    public RmlDataModel CreateDataModel<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(string name, T source)
        where T : class
    {
        Guard();
        ArgumentNullException.ThrowIfNull(source);
        var properties = new List<RmlProperty>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy))
        {
            if (property.GetCustomAttribute<RmlBindAttribute>() is not { } binding) continue;
            var variable = RmlUi.Name(binding.Name ?? JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
            if (!names.Add(variable))
                throw new ArgumentException($"Several properties bind to '{variable}'.", nameof(source));
            properties.Add(RmlProperty.Create(source, property, variable));
        }
        if (properties.Count == 0)
            throw new ArgumentException($"No public [RmlBind] properties found on {typeof(T).Name}.", nameof(source));

        var model = CreateDataModel(name);
        try
        {
            _propertyModels.Add(model);
            model.AttachProperties(properties, source as INotifyPropertyChanged);
            return model;
        }
        catch
        {
            model.Dispose();
            throw;
        }
    }

    internal void ForgetModel(RmlDataModel model) => _propertyModels.Remove(model);

    internal void DetachProperties()
    {
        foreach (var model in _propertyModels) model.DetachProperties();
        _propertyModels.Clear();
    }
}

public sealed partial class RmlUi
{
    private long _nextPropertyId;
    internal Dictionary<long, RmlProperty> Properties { get; } = [];

    internal long RegisterProperty(RmlProperty property)
    {
        var token = checked(++_nextPropertyId);
        Properties.Add(token, property);
        return token;
    }
}

public sealed partial class RmlDataModel
{
    private List<RmlProperty>? _properties;
    private INotifyPropertyChanged? _notifications;

    internal void AttachProperties(List<RmlProperty> properties, INotifyPropertyChanged? source)
    {
        _properties = properties;
        foreach (var property in properties)
        {
            property.Token = _context.Ui.RegisterProperty(property);
            _context.Ui.Check(Native.ModelBindProperty(_id, property.Name, property.Kind, property.Token, property.Setter is not null));
        }
        _notifications = source;
        if (source is not null) source.PropertyChanged += OnPropertyChanged;
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        // A setter can raise this event from inside RmlUi. Never re-enter the native model.
        if (_properties is not { } properties) return;
        foreach (var property in properties)
            if (string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == property.Member)
                Interlocked.Exchange(ref property.Pending, 1);
    }

    internal void ApplyNotifications()
    {
        if (_notifications is null || _properties is null) return;
        foreach (var property in _properties)
            if (Interlocked.Exchange(ref property.Pending, 0) != 0)
                DirtyVariable(property.Name);
    }

    internal void DetachProperties()
    {
        if (_properties is null) return;
        foreach (var property in _properties) _context.Ui.Properties.Remove(property.Token);
        _properties = null;
        if (_notifications is { } source) source.PropertyChanged -= OnPropertyChanged;
        _notifications = null;
    }

    /// <summary>Requests a refresh of a single RML variable on the next context update.</summary>
    /// <param name="name">RML variable name, including any alias set with <see cref="RmlBindAttribute"/>.</param>
    public RmlDataModel DirtyVariable(string name)
    {
        Guard();
        _context.Ui.Check(Native.ModelDirtyVariable(_id, RmlUi.Name(name)));
        return this;
    }
}

// Discover once during registration. Typed delegates avoid reflection and boxing in native callbacks.
internal sealed class RmlProperty(string name, string member, int kind, Delegate getter, Delegate? setter)
{
    internal string Name => name;
    internal string Member => member;
    internal int Kind => kind;
    internal Delegate Getter => getter;
    internal Delegate? Setter => setter;
    internal long Token { get; set; }
    internal int Pending;

    internal static RmlProperty Create(object source, PropertyInfo property, string name)
    {
        if (property.GetMethod is not { IsPublic: true, IsStatic: false } get || property.GetIndexParameters().Length != 0)
            throw new ArgumentException($"'{property.Name}' must be a readable public instance property without index parameters.", nameof(source));
        var set = property.SetMethod;
        if (set is not { IsPublic: true } || set.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit))) set = null;
        RmlProperty Bind<T>(int kind) => new(name, property.Name, kind,
            get.CreateDelegate<Func<T>>(source), set?.CreateDelegate<Action<T>>(source));

        var type = property.PropertyType;
        if (type == typeof(string)) return Bind<string>(0);
        if (type == typeof(double)) return Bind<double>(1);
        if (type == typeof(float)) return Bind<float>(1);
        if (type == typeof(int)) return Bind<int>(1);
        if (type == typeof(bool)) return Bind<bool>(2);
        throw new NotSupportedException($"Property '{property.Name}' has unsupported type '{type}'. Use string, bool, int, float or double.");
    }
}
