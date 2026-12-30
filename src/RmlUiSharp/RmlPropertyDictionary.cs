using System.Diagnostics.CodeAnalysis;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A mutable native dictionary of parsed RCSS declarations with specificity and source information.</summary>
/// <remarks>Use the dictionary on the owner session's thread. Snapshots can outlive the session.</remarks>
public sealed class RmlPropertyDictionary : IDisposable
{
    private readonly RmlUi _owner;
    private long _handle;

    internal RmlPropertyDictionary(RmlUi owner, long handle) => (_owner, _handle) = (owner, handle);

    internal long GetHandle(RmlUi ui)
    {
        ObjectDisposedException.ThrowIf(_handle == 0 || _owner.IsDisposed, this);
        if (_owner != ui) throw new ArgumentException("The property dictionary belongs to another RmlUi session.", nameof(ui));
        _owner.Guard();
        return _handle;
    }

    /// <summary>Gets the number of ordinary properties without counting custom properties or variable shorthands.</summary>
    public int PropertyCount => checked((int)_owner.Check(Native.PropertyDictionaryCount(GetHandle(_owner))));

    /// <summary>Gets whether the dictionary contains no entries of any kind.</summary>
    public bool IsEmpty => _owner.Check(Native.PropertyDictionaryEmpty(GetHandle(_owner))) != 0;

    /// <summary>Parses and stores a declaration, expanding registered shorthands.</summary>
    /// <returns>False if parsing failed. A parse failure leaves the dictionary unchanged.</returns>
    public bool TryParseDeclaration(string name, string value)
    {
        var target = GetHandle(_owner);
        return CommitParse(target, Native.PropertyDictionaryPrepareParse(target, RmlUi.Name(name), RmlUi.Text(value)));
    }

    /// <summary>Parses a global longhand by ID, preserving variable references for later resolution.</summary>
    /// <param name="id">A built-in or session-registered property ID.</param>
    /// <param name="value">RCSS declaration value without the property name.</param>
    /// <returns>False for unknown IDs or rejected values. Failed parses preserve the dictionary.</returns>
    public bool TryParseDeclaration(RmlPropertyId id, string value) => TryParseById((int)id, false, value);

    /// <summary>Expands a global shorthand by ID into this dictionary in a single operation.</summary>
    /// <param name="shorthand">A built-in or session-registered shorthand ID.</param>
    /// <param name="value">RCSS value to expand, including any variable references.</param>
    /// <returns>False for unknown IDs or rejected values. Failed parses preserve all longhands.</returns>
    public bool TryParseShorthand(RmlShorthandId shorthand, string value) => TryParseById((int)shorthand, true, value);

    internal bool TryParseById(int id, bool shorthand, string value)
    {
        var target = GetHandle(_owner);
        return CommitParse(target, Native.PropertyDictionaryPrepareParseId(target, id, shorthand, RmlUi.Text(value)));
    }

    /// <summary>Fills missing longhands from the current global specification, including registered defaults.</summary>
    /// <returns>This dictionary with existing declarations and their source information preserved.</returns>
    public RmlPropertyDictionary SetPropertyDefaults()
    {
        _owner.Check(Native.PropertyDictionarySetDefaults(GetHandle(_owner)));
        return this;
    }

    private bool CommitParse(long target, long prepared)
    {
        try
        {
            if (_owner.Check(prepared) == 0) return false;
            _owner.Check(Native.PropertyDictionaryReplace(target, prepared));
            return true;
        }
        finally
        {
            if (prepared > 0) _owner.DiscardPropertyDictionary(prepared);
        }
    }

    /// <summary>Parses and stores a registered shorthand by its session shorthand ID.</summary>
    /// <returns>False for an unknown identifier or an unsuccessful parse; the dictionary is unchanged.</returns>
    public bool TryParseDeclaration(RmlShorthandId id, string value) => TryParseShorthand(id, value);

    private string? NameOf(RmlPropertyId id)
    {
        GetHandle(_owner);
        return _owner.GetPropertyName(id);
    }

    private string? NameOf(RmlShorthandId id)
    {
        GetHandle(_owner);
        return _owner.GetShorthandName(id);
    }

    /// <summary>Copies an already parsed property into the dictionary, overwriting an existing entry.</summary>
    public RmlPropertyDictionary Set(RmlParsedProperty property)
    {
        ArgumentNullException.ThrowIfNull(property);
        _owner.Check(Native.PropertyDictionarySet(GetHandle(_owner), property.GetHandle(_owner)));
        return this;
    }

