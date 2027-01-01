using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>A reference to an element owned by a document or a detached subtree.</summary>
[DebuggerDisplay("RmlElement #{_id}")]
public sealed partial class RmlElement
{
    private readonly RmlElementOwner _owner;
    private RmlDocument _document => _owner.Document;
    private readonly long _id;
    private RmlUi Ui => _document.Context.Ui;

    internal RmlElement(RmlDocument document, long id) => (_owner, _id) = (document.Context.Ui.TrackElementOwner(document, id), id);

    // The draw operation validates the observer, current context and render manager without re-entering UI APIs.
    internal long GetRenderStateTargetId(RmlUi ui) => !_document.IsDisposed && ReferenceEquals(Ui, ui) ? _id : 0;

    internal long Id
    {
        get
        {
            _document.Guard();
            return _id;
        }
    }

    private RmlElement? Relative(int relation, int index = 0)
    {
        var id = Ui.Check(Native.Relative(Id, relation, index));
        return id == 0 ? null : new(_document, id);
    }

    /// <summary>Gets the parent within this document, or null at the document root.</summary>
    public RmlElement? Parent => Relative(0);
    /// <summary>Gets the previous sibling within this document.</summary>
    public RmlElement? PreviousSibling => Relative(1);
    /// <summary>Gets the next sibling within this document.</summary>
    public RmlElement? NextSibling => Relative(2);
    /// <summary>Gets the number of DOM children.</summary>
    public int ChildCount => GetChildCount();
    /// <summary>Gets the child at a zero-based index, or null if out of range.</summary>
    public RmlElement? GetChild(int index) => Relative(3, index);
    /// <summary>Finds the closest ancestor matching a selector within the document, starting at the parent.</summary>
    public RmlElement? Closest(string selector)
    {
        var id = Ui.Check(Native.Closest(Id, RmlUi.Utf8Name(selector)));
        return id == 0 ? null : new(_document, id);
    }
    /// <summary>Checks whether this element matches a selector.</summary>
    public bool Matches(string selector) => Ui.Check(Native.Matches(Id, RmlUi.Utf8Name(selector))) != 0;
    /// <summary>Checks whether the named pseudo-class is active.</summary>
    public bool HasPseudoClass(string name) => Ui.Check(Native.Pseudo(Id, RmlUi.Utf8Name(name))) != 0;
    /// <summary>Checks whether all named pseudo-classes are active. An empty set matches.</summary>
    /// <param name="names">Pseudo-class names. Every name is validated, including after a missing name.</param>
    /// <returns>Whether every name is active.</returns>
    public bool HasPseudoClasses(params ReadOnlySpan<string> names)
    {
        var id = Id;
        foreach (var name in names) RmlUi.Utf8Name(name);
        foreach (var name in names)
            if (Ui.Check(Native.Pseudo(id, name)) == 0) return false;
        return true;
    }
    /// <summary>Gets a snapshot of the element's active pseudo-class names.</summary>
    public IReadOnlyList<string> ActivePseudoClasses
    {
        get
        {
            var count = checked((int)Ui.Check(Native.SnapshotPseudoClasses(Id)));
            var result = new string[count];
            for (var i = 0; i < count; i++) result[i] = Ui.Read(Native.PseudoClassAt(i));
            return result;
        }
    }
    /// <summary>Activates or deactivates the named pseudo-class.</summary>
    public RmlElement SetPseudoClass(string name, bool enabled = true) => Changed(Native.SetPseudo(Id, RmlUi.Utf8Name(name), enabled));
    /// <summary>Gets the current horizontal and vertical scroll offsets in pixels.</summary>
    public (float Left, float Top) ScrollOffset
    {
        get { Ui.Check(Native.Scroll(Id, out var left, out var top)); return (left, top); }
    }
    /// <summary>Gets the horizontal scroll offset in pixels.</summary>
    public float ScrollLeft => ScrollOffset.Left;
    /// <summary>Gets the vertical scroll offset in pixels.</summary>
    public float ScrollTop => ScrollOffset.Top;

