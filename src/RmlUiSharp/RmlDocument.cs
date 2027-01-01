using RmlUiSharp.Interop;

namespace RmlUiSharp;

/// <summary>Controls whether other documents can receive focus.</summary>
public enum RmlModalFlag
{
    /// <summary>Clear the modal state.</summary>
    None,
    /// <summary>Block focus outside the document.</summary>
    Modal,
    /// <summary>Retain the existing modal state.</summary>
    Keep
}

/// <summary>Controls which element receives focus when a document is shown.</summary>
public enum RmlFocusFlag
{
    /// <summary>Leave focus unchanged.</summary>
    None,
    /// <summary>Focus the document itself.</summary>
    Document,
    /// <summary>Restore focus to the last focused element.</summary>
    Keep,
    /// <summary>Prefer the first autofocus element, falling back to the document.</summary>
    Auto
}

/// <summary>Controls scrolling when a document is shown.</summary>
public enum RmlScrollFlag
{
    /// <summary>Leave scrolling unchanged.</summary>
    None,
    /// <summary>Scroll the focused element into view.</summary>
    Auto
}

/// <summary>A loaded RML document owned by a context.</summary>
public sealed partial class RmlDocument : IDisposable
{
    /// <summary>Gets the context that owns this document.</summary>
    public RmlContext Context { get; }
    /// <summary>Gets the document root element.</summary>
    public RmlElement Root { get; }
    /// <summary>Gets whether this document or its context has been disposed.</summary>
    public bool IsDisposed { get => field || Context.IsDisposed; private set; }

    internal RmlDocument(RmlContext context, long id)
    {
        Context = context;
        Root = new(this, id);
    }

    internal void Guard()
    {
        Context.Guard();
        ObjectDisposedException.ThrowIf(IsDisposed, this);
    }

    /// <summary>Gets or sets the document title.</summary>
    public string Title
    {
        get => Context.Ui.Read(Native.Title(Root.Id));
        set => Context.Ui.Check(Native.SetTitle(Root.Id, RmlUi.Text(value)));
    }

    /// <summary>Gets whether the document is currently visible.</summary>
    public bool IsVisible => Root.IsVisible;
    /// <summary>Gets an element by its ID, or throws when no such element exists.</summary>
    /// <param name="id">Element ID.</param>
    public RmlElement this[string id] => Root.GetById(id) ?? throw new KeyNotFoundException($"No element with ID '{id}'.");
    /// <summary>Finds an element by ID.</summary>
    /// <param name="id">Element ID.</param>
    /// <returns>The element, or <see langword="null"/>.</returns>
    public RmlElement? GetById(string id) => Root.GetById(id);
    /// <summary>Finds the first element matching a selector.</summary>
    /// <param name="selector">RML selector.</param>
    /// <returns>The matching element, or <see langword="null"/>.</returns>
    public RmlElement? Query(string selector) => Root.Query(selector);
    /// <summary>Finds all elements matching a selector.</summary>
    /// <param name="selector">RML selector.</param>
    /// <returns>A snapshot of matching elements.</returns>
    public IReadOnlyList<RmlElement> QueryAll(string selector) => Root.QueryAll(selector);

    internal RmlElement FinishDetached(long result)
    {
        try { return new(this, Context.Ui.Check(result)); }
        catch when (result > 0)
        {
            // A plugin can fail after RmlUi has created a node but before its owner receives it.
            Context.Ui.DiscardDetached(result);
            throw;
        }
    }

    /// <summary>Creates a detached element associated with this document.</summary>
    /// <param name="tag">Element tag name.</param>
    /// <returns>A detached root that can be inserted or explicitly released.</returns>
    public RmlElement CreateElement(string tag) => FinishDetached(Native.CreateElement(Root.Id, RmlUi.Name(tag)));

    /// <summary>Creates a detached plain text node associated with this document.</summary>
    /// <param name="text">Raw text content.</param>
    /// <returns>A detached root that can be inserted or explicitly released.</returns>
    public RmlElement CreateTextNode(string text) => FinishDetached(Native.CreateTextNode(Root.Id, RmlUi.Text(text)));

    /// <summary>Copies an element and its DOM descendants into a detached tree owned by this document.</summary>
    /// <param name="source">An attached or detached element from a live document in this UI session.</param>
    /// <returns>A new root that can be inserted into this document or explicitly released.</returns>
    /// <remarks>
    /// Copies raw text, supported attributes, active classes and inline style of plain elements, text nodes, native forms,
    /// native progress, supported native selects and textareas, eligible plain-text, checkbox, range, button and submit inputs,
    /// and registered managed elements.
    /// Forms submit using the destination controls. The progress factory creates a fresh fill.
    /// The checkbox factory restores checked, value and disabled state from the copied attributes.
    /// The button and submit factories recreate unchanged native labels from the value attribute. Import the whole input with its label.
    /// The range factory creates fresh widget children and initializes them with the current slider value.
    /// The copied value attribute reflects the live slider value. Import fails if the native range rejects that value.
    /// A closed, unfocused and unscrolled select recreates its installed options and current selection by index.
    /// Option labels may contain plain elements and text. A populated select requires a selection matching its value.
    /// An unfocused, unscrolled textarea or plain-text input recreates its native editor with its current value and attributes.
    /// Import requires default selection, no active composition, and no authored children. A plain-text input also requires the default caret.
    /// Managed factories run again. Import requires every managed element in the subtree to have its original factory still active.
    /// Subscriptions, focus and animation progress stay with the source.
    /// Import supports up to 256 levels. Pseudo-class overrides for checkbox checked state and input disabled
    /// state are unsupported, as are password inputs and other native compound controls. Sources inside unsupported controls,
    /// document roots, non-DOM sources, inline event handlers, attached data models, structural data binding declarations
    /// and native pointer values are also unsupported.
    /// </remarks>
    public RmlElement ImportElement(RmlElement source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FinishDetached(Native.ImportElement(Root.Id, source.Id));
    }

