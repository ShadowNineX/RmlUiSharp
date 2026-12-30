namespace RmlUiSharp;

/// <summary>Read-only inspection of a specific child, including native widgets.</summary>
/// <remarks>Use on the session thread. The view tracks the native child across index changes and requires it to remain alive.
/// Values copied from the view can outlive the child.</remarks>
public sealed class RmlElementChildView
{
    private readonly RmlElement _element;

    internal RmlElementChildView(RmlElement element) => _element = element;

    /// <summary>The native tag name.</summary>
    public string TagName => _element.TagName;

    /// <summary>The current ID attribute, or an empty string.</summary>
    public string ElementId => _element.ElementId;

    /// <summary>The current laid-out bounds.</summary>
    public RmlBounds Bounds => _element.Bounds;

    /// <summary>Whether the child is a native text node.</summary>
    public bool IsTextNode => _element.IsTextNode;

    /// <summary>The current text content of the child and its DOM descendants.</summary>
    public string TextContent => _element.TextContent;

    /// <summary>Copies the child's current attributes.</summary>
    public IReadOnlyDictionary<string, object?> GetAttributes() => _element.GetAttributes();

    /// <summary>Copies the child's computed styles. Update the context before reading.</summary>
    public RmlComputedStyle GetComputedStyle() => _element.GetComputedStyle();

    /// <summary>Counts children, optionally including internal non-DOM children.</summary>
    public int GetChildCount(bool includeNonDom = false) => _element.GetChildCount(includeNonDom);

    /// <summary>Gets a live view of a child in native order, or null if out of range.</summary>
    public RmlElementChildView? GetChildView(int index, bool includeNonDom = false) =>
        _element.GetChildView(index, includeNonDom);
}
