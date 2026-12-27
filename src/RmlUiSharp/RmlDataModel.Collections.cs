using System.Collections.Specialized;

namespace RmlUiSharp;

public sealed partial class RmlDataModel
{
    /// <summary>Binds a collection to an RML array for indexed expressions and <c>data-for</c>.</summary>
    /// <typeparam name="T">A string, Boolean, integer, single or double.</typeparam>
    /// <param name="name">Name of the RML variable.</param>
    /// <param name="items">Collection retained for the lifetime of the binding.</param>
    /// <returns>This model.</returns>
    /// <remarks>Changes from <see cref="INotifyCollectionChanged"/> are delivered on the next update.
    /// For plain lists and arrays call <see cref="DirtyVariable"/> after changing the contents.
    /// A mutable list also accepts assignments to individual items from RML.</remarks>
    public RmlDataModel Bind<T>(string name, IReadOnlyList<T> items)
    {
        Guard();
        ArgumentNullException.ThrowIfNull(items);
        var property = RmlProperty.FromList(RmlUi.Name(name), "", () => items);
        _context.TrackModel(this);
        AttachProperty(property);
        return this;
    }
}

internal sealed partial class RmlProperty
{
    internal IRmlCollection? Collection { get; private init; }

    internal static RmlProperty FromList<T>(string name, string member, Func<IReadOnlyList<T>?> get)
    {
        var kind = typeof(T) == typeof(string) ? 0
            : typeof(T) == typeof(bool) ? 2
            : typeof(T) == typeof(int) || typeof(T) == typeof(float) || typeof(T) == typeof(double) ? 1
            : throw new NotSupportedException($"Cannot bind a collection of {typeof(T)} to an RML array.");
        var items = new RmlCollection<T>(get);
        var property = new RmlProperty(name, member, kind, items.Read, items.Write) { Collection = items };
        items.Changed = () => Volatile.Write(ref property.Pending, 1);
        return property;
    }
}

internal interface IRmlCollection : IDisposable
{
    int Refresh();
}

internal sealed class RmlCollection<T>(Func<IReadOnlyList<T>?> get) : IRmlCollection
{
    private IReadOnlyList<T> _items = Array.Empty<T>();
    internal Action? Changed { get; set; }

    // Refresh on registration and invalidation only. The property can be replaced
    // independently of changes raised by the collection itself.
    public int Refresh()
    {
        var next = get() ?? Array.Empty<T>();
        if (!ReferenceEquals(next, _items))
        {
            if (_items is INotifyCollectionChanged previous) previous.CollectionChanged -= OnChanged;
            _items = next;
            if (_items is INotifyCollectionChanged current) current.CollectionChanged += OnChanged;
        }
        return _items.Count;
    }

    private void OnChanged(object? sender, NotifyCollectionChangedEventArgs args) => Changed?.Invoke();

    internal T Read(int index) => _items[index];

    internal bool Write(int index, T value)
    {
        if (_items is not IList<T> list || (list.IsReadOnly && list is not T[])) return false;
        list[index] = value;
        return true;
    }

    public void Dispose()
    {
        if (_items is INotifyCollectionChanged observable) observable.CollectionChanged -= OnChanged;
        _items = Array.Empty<T>();
        Changed = null;
    }
}
