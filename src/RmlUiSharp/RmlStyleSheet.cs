using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A snapshot of one animation keyframe block.</summary>
/// <param name="NormalizedTime">Position within the animation, from zero to one.</param>
/// <param name="Properties">Property values declared by this block.</param>
public sealed record RmlKeyframe(float NormalizedTime, IReadOnlyList<RmlStyleProperty> Properties);

/// <summary>A snapshot of a named RCSS keyframes rule.</summary>
/// <param name="PropertyIds">Distinct property IDs referenced by the rule.</param>
/// <param name="Blocks">Keyframe blocks in RmlUi's order.</param>
public sealed record RmlKeyframes(IReadOnlyList<RmlPropertyId> PropertyIds, IReadOnlyList<RmlKeyframe> Blocks);

/// <summary>A snapshot of a named decorator declaration.</summary>
/// <param name="Type">The decorator instancer type.</param>
/// <param name="Properties">Decorator properties keyed by their local decorator property IDs, not global RCSS IDs.</param>
public sealed record RmlNamedDecorator(string Type, IReadOnlyDictionary<byte, RmlStyleProperty> Properties);

/// <summary>A snapshot of a sprite declared in a stylesheet.</summary>
/// <param name="SheetName">Name of the spritesheet.</param>
/// <param name="ImageSource">Sprite image source.</param>
/// <param name="DefinitionSource">Source of the stylesheet declaration.</param>
/// <param name="DefinitionLineNumber">Line number of the spritesheet declaration.</param>
/// <param name="DisplayScale">Display scale derived from the spritesheet resolution.</param>
/// <param name="Rectangle">Sprite rectangle in image pixels.</param>
public sealed record RmlSprite(string SheetName, string ImageSource, string DefinitionSource, int DefinitionLineNumber,
    float DisplayScale, RmlBounds Rectangle);

/// <summary>A read-only view of an RmlUi stylesheet.</summary>
/// <remarks>Document and container views resolve their current stylesheet on each access and require their owner to remain alive.
/// A container view throws <see cref="RmlException"/> while its owner is uncompiled after a reload.
/// Returned rule and property objects are managed snapshots. Use <see cref="Combine"/> to create an independently owned stylesheet.</remarks>
public class RmlStyleSheet
{
    private readonly RmlUi _ui;
    private readonly int _kind;
    private readonly RmlElement? _element;
    private readonly RmlStyleSheetContainer? _container;
    private long _ownedHandle;

    private RmlStyleSheet(RmlUi ui, RmlElement element) => (_ui, _kind, _element) = (ui, 0, element);
    private RmlStyleSheet(RmlUi ui, RmlStyleSheetContainer container) => (_ui, _kind, _container) = (ui, 1, container);
    internal RmlStyleSheet(RmlUi ui, long ownedHandle, int kind = 2) => (_ui, _kind, _ownedHandle) = (ui, kind, ownedHandle);

    internal static RmlStyleSheet? FromElement(RmlElement element, RmlUi ui) =>
        ui.Check(Native.HasStyleSheet(0, element.Id)) == 0 ? null : new(ui, element);

    internal static RmlStyleSheet? FromContainer(RmlStyleSheetContainer container, RmlUi ui) =>
        ui.Check(Native.HasStyleSheet(1, container.GetHandle(ui))) == 0 ? null : new(ui, container);

    private long Resolve(RmlUi ui)
    {
        if (_ui != ui) throw new ArgumentException("The stylesheet belongs to another RmlUi session.", nameof(ui));
        _ui.Guard();
        return _kind switch
        {
            0 => _element!.Id,
            1 => _container!.GetHandle(ui),
            _ => _ownedHandle != 0 ? _ownedHandle : throw new ObjectDisposedException(GetType().Name)
        };
    }

    /// <summary>Finds a named keyframes rule and returns a snapshot, or null if absent.</summary>
    /// <param name="name">Keyframes rule name.</param>
    public RmlKeyframes? GetKeyframes(string name)
    {
        var id = Resolve(_ui);
        name = RmlUi.Name(name);
        int count = checked((int)_ui.Check(Native.Keyframes(_kind, id, name, out var ids, out var blockCount)));
        if (blockCount < 0) return null;
        if (count > 128) throw new RmlException("Invalid keyframes metadata returned by RmlUi.");
        var properties = Array.AsReadOnly(ids[..count].ToArray());
        var blocks = new RmlKeyframe[blockCount];
        for (var index = 0; index < blocks.Length; index++)
        {
            using var transfer = new StyleTransfer();
            _ui.Check(Native.KeyframeAt(_kind, Resolve(_ui), name, index, transfer.Destination, out var time));
            blocks[index] = new(time, transfer.Properties.AsReadOnly());
        }
        return new(properties, Array.AsReadOnly(blocks));
    }

    /// <summary>Finds a named decorator and returns its type and local property snapshots, or null if absent.</summary>
    /// <param name="name">Decorator rule name.</param>
    public RmlNamedDecorator? GetNamedDecorator(string name)
    {
        var id = Resolve(_ui);
        using var transfer = new StyleTransfer();
        var type = _ui.Read(Native.NamedDecorator(_kind, id, RmlUi.Name(name), transfer.Destination, out var ids));
        if (type.Length == 0) return null;
        return new(type, RmlEffectSpecification.ReadProperties(transfer, ids));
    }

