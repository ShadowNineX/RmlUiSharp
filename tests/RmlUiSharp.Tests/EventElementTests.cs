namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class EventElementTests
{
    [Fact]
    public void ResolvesAnonymousTargetsAndCurrentElementsInTheCorrectDocument()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", true, true);
        using var context = ui.CreateContext("app", 400, 200);
        const string markup = "<rml><body><div><button/></div></body></rml>";
        using var first = context.LoadDocumentFromMemory(markup);
        using var second = context.LoadDocumentFromMemory(markup);
        var button = second.Query("button")!;
        RmlEventElements delivered = default;
        using var atContext = context.SubscribeWithElements("selection", (e, elements) =>
        {
            Assert.Equal("", e.TargetId);
            Assert.Equal("app", e.CurrentTargetId);
            Assert.Equal(RmlEventPhase.Capture, e.Phase);
            Assert.Same(context.RootElement, elements.CurrentTarget.ContextRoot);
            Assert.Null(elements.CurrentTarget.Element);
            Assert.Null(elements.Target.ContextRoot);
            elements.Target.Element!.SetClass("handled");
            delivered = elements;
        }, capture: true);
        using var atParent = second.Query("div")!.SubscribeWithElements("selection", (e, elements) =>
        {
            Assert.Equal("", e.CurrentTargetId);
            Assert.Equal(RmlEventPhase.Bubble, e.Phase);
            var parent = elements.CurrentTarget.Element!;
            Assert.Equal("div", parent.TagName);
            Assert.True(elements.Target.Element!.HasClass("handled"));
            parent.SetClass("parent");
        });

        Assert.True(button.DispatchEvent("selection"));
        Assert.True(button.HasClass("handled"));
        Assert.True(second.Query("div")!.HasClass("parent"));
        Assert.False(first.Query("button")!.HasClass("handled"));
        second.Close();
        Assert.Throws<ObjectDisposedException>(() => delivered.Target.Element!.TagName);
        Assert.Equal("#root", delivered.CurrentTarget.ContextRoot!.TagName);
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => delivered.CurrentTarget.ContextRoot!.TagName);
    }

    [Fact]
    public void ResolvesNestedDocumentElementsThroughTheirLoadedDocument()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", true, true);
        using var context = ui.CreateContext("app", 400, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var nested = document.Root.Append("body");
        var button = nested.Append("button");
        RmlEventElements delivered = default;
        using var subscription = nested.SubscribeWithElements("selection", (_, elements) => delivered = elements);

        Assert.True(button.DispatchEvent("selection"));
        Assert.Equal("button", delivered.Target.Element!.TagName);
        Assert.Equal("body", delivered.CurrentTarget.Element!.TagName);
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => delivered.Target.Element.TagName);
        Assert.Throws<ObjectDisposedException>(() => delivered.CurrentTarget.Element.TagName);
    }

    [Fact]
    public void ResolvesAnEndpointAttachedByAnEarlierDeferredHandler()
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", true, true);
        using var context = ui.CreateContext("app", 400, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        var detached = document.CreateElement("button");
        RmlEventElements delivered = default;
        using var attach = detached.Subscribe("selection", _ => document.Root.AppendChild(detached));
        using var observe = detached.SubscribeWithElements("selection", (_, elements) => delivered = elements);

        Assert.True(detached.DispatchEvent("selection"));
        Assert.Equal("button", delivered.Target.Element!.TagName);
        Assert.Same(delivered.Target.Element, delivered.CurrentTarget.Element);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TearsDownContextsWithAnActiveUnloadListener(bool shutdown)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("app", 400, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
        using var observer = context.SubscribeWithElements("unload", (_, _) => { }, capture: true);

        if (shutdown) ui.Dispose();
        else context.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReportsUnavailableTargetsWhenEarlierDeferredHandlersRemoveThem(bool unloadDocument)
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("selection", true, true);
        using var context = ui.CreateContext("app", 400, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div><button/></div></body></rml>");
        var parent = document.Query("div")!;
        var button = document.Query("button")!;
        using var remove = context.Subscribe("selection", _ =>
        {
            if (unloadDocument) document.Close();
            else parent.SetInnerRml("<button/>");
        }, capture: true);
        var delivered = false;
        using var observe = context.SubscribeWithElements("selection", (e, elements) =>
        {
            Assert.Equal("", e.TargetId);
            Assert.Null(elements.Target.Element);
            Assert.Null(elements.Target.ContextRoot);
            Assert.Same(context.RootElement, elements.CurrentTarget.ContextRoot);
            delivered = true;
        });

        Assert.True(button.DispatchEvent("selection"));
        Assert.True(delivered);
    }
}
