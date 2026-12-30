using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlDataModel
{
    /// <summary>Binds a native structure whose scalar members can be replaced as a batch.</summary>
    /// <param name="name">The root variable name.</param>
    /// <param name="members">Initial <see cref="string"/>, <see cref="bool"/>, <see cref="int"/>,
    /// <see cref="float"/>, <see cref="double"/>, <see cref="uint"/>, <see cref="long"/>, <see cref="ulong"/>,
    /// System.Numerics vectors (two to four components), <see cref="RmlColor"/> or <see cref="RmlColorF"/> values.
    /// Numeric values and vector or color components must be finite.
    /// Member names start with an ASCII letter and contain only ASCII letters, digits and underscores.</param>
    /// <param name="writable">Whether RML and variable addresses can assign the existing scalar members.</param>
    /// <returns>This data model.</returns>
    /// <remarks>The model owns a copy of the input. Int, float and double values use native doubles.
    /// Unsigned integers, long integers, vectors and colors retain their types.
    /// The writable setting applies to the bound root for its lifetime, including replacements.</remarks>
    public RmlDataModel BindMap(string name, IReadOnlyDictionary<string, object?> members, bool writable = true) =>
        PublishMap(name, members, writable);

    /// <summary>Replaces all members of a bound map and marks its root dirty.</summary>
    /// <param name="name">The existing map root.</param>
    /// <param name="members">The complete replacement snapshot, using the same key and value rules as <see cref="BindMap"/>.</param>
    /// <returns>This data model.</returns>
    /// <remarks>Existing addresses resolve the replacement on their next operation. Failed replacements preserve the previous map.</remarks>
    public RmlDataModel ReplaceMap(string name, IReadOnlyDictionary<string, object?> members) =>
        PublishMap(name, members, writable: null);

    /// <summary>Binds an array of native structures whose scalar member names can differ between rows.</summary>
    /// <param name="name">The root variable name.</param>
    /// <param name="rows">The initial rows, using the key and value rules of <see cref="BindMap"/>.</param>
    /// <param name="writable">Whether RML and variable addresses can assign the existing scalar members.</param>
    /// <returns>This data model.</returns>
    /// <remarks>The model owns a copy of the input. Each row reflects its own members. The writable setting
    /// applies to the bound root for its lifetime, including replacements.</remarks>
    public RmlDataModel BindMapRows(string name, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, bool writable = true) =>
        PublishMapRows(name, rows, writable);

    /// <summary>Replaces all rows of a bound map array and marks its root dirty.</summary>
    /// <param name="name">The existing map array root.</param>
    /// <param name="rows">The complete replacement snapshot.</param>
    /// <returns>This data model.</returns>
    /// <remarks>Existing addresses resolve the replacement by index on their next operation.
    /// Failed replacements preserve the previous rows.</remarks>
    public RmlDataModel ReplaceMapRows(string name, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows) =>
        PublishMapRows(name, rows, writable: null);

    private RmlDataModel PublishMap(string name, IReadOnlyDictionary<string, object?> members, bool? writable)
    {
        Guard();
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        var snapshot = CopyMapMembers(members);

        Guard();
        using var handle = new GCHandle<IReadOnlyDictionary<string, object?>>(snapshot);
        var source = (nuint)GCHandle<IReadOnlyDictionary<string, object?>>.ToIntPtr(handle);
        _context.Ui.Check(writable is { } allowWrites
            ? Native.ModelBindMap(_id, name, source, allowWrites)
            : Native.ModelReplaceMap(_id, name, source));
        return this;
    }

    private RmlDataModel PublishMapRows(string name, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, bool? writable)
    {
        Guard();
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        ArgumentNullException.ThrowIfNull(rows);
        var snapshot = new List<IReadOnlyDictionary<string, object?>>();
        foreach (var row in rows) snapshot.Add(CopyMapMembers(row));

        Guard();
        using var handle = new GCHandle<List<IReadOnlyDictionary<string, object?>>>(snapshot);
        var source = (nuint)GCHandle<List<IReadOnlyDictionary<string, object?>>>.ToIntPtr(handle);
        _context.Ui.Check(writable is { } allowWrites
            ? Native.ModelBindMapRows(_id, name, source, Callbacks.ReadDataMapRowsCallback, allowWrites)
            : Native.ModelReplaceMapRows(_id, name, source, Callbacks.ReadDataMapRowsCallback));
        return this;
    }

    private static IReadOnlyDictionary<string, object?> CopyMapMembers(IReadOnlyDictionary<string, object?> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        var snapshot = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in members)
            snapshot.Add(RmlUi.Utf8Text(RmlUi.Name(key)), value is string text ? RmlUi.Utf8Text(text) : value);
        return snapshot;
    }
}
