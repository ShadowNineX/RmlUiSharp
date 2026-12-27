using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Identifies the objects in a collection bound to an RML array of structures.</summary>
/// <typeparam name="TRow">A reference type with public scalar properties marked with <see cref="RmlBindAttribute"/>.</typeparam>
/// <remarks>The generator supplies this attribute on partial properties. Specify it alongside
/// <see cref="RmlBindAttribute"/> for a handwritten collection property, including a getter-only list.</remarks>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RmlRowTypeAttribute<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TRow>
    : Attribute, IRmlRowType where TRow : class
{
    RmlProperty IRmlRowType.Create(object source, PropertyInfo property, string name)
    {
        if (property.PropertyType.IsValueType || !typeof(IReadOnlyList<TRow>).IsAssignableFrom(property.PropertyType))
            throw new ArgumentException($"'{property.Name}' must implement IReadOnlyList<{typeof(TRow).Name}>.", nameof(source));
        var get = property.GetMethod!.CreateDelegate<Func<IReadOnlyList<TRow>?>>(source);
        return RmlProperty.FromRows(name, property.Name, get);
    }
}

internal interface IRmlRowType
{
    RmlProperty Create(object source, PropertyInfo property, string name);
}

public sealed partial class RmlDataModel
{
    /// <summary>Binds a collection of objects as an RML array with named members, such as <c>players[0].name</c>.</summary>
    /// <typeparam name="T">Row type with public scalar properties marked with <see cref="RmlBindAttribute"/>.</typeparam>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="items">Collection of non-null rows. The model observes collection and row change notifications.</param>
    /// <returns>This model.</returns>
    /// <remarks>A public setter enables RML to edit a row member. Objects with no notification support
    /// require <see cref="DirtyVariable"/> after changes made outside RmlUi.</remarks>
    public RmlDataModel BindRows<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        string name, IReadOnlyList<T> items) where T : class
    {
        Guard();
        ArgumentNullException.ThrowIfNull(items);
        AttachProperty(RmlProperty.FromRows(RmlUi.Name(name), "", () => items));
        return this;
    }

    private void AttachRows(RmlProperty root, List<RmlProperty> members)
    {
        var ui = _context.Ui;
        ui.Check(Native.ModelRowBegin(_id, root.Token));
        try
        {
            foreach (var member in members)
            {
                member.Token = ui.RegisterProperty(member);
                ui.Check(Native.ModelRowMember(_id, root.Token, member.Name, member.Kind, member.Token, member.Setter is not null));
            }
            ui.Check(Native.ModelRowBind(_id, root.Token, root.Name));
        }
        catch
        {
            ui.Check(Native.ModelRowCancel(_id, root.Token));
            throw;
        }
    }
}

internal sealed partial class RmlProperty
{
    internal List<RmlProperty>? Members { get; private init; }

    internal static RmlProperty FromRows<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        string name, string member, Func<IReadOnlyList<T>?> get) where T : class
    {
        var rows = new RmlRows<T>(get);
        var members = new List<RmlProperty>();
        foreach (var (property, variable) in FindBindings<T>())
            members.Add(RowMember(rows, property, variable));
        if (members.Count == 0)
            throw new ArgumentException($"No public [RmlBind] properties found on {typeof(T).Name}.");

        var root = new RmlProperty(name, member, 0, null, null) { Collection = rows, Members = members };
        rows.Changed = () => Volatile.Write(ref root.Pending, 1);
        return root;
    }

    private static RmlProperty RowMember<T>(RmlRows<T> rows, PropertyInfo property, string variable) where T : class
    {
        RmlProperty Bind<TValue>()
        {
            var get = property.GetMethod!.CreateDelegate<Func<T, TValue>>();
            var set = WritableSetter(property)?.CreateDelegate<Action<T, TValue>>();
            TValue Read(int index) => get(rows.Read(index));
            Func<int, TValue, bool>? write = set is null ? null : (index, value) =>
            {
                set(rows.Read(index), value);
                return true;
            };
            return new(variable, property.Name, ScalarKind<TValue>(), Read, write);
        }

        var type = property.PropertyType;
        if (type == typeof(string)) return Bind<string>();
        if (type == typeof(double)) return Bind<double>();
        if (type == typeof(float)) return Bind<float>();
        if (type == typeof(int)) return Bind<int>();
        if (type == typeof(bool)) return Bind<bool>();
        throw new NotSupportedException($"Row member '{property.Name}' must be a supported scalar.");
    }
}

internal sealed class RmlRows<T>(Func<IReadOnlyList<T>?> get) : RmlCollection<T>(get) where T : class
{
    // One subscription per object, even when it occurs more than once in the list.
    private HashSet<INotifyPropertyChanged> _observed = new(ReferenceEqualityComparer.Instance);
    private HashSet<INotifyPropertyChanged> _next = new(ReferenceEqualityComparer.Instance);

    protected override void RefreshItems(IReadOnlyList<T> items)
    {
        var count = items.Count;
        _next.Clear();
        for (var index = 0; index < count; index++)
        {
            var row = items[index] ?? throw new ArgumentException($"Row {index} is null.");
            if (row is INotifyPropertyChanged source) _next.Add(source);
        }
        foreach (var previous in _observed)
            if (!_next.Contains(previous)) previous.PropertyChanged -= RowChanged;
        foreach (var current in _next)
            if (!_observed.Contains(current)) current.PropertyChanged += RowChanged;
        (_observed, _next) = (_next, _observed);
        _next.Clear();
    }

    private void RowChanged(object? sender, PropertyChangedEventArgs args) => Changed?.Invoke();

    public override void Dispose()
    {
        foreach (var source in _observed) source.PropertyChanged -= RowChanged;
        _observed.Clear();
        _next.Clear();
        base.Dispose();
    }
}
