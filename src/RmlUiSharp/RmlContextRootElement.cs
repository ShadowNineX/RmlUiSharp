using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlContext
{
    private RmlContextRootElement? _rootElement;

    /// <summary>Gets the read-only synthetic root owned by this context.</summary>
    public RmlContextRootElement RootElement
    {
        get
        {
            Guard();
            return _rootElement ??= new(this, Ui.Check(Native.ContextRootElement(Name)));
        }
    }

    internal RmlElement? FindRootChild(int index)
    {
        var id = Ui.Check(Native.DocumentAt(Name, index));
        return id == 0 ? null : TrackDocument(id).Root;
    }
}

/// <summary>A read-only view of the native element at the root of a context.</summary>
/// <remarks>The root remains valid for the lifetime of its context, including when documents are unloaded.</remarks>
public sealed class RmlContextRootElement
{
    private readonly RmlContext _context;
    private readonly long _id;
    private RmlUi Ui => _context.Ui;

    internal RmlContextRootElement(RmlContext context, long id) => (_context, _id) = (context, id);

    internal long Id
    {
        get
        {
            _context.Guard();
            return _id;
        }
    }

    /// <summary>Gets the native root's tag name.</summary>
    public string TagName => Ui.Read(Native.Tag(Id));

    /// <summary>Gets the native root's ID, initialized to the context name.</summary>
    public string ElementId => Ui.Read(Native.ElementId(Id));

    /// <summary>Gets the native root's layout bounds in context pixels.</summary>
    public RmlBounds Bounds
    {
        get
        {
            Ui.Check(Native.Bounds(Id, out var x, out var y, out var width, out var height));
            return new(x, y, width, height);
        }
    }

    /// <summary>Gets the number of direct DOM children, including hidden documents.</summary>
    public int ChildCount => checked((int)Ui.Check(Native.AllChildCount(Id, includeNonDom: false)));

    /// <summary>Gets the document root at a zero-based DOM index, or null if out of range.</summary>
    public RmlElement? GetChild(int index)
    {
        var count = ChildCount;
        return (uint)index < (uint)count ? _context.FindRootChild(index) : null;
    }

    /// <summary>Finds the first descendant matching a selector across this context's documents.</summary>
    public RmlElement? Query(string selector)
    {
        var id = Ui.Check(Native.Query(Id, RmlUi.Utf8Name(selector), byId: false));
        return id == 0 ? null : _context.ResolveAttachedElement(id);
    }

    /// <summary>Gets a snapshot of descendants matching a selector across this context's documents.</summary>
    public IReadOnlyList<RmlElement> QueryAll(string selector)
    {
        // Copy the thread-local query buffer before looking up the documents that own the results.
        var matches = Native.QueryMatches(Ui, Id, RmlUi.Utf8Name(selector), 0, stopTag: null).ToArray();
        var elements = new RmlElement[matches.Length];
        for (var i = 0; i < matches.Length; i++)
            elements[i] = _context.ResolveAttachedElement(matches[i]);
        return elements;
    }
}
