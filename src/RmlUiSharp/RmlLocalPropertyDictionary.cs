using System.Collections.ObjectModel;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>An owned snapshot of the declarations in a local property dictionary.</summary>
/// <param name="Properties">Longhands keyed by local ID, including pending variable shorthand placeholders.</param>
/// <param name="CustomProperties">Custom properties keyed by their case-sensitive RCSS names.</param>
/// <param name="VariableShorthands">Original variable expressions keyed by their local shorthand IDs.</param>
public sealed record RmlLocalPropertySnapshot(IReadOnlyDictionary<byte, RmlStyleProperty> Properties,
    IReadOnlyDictionary<string, RmlStyleProperty> CustomProperties, IReadOnlyDictionary<byte, RmlStyleProperty> VariableShorthands);

/// <summary>A mutable native dictionary bound to one local RCSS property specification.</summary>
/// <remarks>Use the dictionary on the owner session's thread. Its snapshots can outlive the session.</remarks>
public sealed class RmlLocalPropertyDictionary : IDisposable
{
    private readonly RmlUi _owner;
    private readonly RmlPropertyDictionary _dictionary;

    internal RmlLocalPropertyDictionary(RmlUi owner, long handle)
    {
        _owner = owner;
        _dictionary = new(owner, handle);
    }

    /// <summary>Gets the number of longhand entries, including pending shorthand placeholders.</summary>
    public int PropertyCount => _dictionary.PropertyCount;

    /// <summary>Gets whether the dictionary contains no entries of any kind.</summary>
    public bool IsEmpty => _dictionary.IsEmpty;

    /// <summary>Parses and stores a named local longhand, shorthand or RCSS custom property.</summary>
    /// <returns>False for unknown names or rejected values. Failed parses preserve the dictionary.</returns>
    public bool TryParseDeclaration(string name, string value) => _dictionary.TryParseDeclaration(name, value);

    /// <summary>Parses and stores a longhand by its local property ID.</summary>
    /// <returns>False for unknown IDs or rejected values. Failed parses preserve the dictionary.</returns>
    public bool TryParseDeclaration(byte id, string value) => _dictionary.TryParseById(id, false, value);

    /// <summary>Parses and stores a shorthand by its local ID, including pending variable expressions.</summary>
    /// <returns>False for unknown IDs or rejected values. Failed parses preserve the dictionary.</returns>
    public bool TryParseShorthand(byte id, string value) => _dictionary.TryParseById(id, true, value);

    /// <summary>Fills missing longhands from the current local specification.</summary>
    /// <returns>This dictionary with existing entries preserved.</returns>
    public RmlLocalPropertyDictionary SetPropertyDefaults()
    {
        _dictionary.SetPropertyDefaults();
        return this;
    }

    /// <summary>Gets a snapshot of a named local longhand, pending shorthand or custom property, or null if absent.</summary>
    /// <remarks>Longhand and shorthand snapshots have empty names. Custom property names are case-sensitive.</remarks>
    public RmlStyleProperty? Get(string name) => _dictionary.Get(name);

    /// <summary>Removes the named entry and reports whether it existed.</summary>
    /// <remarks>Removing a pending shorthand removes its expression. Its longhand placeholders remain in the dictionary.</remarks>
    public bool Remove(string name) => _dictionary.Remove(name);

    /// <summary>Copies a single named entry, overwriting an existing entry regardless of specificity.</summary>
    /// <param name="source">A dictionary for the same native specification in this session.</param>
    /// <param name="name">Name of a local longhand, pending shorthand or custom property.</param>
    /// <returns>Whether the source had an entry with this name.</returns>
    /// <remarks>Copying a pending shorthand copies its expression. Copy any longhand placeholders separately.</remarks>
    /// <exception cref="RmlException">The dictionaries belong to different specifications.</exception>
    public bool CopyFrom(RmlLocalPropertyDictionary source, string name)
    {
        ArgumentNullException.ThrowIfNull(source);
        return _dictionary.CopyFrom(source._dictionary, name);
    }

    /// <summary>Gets a snapshot of a local longhand by ID, or null if absent.</summary>
    public RmlStyleProperty? Get(byte id) => ReadById(id, false);

    /// <summary>Gets a snapshot of a pending variable shorthand by local shorthand ID, or null if absent.</summary>
    public RmlStyleProperty? GetVariableShorthand(byte id) => ReadById(id, true);

    /// <summary>Removes the local longhand by ID and reports whether it existed.</summary>
    public bool Remove(byte id) => RemoveById(id, false);

    /// <summary>Removes a pending variable shorthand expression by local shorthand ID and reports whether it existed.</summary>
    /// <remarks>Any longhand placeholders stay in the dictionary.</remarks>
    public bool RemoveVariableShorthand(byte id) => RemoveById(id, true);

    /// <summary>Copies a local longhand by ID from a dictionary for the same specification, overwriting any existing entry.</summary>
    /// <returns>Whether the source had the requested entry.</returns>
    public bool CopyFrom(RmlLocalPropertyDictionary source, byte id) => CopyById(source, id, false);