    /// <summary>Finds a named sprite and returns its metadata snapshot, or null if absent.</summary>
    /// <param name="name">Sprite name.</param>
    public RmlSprite? GetSprite(string name)
    {
        var id = Resolve(_ui);
        name = RmlUi.Name(name);
        var sheet = _ui.Read(Native.SheetSprite(_kind, id, name, out var info, out var line));
        if (sheet.Length == 0) return null;
        var image = _ui.Read(Native.SpriteSource(_kind, Resolve(_ui), name, false));
        var definition = _ui.Read(Native.SpriteSource(_kind, Resolve(_ui), name, true));
        return new(sheet, image, definition, line, info.DisplayScale, info.Rectangle);
    }

    /// <summary>Returns a snapshot of the properties from this sheet's rules that match an element.</summary>
    /// <param name="element">Element whose hierarchy is used to match selectors.</param>
    public IReadOnlyList<RmlStyleProperty> GetElementProperties(RmlElement element)
    {
        var id = Resolve(_ui);
        ArgumentNullException.ThrowIfNull(element);
        using var transfer = new StyleTransfer();
        _ui.Check(Native.SheetProperties(_kind, id, element.Id, transfer.Destination));
        return transfer.Properties.AsReadOnly();
    }

    /// <summary>Copies the declarations from this sheet's rules that match an element.</summary>
    /// <param name="element">Element in the same RmlUi session whose hierarchy is used to match selectors.</param>
    /// <returns>A mutable native dictionary to dispose when finished. No matches produce an empty dictionary.</returns>
    /// <remarks>The copy preserves source information, custom properties, and pending variable shorthands.
    /// It survives disposal of the stylesheet and element. When applied to another element, named stylesheet
    /// resources resolve against that element's stylesheet.</remarks>
    public RmlPropertyDictionary CopyElementDeclarations(RmlElement element)
    {
        var id = Resolve(_ui);
        ArgumentNullException.ThrowIfNull(element);
        var elementId = element.Id;
        var copy = _ui.CreatePropertyDictionary();
        try
        {
            _ui.Check(Native.CopySheetElementDeclarations(_kind, id, elementId, copy.GetHandle(_ui)));
            return copy;
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    /// <summary>Combines this sheet with another into a new owned stylesheet.</summary>
    /// <param name="other">The later sheet, whose equally specific rules take precedence.</param>
    /// <returns>A stylesheet that must be disposed on the RmlUi thread.</returns>
    public RmlCompiledStyleSheet Combine(RmlStyleSheet other)
    {
        var id = Resolve(_ui);
        ArgumentNullException.ThrowIfNull(other);
        var otherId = other.Resolve(_ui);
        var handle = _ui.Check(Native.CombineStyleSheets(_kind, id, other._kind, otherId));
        if (handle == 0) throw new RmlException("Could not combine stylesheets.");
        return new(_ui, handle);
    }

    internal void MergeFrom(RmlStyleSheet other)
    {
        var handle = Resolve(_ui);
        ArgumentNullException.ThrowIfNull(other);
        var otherId = other.Resolve(_ui);
        _ui.Check(Native.MergeStyleSheet(handle, other._kind, otherId));
    }

    internal void BuildIndex() => _ui.Check(Native.BuildNodeIndex(Resolve(_ui)));

    internal void ReleaseOwned()
    {
        if (_ownedHandle == 0) return;
        if (_ui.IsDisposed)
        {
            _ownedHandle = 0;
            return;
        }
        _ui.Guard();
        var result = Native.ReleaseStyleSheet(_ownedHandle);
        if (result >= 0) _ownedHandle = 0;
        _ui.Check(result);
    }
}

/// <summary>An owned, read-only copy of the rules parsed into one block of a stylesheet.</summary>
/// <remarks>The block's contents remain available if the source container is recompiled, replaced, or disposed.
/// Dispose this view on the creating RmlUi thread. Session disposal also releases any remaining views.</remarks>
public sealed class RmlMediaBlockStyleSheet : RmlStyleSheet, IDisposable
{
    private RmlMediaBlockStyleSheet(RmlUi ui, long handle) : base(ui, handle, 3) { }

    internal static RmlMediaBlockStyleSheet Open(RmlUi ui, long id, bool documentOwned, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var handle = ui.Check(Native.OpenMediaBlockStyleSheet(id, documentOwned, index));
        if (handle == 0) throw new ArgumentOutOfRangeException(nameof(index));
        return new(ui, handle);
    }

    /// <summary>Releases the stylesheet view.</summary>
    public void Dispose() => ReleaseOwned();
}

/// <summary>An independently owned compiled stylesheet returned by <see cref="RmlStyleSheet.Combine"/>.</summary>
/// <remarks>Dispose on the creating RmlUi thread. Session disposal also releases any remaining native stylesheet.</remarks>
public sealed class RmlCompiledStyleSheet : RmlStyleSheet, IDisposable
{
    internal RmlCompiledStyleSheet(RmlUi ui, long handle) : base(ui, handle) { }

    /// <summary>Merges a later stylesheet into this one and returns this instance.</summary>
    /// <param name="other">Sheet whose rules should follow this sheet. The selector index is rebuilt automatically.</param>
    public RmlCompiledStyleSheet Merge(RmlStyleSheet other) { MergeFrom(other); return this; }

    /// <summary>Rebuilds the selector node index after a merge and returns this instance.</summary>
    public RmlCompiledStyleSheet BuildNodeIndex() { BuildIndex(); return this; }

    /// <summary>Releases the owned native stylesheet.</summary>
    public void Dispose() => ReleaseOwned();
}
