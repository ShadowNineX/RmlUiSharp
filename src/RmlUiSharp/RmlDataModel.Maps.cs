using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlDataModel
{
    /// <summary>Binds a native structure whose scalar members can be replaced as a batch.</summary>
    /// <param name="name">The root variable name.</param>
    /// <param name="members">Initial <see cref="string"/>, <see cref="bool"/>, <see cref="int"/>,
    /// <see cref="float"/> or <see cref="double"/> values. Numeric values must be finite.
    /// Member names start with an ASCII letter and contain only ASCII letters, digits and underscores.</param>
    /// <param name="writable">Whether RML and variable addresses can assign the existing scalar members.</param>
    /// <returns>This data model.</returns>
    /// <remarks>The model owns a copy of the input. Numeric values use native doubles. The writable setting
    /// applies to the bound root for its lifetime, including replacements.</remarks>
    public RmlDataModel BindMap(string name, IReadOnlyDictionary<string, object?> members, bool writable = true) =>
        PublishMap(name, members, writable);

    /// <summary>Replaces all members of a bound map and marks its root dirty.</summary>
    /// <param name="name">The existing map root.</param>
    /// <param name="members">The complete replacement snapshot, using the same key and value rules as <see cref="BindMap"/>.</param>
    /// <returns>This data model.</returns>
    /// <remarks>Existing addresses resolve the replacement on their next operation. Failed replacements preserve the previous map.</remarks>
    public RmlDataModel ReplaceMap(string name, IReadOnlyDictionary<string, object?> members) =>
        PublishMap(name, members, writable: null);

    private RmlDataModel PublishMap(string name, IReadOnlyDictionary<string, object?> members, bool? writable)
    {
        Guard();
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        ArgumentNullException.ThrowIfNull(members);
        var snapshot = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in members)
            snapshot.Add(RmlUi.Utf8Text(RmlUi.Name(key)), value is string text ? RmlUi.Utf8Text(text) : value);

        Guard();
        using var handle = new GCHandle<IReadOnlyDictionary<string, object?>>(snapshot);
        var source = (nuint)GCHandle<IReadOnlyDictionary<string, object?>>.ToIntPtr(handle);
        _context.Ui.Check(writable is { } allowWrites
            ? Native.ModelBindMap(_id, name, source, allowWrites)
            : Native.ModelReplaceMap(_id, name, source));
        return this;
    }
}
