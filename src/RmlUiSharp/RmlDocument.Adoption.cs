using RmlUiSharp.Interop;

namespace RmlUiSharp;

internal sealed class RmlElementOwner(RmlDocument document)
{
    internal RmlDocument Document { get; set; } = document;
}

public sealed partial class RmlContext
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
    /// <param name="source">A detached root from a live top-level document in the same context.</param>
    /// <returns>The supplied element. Insert it with the destination document's ordinary tree operations.</returns>
    /// <remarks>Existing references and listeners follow the subtree. Adoption supports plain elements, text, and
    /// managed custom elements in a context without data models. The subtree must be free of non-DOM children,
    /// model declarations, structural bindings, and active decorator, mask, or filter effects.</remarks>
    public RmlElement AdoptElement(RmlElement source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var destinationId = Root.Id;
        var sourceId = source.Id;
        if (source.OwnerContext != Context)
            throw new ArgumentException("The element belongs to another context.", nameof(source));

        var ui = Context.Ui;
        var handles = Native.ReadAdoptionHandles(ui, destinationId, sourceId);
        var owners = new RmlElementOwner?[handles.Length];
        for (var i = 0; i < handles.Length; i++)
            owners[i] = Context.FindElementOwner(handles[i]);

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
