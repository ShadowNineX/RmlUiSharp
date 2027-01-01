using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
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
    /// <summary>Creates a model named by <see cref="RmlModelAttribute"/> using the marked properties and commands.</summary>
    /// <remarks>Public properties are discovered on the declared type. Bind before loading the corresponding documents.</remarks>
    public RmlDataModel CreateDataModel<[DynamicallyAccessedMembers(ViewMembers)] T>(T source)
        where T : class => CreateDataModel(GetAttributedModelName(source), source);

    /// <summary>Creates a model with an explicit name and binds the marked properties and commands of <paramref name="source"/>.</summary>
    /// <remarks>Changes reported through <see cref="INotifyPropertyChanged"/> are delivered on the next update. Otherwise use <see cref="RmlDataModel.DirtyVariable"/> or <see cref="RmlDataModel.DirtyAll"/>.</remarks>
    public RmlDataModel CreateDataModel<[DynamicallyAccessedMembers(ViewMembers)] T>(string name, T source)
        where T : class
    {
        Guard();
        return CreateAttributedDataModel(name, source, DefaultDataRegistry, allowMissingVariables: false);
    }

    /// <summary>Binds the marked properties and commands under the name specified by <see cref="RmlModelAttribute"/>.</summary>
    /// <param name="source">The attributed source object.</param>
    /// <param name="registry">The shared registry owned by this session.</param>
    /// <param name="allowMissingVariables">Whether views may reference variables that will be bound later.</param>
    public RmlDataModel CreateDataModelWithRegistry<[DynamicallyAccessedMembers(ViewMembers)] T>(T source,
        RmlDataModelRegistry registry, bool allowMissingVariables = false) where T : class =>
        CreateDataModelWithRegistry(GetAttributedModelName(source), source, registry, allowMissingVariables);

    /// <summary>Binds the marked properties and commands under an explicit name using a shared registry.</summary>
    /// <param name="name">The name documents use in their data-model attribute.</param>
    /// <param name="source">The attributed source object.</param>
    /// <param name="registry">The shared registry owned by this session.</param>
    /// <param name="allowMissingVariables">Whether views may reference variables that will be bound later.</param>
    public RmlDataModel CreateDataModelWithRegistry<[DynamicallyAccessedMembers(ViewMembers)] T>(string name, T source,
        RmlDataModelRegistry registry, bool allowMissingVariables = false) where T : class
    {
        Guard();
        ValidateDataModelRegistry(registry);
        return CreateAttributedDataModel(name, source, registry, allowMissingVariables);
    }

    private static string GetAttributedModelName<T>(T source) where T : class
    {
        ArgumentNullException.ThrowIfNull(source);
        return typeof(T).GetCustomAttribute<RmlModelAttribute>()?.Name
            ?? throw new ArgumentException($"Specify [RmlModel] on {typeof(T).Name} or pass an explicit model name.", nameof(source));
    }

    private RmlDataModel CreateAttributedDataModel<[DynamicallyAccessedMembers(ViewMembers)] T>(string name,
        T source, RmlDataModelRegistry registry, bool allowMissingVariables) where T : class
    {
        ArgumentNullException.ThrowIfNull(source);
        var properties = new List<RmlProperty>();
        foreach (var (property, variable) in RmlProperty.FindBindings<T>())
            properties.Add(RmlProperty.Create(source, property, variable));
        var commands = RmlDataModel.FindCommands(source);
        if (properties.Count == 0 && commands.Count == 0)
            throw new ArgumentException($"No public [RmlBind] properties or [RmlCommand] methods found on {typeof(T).Name}.", nameof(source));

        var model = CreateDataModelCore(name, registry, allowMissingVariables);
        try
        {
            model.AttachProperties(properties, source as INotifyPropertyChanged);
            foreach (var (command, binding) in commands)
                model.BindEventCallback(command, binding.Handler, binding.DirtyAllVariables);
            return model;
        }
        catch
        {
            model.Dispose();
            throw;
        }
    }

    internal void ForgetModel(RmlDataModel model)
    {
        if (_dataModels.TryGetValue(model.Name, out var current) && ReferenceEquals(model, current))
            _dataModels.Remove(model.Name);
    }

    internal RmlDataModel? MarkNativeDataModelDestroyed(long id, string name)
    {
        if (!_dataModels.TryGetValue(name, out var model) || !model.MarkNativeDestroyed(id))
            return null;

        _dataModels.Remove(name);
        return model;
    }

    internal void DetachProperties()
    {
        var models = _dataModels.Values.ToArray();
        _dataModels.Clear();
        _dataStructures.Clear();
        DefaultDataRegistry.Detach();
        Exception? failure = null;
        foreach (var model in models)
        {
            try { model.DetachProperties(); }
            catch (Exception error) { failure ??= error; }
        }
        if (failure is not null) ExceptionDispatchInfo.Throw(failure);
    }
}

public sealed partial class RmlUi
{
    private long _nextPropertyId;
    private readonly Queue<RmlDataModel> _destroyedDataModels = [];

    internal void InvalidateDataModel(long id, string contextName, string modelName)
    {
        if (_contexts.TryGetValue(contextName, out var context) &&
            context.MarkNativeDataModelDestroyed(id, modelName) is { } model)
            _destroyedDataModels.Enqueue(model);
    }