    /// <summary>Copies an already parsed concrete longhand to an independent reusable native property.</summary>
    /// <returns>False for absent or unknown IDs, variable expressions, or unresolved shorthand placeholders.</returns>
    /// <remarks>The returned property can be used after the dictionary is changed or disposed. Dispose it when finished.</remarks>
    public bool TryGetParsedProperty(RmlPropertyId id, [NotNullWhen(true)] out RmlParsedProperty? property)
    {
        var dictionary = GetHandle(_owner);
        using var transfer = new StyleTransfer();
        var handle = Native.PropertyDictionaryRetainProperty(dictionary, (int)id, transfer.Destination);
        return _owner.TryAdoptParsedProperty(id, handle, transfer, out property);
    }

    /// <summary>Gets a snapshot of a named property, custom property or variable shorthand, or null if absent.</summary>
    public RmlStyleProperty? Get(string name)
    {
        var id = GetHandle(_owner);
        using var transfer = new StyleTransfer();
        _owner.Check(Native.PropertyDictionaryRead(id, RmlUi.Name(name), transfer.Destination));
        return transfer.Properties.SingleOrDefault();
    }

    /// <summary>Gets an ordinary property snapshot by its session property ID, or null if absent.</summary>
    public RmlStyleProperty? Get(RmlPropertyId id) => NameOf(id) is { } name ? Get(name) : null;

    /// <summary>Gets an unresolved variable shorthand by its session shorthand ID, or null if absent.</summary>
    /// <remarks>Expanded shorthands are stored as ordinary longhands, not as shorthand entries.</remarks>
    public RmlStyleProperty? Get(RmlShorthandId id) => NameOf(id) is { } name ? Get(name) : null;

    /// <summary>Removes the named entry and reports whether it existed.</summary>
    public bool Remove(string name) => _owner.Check(Native.PropertyDictionaryRemove(GetHandle(_owner), RmlUi.Name(name))) != 0;

    /// <summary>Removes an ordinary property by its session property ID and reports whether it existed.</summary>
    public bool Remove(RmlPropertyId id) => NameOf(id) is { } name && Remove(name);

    /// <summary>Removes an unresolved variable shorthand by its session shorthand ID.</summary>
    /// <remarks>This removes the unresolved shorthand entry only, not expanded longhands.</remarks>
    public bool Remove(RmlShorthandId id) => NameOf(id) is { } name && Remove(name);

    /// <summary>Copies the named entry, overwriting an existing entry regardless of specificity.</summary>
    /// <returns>Whether the source had an entry with this name.</returns>
    public bool CopyFrom(RmlPropertyDictionary source, string name)
    {
        ArgumentNullException.ThrowIfNull(source);
        return _owner.Check(Native.PropertyDictionaryCopy(GetHandle(_owner), source.GetHandle(_owner), RmlUi.Name(name))) != 0;
    }

    /// <summary>Copies an ordinary property by its session property ID without reparsing.</summary>
    public bool CopyFrom(RmlPropertyDictionary source, RmlPropertyId id) => CopyKnownEntry(source, NameOf(id));

    /// <summary>Copies an unresolved variable shorthand by its session shorthand ID without reparsing.</summary>
    public bool CopyFrom(RmlPropertyDictionary source, RmlShorthandId id) => CopyKnownEntry(source, NameOf(id));

    private bool CopyKnownEntry(RmlPropertyDictionary source, string? name)
    {
        ArgumentNullException.ThrowIfNull(source);
        source.GetHandle(_owner);
        return name is not null && CopyFrom(source, name);
    }

    /// <summary>Gets owned snapshots of all ordinary, custom and variable shorthand entries.</summary>
    public IReadOnlyList<RmlStyleProperty> Snapshot()
    {
        var id = GetHandle(_owner);
        using var transfer = new StyleTransfer();
        _owner.Check(Native.PropertyDictionarySnapshot(id, transfer.Destination));
        return transfer.Properties.AsReadOnly();
    }

