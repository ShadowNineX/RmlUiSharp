namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DocumentFocusTests
{
    [Fact]
    public void HidingAndClosingAModalDocumentRestoreFocusWithDistinctNativeEvents()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("modal-lifetime", 320, 200);
        using var previous = context.LoadDocumentFromMemory("<rml><body><input id='prior'/></body></rml>").Show();
        using var modal = context.LoadDocumentFromMemory("<rml><body id='modal'><input id='field' autofocus=''/></body></rml>");
        context.Update();
        var prior = previous["prior"];
        var field = modal["field"];
        Assert.True(prior.TryFocus());

        var events = new List<(string Type, string Target)>();
        using var hide = modal.Root.Intercept("hide", RecordEvent);
        using var unload = modal.Root.Intercept("unload", RecordEvent);
        using var focus = prior.Intercept("focus", RecordEvent);
        modal.Show(RmlModalFlag.Modal, RmlFocusFlag.Auto, RmlScrollFlag.None);
        Assert.True(modal.IsModal);
        Assert.Equal("field", context.FocusElement?.ElementId);
        Assert.False(prior.TryFocus());

        Assert.Same(modal, modal.Hide());
        Assert.False(modal.IsVisible);
        Assert.False(modal.IsModal);
        Assert.False(modal.IsDisposed);
        Assert.Same(context, modal.Root.Context);
        Assert.Same(modal, field.OwnerDocument);
        Assert.Equal(2, context.DocumentCount);
        Assert.Equal("prior", context.FocusElement?.ElementId);
        Assert.Equal([("hide", "modal"), ("focus", "prior")], events);

        modal.Show(RmlModalFlag.Keep, RmlFocusFlag.Keep, RmlScrollFlag.None);
        Assert.True(modal.IsModal);
        Assert.Equal("field", context.FocusElement?.ElementId);
        events.Clear();
        modal.Close();
        Assert.True(modal.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => field.ElementId);
        Assert.Equal(1, context.DocumentCount);
        Assert.Equal("prior", context.FocusElement?.ElementId);
        modal.Close();
        context.Update();
        Assert.Equal([("unload", "modal"), ("focus", "prior")], events);

        RmlEventPropagation RecordEvent(RmlEvent value)
        {
            events.Add((value.Type, value.TargetId));
            return RmlEventPropagation.Continue;
        }
    }

    [Fact]
    public void UpdatingOneDocumentRefreshesItsLayoutWithoutUpdatingTheOtherDocument()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("document-layout", 320, 200);
        const string markup = "<rml><body><div id='box' style='display:block;width:40px;height:20px;'/></body></rml>";
        using var first = context.LoadDocumentFromMemory(markup).Show();
        using var second = context.LoadDocumentFromMemory(markup).Show();
        context.Update();
        var firstBox = first["box"];
        var secondBox = second["box"];
        Assert.Equal(40f, firstBox.Bounds.Width);
        Assert.Equal(40f, secondBox.Bounds.Width);

        firstBox.SetStyle("width", "60px");
        secondBox.SetStyle("width", "80px");
        Assert.Same(first, first.UpdateDocument());
        Assert.Equal(60f, firstBox.Bounds.Width);
        Assert.Equal(40f, secondBox.Bounds.Width);
        context.Update();
        Assert.Equal(80f, secondBox.Bounds.Width);
    }
}