    /// <summary>Sets only the horizontal scroll offset, clamped by native RmlUi layout.</summary>
    public RmlElement SetScrollLeft(float value)
    {
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        return Changed(Native.SetScrollLeft(Id, value));
    }

    /// <summary>Sets only the vertical scroll offset, clamped by native RmlUi layout.</summary>
    public RmlElement SetScrollTop(float value)
    {
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        return Changed(Native.SetScrollTop(Id, value));
    }

    /// <summary>Sets the horizontal and vertical scroll offsets in pixels.</summary>
    public RmlElement SetScroll(float left, float top)
    {
        if (!float.IsFinite(left) || !float.IsFinite(top)) throw new ArgumentOutOfRangeException(nameof(left));
        return Changed(Native.SetScroll(Id, left, top));
    }

    /// <summary>Gets the element ID attribute.</summary>
    public string ElementId => Ui.Read(Native.ElementId(Id));
    /// <summary>Gets the element tag name.</summary>
    public string TagName => Ui.Read(Native.Tag(Id));
    /// <summary>Gets the element's child markup.</summary>
    public string InnerRml => Ui.Read(Native.Markup(Id));
    /// <summary>Gets the element value.</summary>
    public string Value => Ui.Read(Native.Value(Id));
    /// <summary>Gets whether the element is visible.</summary>
    public bool IsVisible => GetVisibility(includeAncestors: true);
    /// <summary>Gets the layout bounds in pixels.</summary>
    public RmlBounds Bounds
    {
        get
        {
            Ui.Check(Native.Bounds(Id, out var x, out var y, out var width, out var height));
            return new(x, y, width, height);
        }
    }

    /// <summary>Finds an element by ID using RmlUi's document lookup and special ID tokens.</summary>
    /// <param name="id">Element ID.</param>
    /// <returns>The element, or <see langword="null"/>.</returns>
    public RmlElement? GetById(string id) => Find(id, true);

    /// <summary>Finds the first element with the literal ID, starting with this element and searching breadth first.</summary>
    /// <param name="id">The exact ID, without expanding native tokens such as <c>#self</c>.</param>
    /// <returns>The matching element, or null when the subtree does not contain that ID.</returns>
    public RmlElement? GetByExactId(string id)
    {
        var match = Ui.Check(Native.ExactElementId(Id, RmlUi.Utf8Text(id)));
        return match == 0 ? null : new(_document, match);
    }

    /// <summary>Finds the first descendant matching a selector.</summary>
    /// <param name="selector">RML selector.</param>
    /// <returns>The element, or <see langword="null"/>.</returns>
    public RmlElement? Query(string selector) => Find(selector, false);

    private RmlElement? Find(string query, bool byId)
    {
        var nativeQuery = byId ? RmlUi.Utf8Text(query, "id") : RmlUi.Utf8Name(query, "selector");
        var match = Ui.Check(Native.Query(Id, nativeQuery, byId));
        return match == 0 ? null : new(_document, match);
    }

    /// <summary>Finds all descendants matching a selector.</summary>
    /// <param name="selector">RML selector.</param>
    /// <returns>A snapshot of matching elements.</returns>
    public IReadOnlyList<RmlElement> QueryAll(string selector) => FindAll(selector, 0);

    /// <summary>Finds descendants with the exact native tag name, in breadth-first order.</summary>
    /// <param name="tag">Tag name, not a selector.</param>
    /// <returns>A snapshot of matching elements.</returns>
    public IReadOnlyList<RmlElement> GetElementsByTagName(string tag) => FindAll(tag, 1);

