using RmlUiSharp.Interop;

namespace RmlUiSharp;

public sealed partial class RmlElement
{
    /// <summary>Gets whether this reference still identifies a live native element, including in a detached subtree.</summary>
    /// <remarks>Checking a live document requires the creating UI thread and cannot re-enter a native callback.</remarks>
    public bool IsAlive
    {
        get
        {
            if (_document.IsDisposed) return false;
            Ui.Guard();
            return Ui.Check(Native.ElementIsAlive(_id)) != 0;
        }
    }

    /// <summary>Gets whether this element belongs to a detached subtree.</summary>
    public bool IsDetached => Ui.Check(Native.IsDetached(Id)) != 0;

    /// <summary>Gets the concatenated raw text of this element and its DOM descendants.</summary>
    public string TextContent => Ui.Read(Native.GetText(Id));

    /// <summary>Gets a read-only snapshot of this element's immediate DOM children in native order.</summary>
    /// <remarks>Includes text nodes and uses the same document boundary as <see cref="GetChild"/>
    /// for each child. The returned element references follow ordinary DOM lifetime rules.</remarks>
    public IReadOnlyList<RmlElement> GetChildren()
    {
        int count = ChildCount;
        if (count == 0) return [];

        var children = new List<RmlElement>(count);
        for (int index = 0; index < count; index++)
            if (GetChild(index) is { } child)
                children.Add(child);
        return children.AsReadOnly();
    }

    /// <summary>Creates a detached copy of this element and its contents.</summary>
    /// <returns>The detached clone.</returns>
    public RmlElement Clone() => _document.FinishDetached(Native.CloneElement(Id));

    /// <summary>Appends a detached root as a child and transfers ownership to this element.</summary>
    /// <param name="child">A detached root originating from the same document.</param>
    /// <param name="dom">Whether the child is part of the DOM child list.</param>
    /// <returns>The inserted child.</returns>
    public RmlElement AppendChild(RmlElement child, bool dom = true)
    {
        ArgumentNullException.ThrowIfNull(child);
        return new(_document, Ui.Check(Native.AppendChild(Id, child.Id, dom)));
    }

    /// <summary>Inserts a detached root before a child, or at the end when no adjacent child is supplied.</summary>
    /// <param name="child">A detached root originating from the same document.</param>
    /// <param name="adjacent">An existing child, or null to append.</param>
    /// <returns>The inserted child.</returns>
    public RmlElement InsertBefore(RmlElement child, RmlElement? adjacent = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        return new(_document, Ui.Check(Native.InsertBefore(Id, child.Id, adjacent?.Id ?? 0)));
    }

    /// <summary>Replaces a child with a detached root and returns the removed subtree.</summary>
    /// <param name="inserted">A detached root originating from the same document.</param>
    /// <param name="replaced">An immediate child of this element.</param>
    /// <returns>The removed detached root, which can be reinserted or released.</returns>
    public RmlElement ReplaceChild(RmlElement inserted, RmlElement replaced)
    {
        ArgumentNullException.ThrowIfNull(inserted);
        ArgumentNullException.ThrowIfNull(replaced);
        return new(_document, Ui.Check(Native.ReplaceChild(Id, inserted.Id, replaced.Id)));
    }

    /// <summary>Removes a child while retaining its subtree for reuse.</summary>
    /// <param name="child">An immediate child of this element.</param>
    /// <returns>The removed detached root, which can be reinserted or released.</returns>
    public RmlElement RemoveChild(RmlElement child)
    {
        ArgumentNullException.ThrowIfNull(child);
        return new(_document, Ui.Check(Native.RemoveChild(Id, child.Id)));
    }

    /// <summary>Releases a detached root and invalidates references to its subtree.</summary>
    /// <remarks>Attached elements and descendants of a detached root cannot be released separately.</remarks>
    public void ReleaseDetached() => Ui.Check(Native.ReleaseDetached(Id));
}
