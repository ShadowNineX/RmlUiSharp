using RmlUiSharp.Interop;

namespace RmlUiSharp;

internal sealed class RmlElementOwner(RmlDocument document)
{
    internal RmlDocument Document { get; set; } = document;
}

public sealed partial class RmlUi
{
    private readonly Dictionary<long, WeakReference<RmlElementOwner>> _elementOwners = [];
    private int _elementOwnerSweepThreshold = 256;

    internal RmlElementOwner TrackElementOwner(RmlDocument document, long id)
    {
        if (_elementOwners.TryGetValue(id, out var reference) && reference.TryGetTarget(out var existing))
        {
            // Some native controls expose nested documents through their containing document. Their
            // aliases keep the original document they were obtained from. These nodes cannot be adopted.
            return existing.Document == document ? existing : new(document);
        }

        if (_elementOwners.Count >= _elementOwnerSweepThreshold)
        {
            foreach (var entry in _elementOwners)
                if (!entry.Value.TryGetTarget(out _))
                    _elementOwners.Remove(entry.Key);
            _elementOwnerSweepThreshold = Math.Max(256, checked(_elementOwners.Count * 2));
        }
        var owner = new RmlElementOwner(document);
        _elementOwners[id] = new(owner);
        return owner;
    }

    internal RmlElementOwner? FindElementOwner(long id) =>
        _elementOwners.TryGetValue(id, out var owner) && owner.TryGetTarget(out var live) ? live : null;
}

public sealed partial class RmlDocument
{
    /// <summary>Transfers a detached root to this document without attaching it or copying its elements.</summary>
    /// <param name="source">A detached root from a live top-level document in this session.</param>
    /// <returns>The supplied element. Insert it with the destination document's ordinary tree operations.</returns>
    /// <remarks>Existing references and listeners follow the subtree. Adoption supports plain elements, text, and
    /// managed custom elements. The source context must be free of data models unless moving a directly created,
    /// never-inserted plain leaf or text node across contexts. When the contexts differ, they
    /// must share a native render manager and have equal dimensions and density ratios. The subtree must be
    /// free of non-DOM children, model attachments, model declarations and structural bindings. On insertion,
    /// ordinary bindings resolve against the destination parent. Update the destination context before rendering
    /// so its stylesheet and effect resources are applied.</remarks>
    public RmlElement AdoptElement(RmlElement source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var destinationId = Root.Id;
        var sourceId = source.Id;
        var ui = Context.Ui;
        if (source.OwnerContext.Ui != ui)
            throw new ArgumentException("The element belongs to another session.", nameof(source));

        var handles = Native.ReadAdoptionHandles(ui, destinationId, sourceId);
        var owners = new RmlElementOwner?[handles.Length];
        for (var i = 0; i < handles.Length; i++)
            owners[i] = ui.FindElementOwner(handles[i]);

        // All managed allocations precede the native transfer. A successful transfer has no native
        // element callbacks, and all previously issued aliases share these already allocated cells.
        var result = Native.AdoptElement(destinationId, sourceId);
        if (result >= 0)
            foreach (var owner in owners)
                if (owner is not null)
                    owner.Document = this;
        ui.Check(result);
        return source;
    }
}