    /// <summary>Finds descendants with the exact native tag name and excludes children of elements with a specified tag.</summary>
    /// <param name="tag">The tag to match.</param>
    /// <param name="stopTag">The tag whose descendants should be skipped, or an empty string. Matching stop elements themselves are included.</param>
    /// <returns>A snapshot of matching elements in breadth-first order.</returns>
    public IReadOnlyList<RmlElement> GetElementsByTagName(string tag, string stopTag) => FindAll(tag, 1, RmlUi.Utf8Text(stopTag));

    /// <summary>Finds descendants with the exact class name, in breadth-first order.</summary>
    /// <param name="className">Class name, not a selector.</param>
    /// <returns>A snapshot of matching elements.</returns>
    public IReadOnlyList<RmlElement> GetElementsByClassName(string className) => FindAll(className, 2);

    private IReadOnlyList<RmlElement> FindAll(string query, int mode, string? stopTag = null)
    {
        var matches = Native.QueryMatches(Ui, Id, mode == 2 ? ClassName(query) : RmlUi.Utf8Name(query), mode, stopTag);
        var elements = new RmlElement[matches.Length];
        for (var i = 0; i < matches.Length; i++)
            elements[i] = new(_document, matches[i]);
        return elements;
    }

    /// <summary>Appends a new child element.</summary>
    /// <param name="tag">Tag name for the child.</param>
    /// <returns>The appended child.</returns>
    public RmlElement Append(string tag) => new(_document, Ui.Check(Native.Append(Id, RmlUi.Name(tag))));

    /// <summary>Tests whether the element has a class.</summary>
    /// <param name="name">Class name.</param>
    /// <returns>Whether the class is present.</returns>
    public bool HasClass(string name) => Ui.Check(Native.HasClass(Id, ClassName(name))) != 0;

    private static string ClassName(string name)
    {
        var text = RmlUi.Utf8Text(name);
        // Native RmlUi splits class lists on ASCII whitespace, so NBSP may itself be a class name.
        if (text.AsSpan().IndexOfAnyExcept(" \t\r\n") < 0)
            throw new ArgumentException("A class name must contain a character other than ASCII whitespace.", nameof(name));
        return text;
    }
    /// <summary>Tests whether the element has an attribute.</summary>
    /// <param name="name">Attribute name.</param>
    /// <returns>Whether the attribute is present.</returns>
    public bool HasAttribute(string name) => Ui.Check(Native.HasAttribute(Id, RmlUi.Utf8Name(name))) != 0;
    /// <summary>Gets an attribute value.</summary>
    /// <param name="name">Attribute name.</param>
    /// <returns>The value, or <see langword="null"/> when absent.</returns>
    public string? GetAttribute(string name) => HasAttribute(name) ? Ui.Read(Native.Attribute(Id, name)) : null;
    /// <summary>Gets a CSS property value.</summary>
    /// <param name="name">Property name.</param>
    /// <returns>The property value.</returns>
    public string GetStyle(string name) => Ui.Read(Native.Property(Id, RmlUi.Name(name)));

    private RmlElement Changed(long result)
    {
        Ui.Check(result);
        return this;
    }

    /// <summary>Updates a text node in place or replaces another element's children with plain text.</summary>
    /// <param name="text">Text content.</param>
    /// <returns>This element.</returns>
    public RmlElement SetText(string text) => Changed(Native.SetText(Id, RmlUi.Text(text)));
    /// <summary>Replaces children with parsed markup.</summary>
    /// <param name="markup">RML markup.</param>
    /// <returns>This element.</returns>
    public RmlElement SetInnerRml([StringSyntax(StringSyntaxAttribute.Xml)] string markup) =>
        Changed(Native.SetMarkup(Id, RmlUi.Utf8Text(markup)));