    /// <summary>Formats ordinary properties in native property ID order.</summary>
    /// <param name="includeNames">Whether to prefix each value with its property name and a colon.</param>
    /// <param name="delimiter">A non-NUL ASCII character to place between entries.</param>
    /// <returns>Native property text with no trailing delimiter, or an empty string if no ordinary properties exist.</returns>
    /// <remarks>Custom properties and unresolved shorthand declarations are available through <see cref="Snapshot"/>.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The delimiter is NUL or outside ASCII.</exception>
    public string Format(bool includeNames = true, char delimiter = ';')
    {
        var id = GetHandle(_owner);
        if (delimiter is '\0' or > '\x7f') throw new ArgumentOutOfRangeException(nameof(delimiter), "Expected a non-NUL ASCII character.");
        return _owner.Read(Native.PropertyDictionaryFormat(id, includeNames, (byte)delimiter));
    }

    /// <summary>Imports entries that have at least the specificity of a conflicting entry.</summary>
    /// <param name="source">Another dictionary in this session.</param>
    /// <param name="specificity">A positive override for incoming specificity, or a nonpositive value to keep the original specificity.</param>
    public RmlPropertyDictionary Import(RmlPropertyDictionary source, int specificity = -1)
    {
        ArgumentNullException.ThrowIfNull(source);
        _owner.Check(Native.PropertyDictionaryImport(GetHandle(_owner), source.GetHandle(_owner), specificity));
        return this;
    }

    /// <summary>Merges entries after adding the specified offset to incoming specificity.</summary>
    /// <param name="source">Another dictionary in this session.</param>
    /// <param name="specificityOffset">A signed offset added to incoming specificity before comparison.</param>
    public RmlPropertyDictionary Merge(RmlPropertyDictionary source, int specificityOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(source);
        _owner.Check(Native.PropertyDictionaryMerge(GetHandle(_owner), source.GetHandle(_owner), specificityOffset));
        return this;
    }

    /// <summary>Replaces the source information on every entry with the supplied metadata.</summary>
    public RmlPropertyDictionary SetSource(RmlPropertySource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _owner.Check(Native.PropertyDictionarySource(GetHandle(_owner), RmlUi.Text(source.Path), source.LineNumber, RmlUi.Text(source.RuleName)));
        return this;
    }

    /// <summary>Clears every property, custom property and variable shorthand.</summary>
    public void Clear() => _owner.Check(Native.PropertyDictionaryClear(GetHandle(_owner)));

    /// <summary>Releases the native dictionary. Session shutdown also releases remaining dictionaries.</summary>
    public void Dispose()
    {
        if (_handle == 0) return;
        if (!_owner.IsDisposed) _owner.Guard();
        var handle = _handle;
        _handle = 0;
        if (!_owner.IsDisposed) _owner.Check(Native.PropertyDictionaryRelease(handle));
    }
}

public sealed partial class RmlUi
{
    internal void DiscardPropertyDictionary(long handle)
    {
        Native.PropertyDictionaryRelease(handle);
        TakeCallbackError();
    }

    /// <summary>Creates an empty mutable native property dictionary for this session.</summary>
    public RmlPropertyDictionary CreatePropertyDictionary()
    {
        Guard();
        var handle = Check(Native.PropertyDictionaryCreate());
        try { return new(this, handle); }
        catch { DiscardPropertyDictionary(handle); throw; }
    }
}

public sealed partial class RmlElement
{
    /// <summary>Applies the declarations in a native property dictionary as inline styles without reparsing at assignment.</summary>
    /// <remarks>Applies longhands, case-sensitive custom properties and pending variable shorthands. A pending shorthand
    /// placeholder needs a corresponding shorthand expression in the same dictionary. Existing declarations without an
    /// incoming entry remain in the inline style. Incoming entries replace matching inline entries regardless of specificity,
    /// preserving their native metadata. RmlUi resolves variables and pending shorthands during style computation.</remarks>
    public RmlElement SetStyles(RmlPropertyDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        return Changed(Native.ElementApplyPropertyDictionary(Id, dictionary.GetHandle(Ui)));
    }

    /// <summary>Replaces all inline declarations with independent copies from the supplied dictionary.</summary>
    /// <param name="dictionary">A dictionary from this RmlUi session. An empty dictionary clears inline declarations.</param>
    /// <returns>This element.</returns>
    /// <remarks>Longhands, custom properties and pending shorthands retain their source and specificity information.
    /// Reapplied language and direction values become explicit inline styles even when they came from attributes.
    /// Validation errors leave the current styles intact. A managed release callback error can be reported after the new
    /// styles have been applied. Matching stylesheet rules remain in the cascade.</remarks>
    public RmlElement ReplaceInlineStyles(RmlPropertyDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        return Changed(Native.ElementReplaceInlineStyleDictionary(Id, dictionary.GetHandle(Ui)));
    }
}