    private void DetachDestroyedDataModels()
    {
        if (_destroyedDataModels.Count == 0) return;

        // Unsubscribing managed properties can run application code. Wait until native removal returns.
        using var scope = EnterCallback();
        while (_destroyedDataModels.TryDequeue(out var model))
        {
            try { model.DetachProperties(); }
            catch (Exception error) { Capture(error); }
        }
    }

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
        foreach (var property in properties) AttachProperty(property);
        _notifications = source;
        if (source is not null) source.PropertyChanged += OnPropertyChanged;
    }

    private void AttachProperty(RmlProperty property)
    {
        // A caller-supplied schema can close the model before native binding starts.
        Guard();
        _properties ??= [];
        _properties.Add(property);
        property.Token = _context.Ui.RegisterProperty(property);
        try
        {
            if (property.Tree is { } tree)
            {
                AttachTree(property, tree);
                return;
            }
            if (property.Members is { } members)
            {
                AttachRows(property, members);
                return;
            }
            _context.Ui.Check(property.Collection is null
                ? Native.ModelBindProperty(_id, property.Name, property.Kind, property.Token, property.Setter is not null)
                : Native.ModelBindArray(_id, property.Name, property.Kind, property.Token));
        }
        catch
        {
            _properties.Remove(property);
            DetachProperty(property);
            throw;
        }
    }

    private void DetachProperty(RmlProperty property)
    {
        _context.Ui.Properties.Remove(property.Token);
        if (property.Members is { } members)
            foreach (var member in members) _context.Ui.Properties.Remove(member.Token);
        property.Collection?.Dispose();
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
        if (_properties is null) return;
        foreach (var property in _properties)
        {
            if (Volatile.Read(ref property.Pending) == 0) continue;
            Interlocked.Exchange(ref property.Pending, 0);
            try { DirtyVariable(property.Name); }
            catch
            {
                Volatile.Write(ref property.Pending, 1);
                throw;
            }
        }
    }

    internal void DetachProperties()
    {
        DetachCommands();
        DetachScalarSlots();
        DetachLiveDataTreeSlots();
        DetachDynamicDataTreeSlots();
        if (_properties is not { } properties) return;
        var notifications = _notifications;
        _properties = null;
        _notifications = null;
        Exception? failure = null;
        foreach (var property in properties)
        {
            try { DetachProperty(property); }
            catch (Exception error) { failure ??= error; }
        }
        if (notifications is not null)
        {
            try { notifications.PropertyChanged -= OnPropertyChanged; }
            catch (Exception error) { failure ??= error; }
        }
        if (failure is not null) ExceptionDispatchInfo.Throw(failure);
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
internal sealed partial class RmlProperty(string name, string member, int kind, Delegate? getter, Delegate? setter)
{
    internal string Name => name;
    internal string Member => member;
    internal int Kind => kind;
    internal Delegate? Getter => getter;
    internal Delegate? Setter => setter;
    internal Func<int, bool>? CanReadIndexed { get; init; }
    internal long Token { get; set; }
    internal int Pending;

    internal static int? GetScalarKind<T>() => typeof(T) == typeof(string) ? 0
        : typeof(T) == typeof(bool) ? 2
        : typeof(T) == typeof(int) || typeof(T) == typeof(float) || typeof(T) == typeof(double) ? 1
        : null;

    internal static int ScalarKind<T>() => GetScalarKind<T>()
        ?? throw new NotSupportedException($"Cannot bind an RML scalar of type {typeof(T)}.");

    internal static IEnumerable<(PropertyInfo Property, string Variable)> FindBindings<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy))
        {
            if (property.GetCustomAttribute<RmlBindAttribute>() is not { } binding) continue;
            var variable = RmlUi.Name(binding.Name ?? JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
            if (!names.Add(variable))
                throw new ArgumentException($"Several properties on {typeof(T).Name} bind to '{variable}'.");
            if (property.GetMethod is not { IsPublic: true, IsStatic: false } || property.GetIndexParameters().Length != 0)
                throw new ArgumentException($"'{property.Name}' must be a readable public instance property without index parameters.");
            yield return (property, variable);
        }
    }

    private static MethodInfo? WritableSetter(PropertyInfo property) =>
        property.SetMethod is { IsPublic: true } set && !set.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit))
            ? set : null;

    internal static RmlProperty Create(object source, PropertyInfo property, string name)
    {
        if (RmlGeneratedBindings.TryCreate(source, property, name) is { } generated) return generated;
        var get = property.GetMethod!;
        var set = WritableSetter(property);
        if (property.GetCustomAttributes(typeof(IRmlRowType), inherit: false) is [IRmlRowType rows])
            return rows.Create(source, property, name);
        RmlProperty Bind<T>() => new(name, property.Name, ScalarKind<T>(),
            get.CreateDelegate<Func<T>>(source), set?.CreateDelegate<Action<T>>(source));

        var type = property.PropertyType;
        if (type == typeof(string)) return Bind<string>();
        if (type == typeof(double)) return Bind<double>();
        if (type == typeof(float)) return Bind<float>();
        if (type == typeof(int)) return Bind<int>();
        if (type == typeof(bool)) return Bind<bool>();
        RmlProperty List<T>() => FromList(name, property.Name, get.CreateDelegate<Func<IReadOnlyList<T>>>(source));
        if (!type.IsValueType)
        {
            if (typeof(IReadOnlyList<string>).IsAssignableFrom(type)) return List<string>();
            if (typeof(IReadOnlyList<double>).IsAssignableFrom(type)) return List<double>();
            if (typeof(IReadOnlyList<float>).IsAssignableFrom(type)) return List<float>();
            if (typeof(IReadOnlyList<int>).IsAssignableFrom(type)) return List<int>();
            if (typeof(IReadOnlyList<bool>).IsAssignableFrom(type)) return List<bool>();
        }
        throw new NotSupportedException($"Property '{property.Name}' has unsupported type '{type}'. Use a supported scalar, a scalar list, a generated nested schema, or declare the row type for an object list.");
    }
}