    /// <summary>Sets the element value.</summary>
    /// <param name="value">New value.</param>
    /// <returns>This element.</returns>
    public RmlElement SetValue(string value) => Changed(Native.SetValue(Id, RmlUi.Utf8Text(value)));
    /// <summary>Adds or removes a class.</summary>
    /// <param name="name">Class name.</param>
    /// <param name="enabled">When <see langword="true"/>, add the class. When <see langword="false"/>, remove it.</param>
    /// <returns>This element.</returns>
    public RmlElement SetClass(string name, bool enabled = true) => Changed(Native.SetClass(Id, ClassName(name), enabled));
    /// <summary>Sets an attribute.</summary>
    /// <param name="name">Attribute name.</param>
    /// <param name="value">Attribute value.</param>
    /// <returns>This element.</returns>
    public RmlElement SetAttribute(string name, string value) =>
        Changed(Native.SetAttribute(Id, RmlUi.Utf8Name(name), RmlUi.AttributeText(name, value)));

    /// <summary>Removes an attribute.</summary>
    /// <param name="name">Attribute name.</param>
    /// <returns>This element.</returns>
    public RmlElement RemoveAttribute(string name) => Changed(Native.RemoveAttribute(Id, RmlUi.Utf8Name(name)));
    /// <summary>Sets a CSS property.</summary>
    /// <param name="name">Property name.</param>
    /// <param name="value">Property value.</param>
    /// <returns>This element.</returns>
    public RmlElement SetStyle(string name, string value) =>
        Changed(Native.SetProperty(Id, RmlUi.Name(name), RmlUi.Text(value)));

    /// <summary>Removes a CSS property.</summary>
    /// <param name="name">Property name.</param>
    /// <returns>This element.</returns>
    public RmlElement RemoveStyle(string name) => Changed(Native.RemoveProperty(Id, RmlUi.Name(name)));
    /// <summary>Gives keyboard focus to this element.</summary>
    /// <returns>This element.</returns>
    public RmlElement Focus()
    {
        TryFocus();
        return this;
    }
    /// <summary>Removes keyboard focus from this element.</summary>
    /// <returns>This element.</returns>
    public RmlElement Blur() => Changed(Native.Blur(Id));

    /// <summary>Dispatches a click and drains resulting deferred events.</summary>
    /// <returns>This element.</returns>
    public RmlElement Click()
    {
        Ui.Check(Native.Click(Id));
        Ui.DispatchEvents();
        return this;
    }

    /// <summary>Registers a handler until this element is detached.</summary>
    /// <param name="eventType">Event type.</param>
    /// <param name="handler">Handler invoked after native dispatch.</param>
    /// <param name="capture">Listen during capture instead of bubbling.</param>
    /// <returns>This element.</returns>
    public RmlElement On(string eventType, Action<RmlEvent> handler, bool capture = false)
    {
        Subscribe(eventType, handler, capture);
        return this;
    }

    /// <summary>Registers a handler and returns an early-cancellation subscription.</summary>
    /// <param name="eventType">Event type.</param>
    /// <param name="handler">Handler invoked after native dispatch.</param>
    /// <param name="capture">Listen during capture instead of bubbling.</param>
    /// <returns>A subscription to dispose.</returns>
    public IDisposable Subscribe(string eventType, Action<RmlEvent> handler, bool capture = false) =>
        Ui.Listen(Id, "", eventType, handler, capture);

    /// <summary>Listens on the element and reports when the native listener detaches.</summary>
    /// <param name="eventType">The event name.</param>
    /// <param name="handler">The event handler to call after native event dispatch.</param>
    /// <param name="capture">Whether to listen during capture.</param>
    /// <param name="onDetach">A synchronous callback invoked once when the subscription is removed or its
    /// element is destroyed. Do not call RmlUi APIs from this callback.</param>
    /// <returns>A subscription that can be disposed to detach early.</returns>
    public IDisposable Subscribe(string eventType, Action<RmlEvent> handler, bool capture, Action onDetach)
    {
        ArgumentNullException.ThrowIfNull(onDetach);
        return Ui.Listen(Id, "", eventType, handler, capture, onDetach);
    }
}