    /// <summary>Copies a pending variable shorthand expression by ID from a dictionary for the same specification.</summary>
    /// <returns>Whether the source had the requested expression.</returns>
    /// <remarks>The copy overwrites any existing expression. Copy longhand placeholders separately.</remarks>
    public bool CopyVariableShorthandFrom(RmlLocalPropertyDictionary source, byte id) => CopyById(source, id, true);

    private RmlStyleProperty? ReadById(byte id, bool shorthand)
    {
        var handle = _dictionary.GetHandle(_owner);
        using var transfer = new StyleTransfer();
        _owner.Check(Native.LocalPropertyDictionaryReadId(handle, id, shorthand, transfer.Destination));
        return transfer.Properties.SingleOrDefault();
    }

    private bool RemoveById(byte id, bool shorthand) =>
        _owner.Check(Native.LocalPropertyDictionaryRemoveId(_dictionary.GetHandle(_owner), id, shorthand)) != 0;

    private bool CopyById(RmlLocalPropertyDictionary source, byte id, bool shorthand)
    {
        ArgumentNullException.ThrowIfNull(source);
        return _owner.Check(Native.LocalPropertyDictionaryCopyId(_dictionary.GetHandle(_owner),
            source._dictionary.GetHandle(_owner), id, shorthand)) != 0;
    }

    /// <summary>Copies longhands, including placeholders, custom properties and pending shorthands.</summary>
    /// <remarks>Longhand and shorthand snapshots have empty names. Custom properties retain their names.</remarks>
    public RmlLocalPropertySnapshot Snapshot()
    {
        var handle = _dictionary.GetHandle(_owner);
        using var properties = new StyleTransfer();
        using var custom = new StyleTransfer();
        using var shorthands = new StyleTransfer();
        _owner.Check(Native.LocalPropertyDictionarySnapshot(handle, properties.Destination, custom.Destination,
            shorthands.Destination, out var ids, out var shorthandIds));
        return ReadSnapshot(properties, custom, shorthands, ids, shorthandIds);
    }

    internal static RmlLocalPropertySnapshot ReadSnapshot(StyleTransfer properties, StyleTransfer custom, StyleTransfer shorthands,
        Native.PropertyIds ids, Native.LocalShorthandIds shorthandIds)
    {
        var customProperties = custom.Properties.ToDictionary(property => property.Name, StringComparer.Ordinal);
        var count = shorthands.Properties.Count;
        if (count > 254) throw new RmlException("Invalid local shorthand metadata returned by RmlUi.");
        var variableShorthands = new Dictionary<byte, RmlStyleProperty>(count);
        for (int i = 0; i < count; i++) variableShorthands.Add(shorthandIds[i], shorthands.Properties[i]);
        return new(RmlEffectSpecification.ReadProperties(properties, ids),
            new ReadOnlyDictionary<string, RmlStyleProperty>(customProperties),
            new ReadOnlyDictionary<byte, RmlStyleProperty>(variableShorthands));
    }

    /// <summary>Formats longhand entries in native property ID order.</summary>
    /// <param name="includeNames">Whether to prefix each value with its local property name and a colon.</param>
    /// <param name="delimiter">A non-NUL ASCII character to place between entries.</param>
    /// <returns>Native property text with no trailing delimiter, or an empty string if no longhand entries exist.</returns>
    /// <remarks>Custom properties and pending shorthand expressions can be read through <see cref="Snapshot"/>.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The delimiter is NUL or outside ASCII.</exception>
    public string Format(bool includeNames = true, char delimiter = ';') => _dictionary.Format(includeNames, delimiter);

    /// <summary>Imports entries that have at least the specificity of a conflicting entry.</summary>
    /// <param name="source">A dictionary for the same native specification in this session.</param>
    /// <param name="specificity">A positive override for incoming specificity, or a nonpositive value to keep the original specificity.</param>
    /// <returns>This dictionary.</returns>
    /// <exception cref="RmlException">The dictionaries belong to different specifications.</exception>
    public RmlLocalPropertyDictionary Import(RmlLocalPropertyDictionary source, int specificity = -1)
    {
        ArgumentNullException.ThrowIfNull(source);
        _dictionary.Import(source._dictionary, specificity);
        return this;
    }

    /// <summary>Merges entries after adding the specified offset to incoming specificity.</summary>
    /// <param name="source">A dictionary for the same native specification in this session.</param>
    /// <param name="specificityOffset">A signed offset added to incoming specificity before comparison.</param>
    /// <returns>This dictionary.</returns>
    /// <exception cref="RmlException">The dictionaries belong to different specifications or the offset would overflow.</exception>
    public RmlLocalPropertyDictionary Merge(RmlLocalPropertyDictionary source, int specificityOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(source);
        _dictionary.Merge(source._dictionary, specificityOffset);
        return this;
    }

    /// <summary>Replaces the source information on every entry with the supplied metadata.</summary>
    /// <returns>This dictionary.</returns>
    public RmlLocalPropertyDictionary SetSource(RmlPropertySource source)
    {
        _dictionary.SetSource(source);
        return this;
    }

    /// <summary>Clears every property, custom property and pending shorthand.</summary>
    public void Clear() => _dictionary.Clear();

    /// <summary>Releases the native dictionary. Session shutdown also releases remaining dictionaries.</summary>
    public void Dispose() => _dictionary.Dispose();
}