    /// <summary>Shows the document.</summary>
    /// <param name="modal">Whether the document should be modal.</param>
    /// <returns>This document.</returns>
    public RmlDocument Show(bool modal = false) => Show(modal ? RmlModalFlag.Modal : RmlModalFlag.None);

    /// <summary>Shows the document with explicit modality, focus and scroll behavior.</summary>
    public RmlDocument Show(RmlModalFlag modal, RmlFocusFlag focus = RmlFocusFlag.Auto, RmlScrollFlag scroll = RmlScrollFlag.Auto)
    {
        if (!Enum.IsDefined(modal)) throw new ArgumentOutOfRangeException(nameof(modal));
        if (!Enum.IsDefined(focus)) throw new ArgumentOutOfRangeException(nameof(focus));
        if (!Enum.IsDefined(scroll)) throw new ArgumentOutOfRangeException(nameof(scroll));
        Context.Ui.Check(Native.Show(Root.Id, modal, focus, scroll));
        return this;
    }

    /// <summary>Gets the source URL recorded by the native document.</summary>
    public string SourceUrl => Context.Ui.Read(Native.SourceUrl(Root.Id));

    /// <summary>Gets whether the document is modal.</summary>
    public bool IsModal => Context.Ui.Check(Native.IsModal(Root.Id)) != 0;

    /// <summary>Brings the document to the front of the stack.</summary>
    public RmlDocument PullToFront()
    {
        Context.Ui.Check(Native.PullToFront(Root.Id));
        return this;
    }

    /// <summary>Sends the document to the back of the stack.</summary>
    public RmlDocument PushToBack()
    {
        Context.Ui.Check(Native.PushToBack(Root.Id));
        return this;
    }

    /// <summary>Updates this document's layout and position immediately.</summary>
    public RmlDocument UpdateDocument()
    {
        Context.Ui.Check(Native.UpdateDocument(Root.Id));
        return this;
    }

    /// <summary>Finds a tab stop from the document root without moving focus.</summary>
    /// <param name="forward">Search from the start when true, or from the end when false.</param>
    /// <returns>The first tab stop found in the chosen direction, or null if none exists.</returns>
    /// <remarks>Update the document or context before searching after changes that affect tab stops.</remarks>
    public RmlElement? FindNextTabElement(bool forward = true) => FindNextTabElement(Root, forward, wrapAround: false);

    /// <summary>Finds the next or previous tabbable element within this document.</summary>
    public RmlElement? FindNextTabElement(RmlElement current, bool forward = true, bool wrapAround = true)
    {
        ArgumentNullException.ThrowIfNull(current);
        var id = Context.Ui.Check(Native.FindNextTabElement(Root.Id, current.Id, forward, wrapAround));
        return id == 0 ? null : new(this, id);
    }

    /// <summary>Passes a trusted script to the session's script loader and, if declined, to the native document.</summary>
    public RmlDocument LoadInlineScript(string content, string sourcePath = "[inline]", int sourceLine = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceLine);
        Context.Ui.Check(Native.LoadInlineScript(Root.Id, RmlUi.Text(content), RmlUi.Name(sourcePath), sourceLine));
        return this;
    }

    /// <summary>Passes a trusted script path as supplied to the session's script loader and, if declined, to the native document.</summary>
    public RmlDocument LoadExternalScript(string sourcePath)
    {
        Context.Ui.Check(Native.LoadExternalScript(Root.Id, RmlUi.Utf8Name(sourcePath)));
        return this;
    }

    /// <summary>Hides the document.</summary>
    /// <returns>This document.</returns>
    public RmlDocument Hide()
    {
        Context.Ui.Check(Native.Hide(Root.Id));
        return this;
    }

    /// <summary>Reloads stylesheets affecting the document.</summary>
    /// <returns>This document.</returns>
    public RmlDocument ReloadStyles()
    {
        Context.Ui.Check(Native.ReloadStyles(Root.Id));
        return this;
    }

    /// <summary>Closes and disposes the document.</summary>
    public void Close() => Dispose();

    internal void Invalidate() => IsDisposed = true;

    /// <summary>Closes the native document and invalidates its elements.</summary>
    public void Dispose()
    {
        if (IsDisposed)
            return;
        var id = Root.Id;
        var result = Native.Close(id);
        if (result >= 0)
        {
            Invalidate();
            Context.ForgetDocument(id);
        }
        Context.Ui.Check(result);
    }
}
