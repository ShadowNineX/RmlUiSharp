using System.Runtime.InteropServices;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlDataModel
{
    /// <summary>Registers a named native structure of read-only numeric lists in this model's context.</summary>
    /// <param name="definitionName">An exact name unique to this context.</param>
    /// <param name="memberNames">The fixed member names. Supply at least one name, using ASCII letters, digits and underscores,
    /// starting with a letter.</param>
    /// <returns>This data model.</returns>
    /// <remarks>The context owns the registration, so other models can reuse it after this model is disposed.</remarks>
    public RmlDataModel RegisterListMapDefinition(string definitionName, IReadOnlyList<string> memberNames)
    {
        Guard();
        definitionName = RmlUi.Utf8Text(RmlUi.Name(definitionName), nameof(definitionName));
        ArgumentNullException.ThrowIfNull(memberNames);
        var snapshot = new Dictionary<string, double[]>(StringComparer.Ordinal);
        foreach (var member in memberNames)
            snapshot.Add(RmlUi.Utf8Text(RmlUi.Name(member)), []);

        Guard();
        using var handle = new GCHandle<Dictionary<string, double[]>>(snapshot);
        _context.Ui.Check(Native.ModelRegisterListMapDefinition(_id, definitionName,
            (nuint)GCHandle<Dictionary<string, double[]>>.ToIntPtr(handle), Callbacks.ReadDataListMapCallback));
        return this;
    }

    /// <summary>Binds independent model data using a list map definition registered in this context.</summary>
    /// <param name="name">The root variable name.</param>
    /// <param name="definitionName">The exact name used to register the definition.</param>
    /// <param name="members">One list of finite doubles for every defined member. Empty lists are allowed.</param>
    /// <returns>This data model.</returns>
    /// <remarks>The model owns a copy of the input. RML can read and iterate each list.</remarks>
    public RmlDataModel BindListMap(string name, string definitionName, IReadOnlyDictionary<string, IReadOnlyList<double>> members)
    {
        Guard();
        definitionName = RmlUi.Utf8Text(RmlUi.Name(definitionName), nameof(definitionName));
        return PublishListMap(name, definitionName, members);
    }

    /// <summary>Replaces all lists in a bound list map and marks its root dirty.</summary>
    /// <remarks>Existing addresses resolve the current list at their next operation. A rejected snapshot leaves the
    /// previous values and dirty state intact.</remarks>
    public RmlDataModel ReplaceListMap(string name, IReadOnlyDictionary<string, IReadOnlyList<double>> members)
    {
        Guard();
        return PublishListMap(name, null, members);
    }

    private RmlDataModel PublishListMap(string name, string? definitionName, IReadOnlyDictionary<string, IReadOnlyList<double>> members)
    {
        name = RmlUi.Utf8Text(RmlUi.Name(name), nameof(name));
        ArgumentNullException.ThrowIfNull(members);
        var snapshot = new Dictionary<string, double[]>(StringComparer.Ordinal);
        foreach (var (member, samples) in members)
        {
            ArgumentNullException.ThrowIfNull(samples);
            snapshot.Add(RmlUi.Utf8Text(RmlUi.Name(member)), samples.ToArray());
        }

        Guard();
        using var handle = new GCHandle<Dictionary<string, double[]>>(snapshot);
        var source = (nuint)GCHandle<Dictionary<string, double[]>>.ToIntPtr(handle);
        _context.Ui.Check(definitionName is null
            ? Native.ModelReplaceListMap(_id, name, source, Callbacks.ReadDataListMapCallback)
            : Native.ModelBindListMap(_id, name, definitionName, source, Callbacks.ReadDataListMapCallback));
        return this;
    }
}
