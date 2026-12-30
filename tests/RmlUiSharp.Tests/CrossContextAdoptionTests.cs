namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CrossContextAdoptionTests
{
    private sealed class Renderer : IRmlRenderer
    {
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
            System.Numerics.Vector2 translation, nuint texture) { }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QueuedEndpointsKeepTheirDispatchRootAndFollowMovedElements(bool closeSourceDuringDelivery)
    {
        using var ui = RmlUi.Create();
        ui.RegisterEventType("transfer", interruptible: true, bubbles: true);
        using var from = ui.CreateContext("transfer-source", 100, 100);
        using var to = ui.CreateContext("transfer-destination", 100, 100);
        using var source = from.LoadDocumentFromMemory("<rml><body><div id='panel'><div id='leaf'/></div></body></rml>");
        using var destination = to.LoadDocumentFromMemory("<rml><body><div id='slot'/></body></rml>");
        var oldRoot = from.RootElement;
        var panel = source["panel"];
        var leaf = source["leaf"];
        var alias = Assert.IsType<RmlElement>(panel.FirstChild);
        var dispatchRoots = new List<string>();
        var delivered = new List<RmlEventElements>();
        RmlEventElements? captured = null;
        using var migrate = from.Subscribe("transfer", _ =>
        {
            destination.AdoptElement(source.Root.RemoveChild(panel));
            destination["slot"].AppendChild(panel);
            if (closeSourceDuringDelivery) from.Dispose();
        }, capture: true);
        using var atSourceRoot = from.SubscribeWithElements("transfer", (_, endpoints) => captured = endpoints, capture: true);
        using var intercept = panel.InterceptWithEndpoints("transfer", (_, endpoints) =>
        {
            Assert.True(endpoints.Target.Matches(alias));
            Assert.True(endpoints.CurrentTarget.Matches(panel));
            var ancestor = endpoints.CurrentTarget;
            while (ancestor.TryGetParent(out var parent)) ancestor = parent;
            Assert.True(ancestor.IsContextRoot);
            dispatchRoots.Add(ancestor.ElementId);
            return RmlEventPropagation.Continue;
        });
        using var observe = panel.SubscribeWithElements("transfer", (_, endpoints) => delivered.Add(endpoints));

        Assert.True(leaf.DispatchEvent("transfer"));
        Assert.Same(destination, alias.OwnerDocument);
        Assert.Same(to, panel.Context);
        var first = Assert.Single(delivered);
        Assert.Same(destination, first.Target.Element?.OwnerDocument);
        Assert.Same(destination, first.CurrentTarget.Element?.OwnerDocument);
        if (closeSourceDuringDelivery)
            Assert.Null(captured);
        else
        {
            Assert.True(captured.HasValue);
            Assert.Same(oldRoot, captured.Value.CurrentTarget.ContextRoot);
            Assert.Same(destination, captured.Value.Target.Element?.OwnerDocument);
            from.Dispose();
        }

        Assert.True(leaf.DispatchEvent("transfer"));
        Assert.Equal(["transfer-source", "transfer-destination"], dispatchRoots);
        Assert.Equal(2, delivered.Count);
        Assert.Same(destination, delivered[1].CurrentTarget.Element?.OwnerDocument);
        observe.Dispose();
        Assert.True(leaf.DispatchEvent("transfer"));
        Assert.Equal(2, delivered.Count);
    }

    [Fact]
    public void RebindsDetachedEndpointsBeforeTheOldContextCloses()
    {
        using var ui = RmlUi.Create();
        using var from = ui.CreateContext("detached-source", 100, 100);
        using var to = ui.CreateContext("detached-destination", 100, 100);
        using var source = from.CreateDocument();
        using var destination = to.CreateDocument();
        var element = source.CreateElement("div");
        var checkedEndpoint = false;
        using var inspect = element.InterceptWithEndpoints("click", (_, endpoints) =>
        {
            Assert.True(endpoints.Target.Matches(element));
            Assert.True(endpoints.Target.IsSameElement(endpoints.CurrentTarget));
            Assert.False(endpoints.Target.TryGetParent(out var parent));
            Assert.False(parent.IsAvailable);
            checkedEndpoint = true;
            return RmlEventPropagation.Continue;
        });

        Assert.Same(element, destination.AdoptElement(element));
        from.Dispose();
        Assert.True(element.IsDetached);
        Assert.True(element.DispatchEvent("click"));
        Assert.True(checkedEndpoint);
        destination.Root.AppendChild(element);
        Assert.Same(to, element.Context);
    }

    [Fact]
    public void RejectsDifferentManagersAndScalesBeforeTransferring()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new Renderer()).Build();
        using var from = ui.CreateContext("original", 100, 100);
        using var differentRenderer = ui.CreateContext("different-renderer", 100, 100, renderer: new Renderer());
        using var sameRenderer = ui.CreateContext("same-renderer", 100, 100);
        using var source = from.CreateDocument();
        using var foreign = differentRenderer.CreateDocument();
        using var destination = sameRenderer.CreateDocument();
        var element = source.CreateElement("div");

        Assert.Throws<RmlException>(() => foreign.AdoptElement(element));
        sameRenderer.SetScale(2);
        Assert.Throws<RmlException>(() => destination.AdoptElement(element));
        sameRenderer.SetScale(1);
        source.Root.AppendChild(element);
        Assert.Same(from, element.Context);
    }

    [Fact]
    public void FreshDetachedLeavesBindOnlyWhenInsertedIntoTheDestination()
    {
        using var ui = RmlUi.Create();
        using var from = ui.CreateContext("fresh-source", 100, 100);
        using var to = ui.CreateContext("fresh-destination", 100, 100);
        using var sourceModel = from.CreateDataModel("deck").Bind("caption", "source");
        using var destinationModel = to.CreateDataModel("deck").Bind("caption", "destination");
        using var source = from.LoadDocumentFromMemory("<rml><body data-model='deck'/></rml>");
        using var destination = to.LoadDocumentFromMemory("<rml><body data-model='deck'><div id='slot'/></body></rml>");
        var leaf = source.CreateElement("div").SetAttribute("data-attr-title", "caption")
            .SetAttribute("data-event-click", "caption = 'selected'");
        var text = source.CreateTextNode("detached text");
        Assert.False(leaf.ApplyDataViewsAndControllers());

        Assert.Same(leaf, destination.AdoptElement(leaf));
        Assert.Same(text, destination.AdoptElement(text));
        Assert.True(leaf.IsDetached);
        Assert.True(text.IsDetached);
        leaf.DispatchEvent("click");
        to.Update();
        Assert.Null(leaf.GetAttribute("title"));
        Assert.Equal("destination", destinationModel.GetString("caption"));

        var slot = destination["slot"];
        slot.AppendChild(leaf);
        slot.AppendChild(text);
        to.Update();
        Assert.Equal("destination", leaf.GetAttribute("title"));
        Assert.Equal("detached text", slot.TextContent);
        leaf.Click();
        to.Update();
        Assert.Equal("selected", leaf.GetAttribute("title"));
        Assert.Equal("source", sourceModel.GetString("caption"));
    }

    [Fact]
    public void PreviouslyInsertedLeafCannotUseTheFreshAdoptionException()
    {
        using var ui = RmlUi.Create();
        using var from = ui.CreateContext("previous-source", 100, 100);
        using var to = ui.CreateContext("previous-destination", 100, 100);
        using var model = from.CreateDataModel("deck").Bind("caption", "source");
        using var source = from.LoadDocumentFromMemory("<rml><body data-model='deck'/></rml>");
        using var destination = to.CreateDocument();
        var leaf = source.CreateElement("div").SetAttribute("data-attr-title", "caption");
        source.Root.AppendChild(leaf);
        from.Update();
        Assert.Equal("source", leaf.GetAttribute("title"));

        var detached = source.Root.RemoveChild(leaf).RemoveAttribute("data-attr-title").RemoveAttribute("title");
        Assert.Throws<RmlException>(() => destination.AdoptElement(detached));
        Assert.True(detached.IsDetached);
        source.Root.AppendChild(detached);
        Assert.Same(source, detached.OwnerDocument);
    }

    [Fact]
    public void AdoptionLeavesTheDestinationModelAloneUntilInsertion()
    {
        using var ui = RmlUi.Create();
        using var from = ui.CreateContext("binding-source", 100, 100);
        using var to = ui.CreateContext("binding-destination", 100, 100);
        using var model = to.CreateDataModel("deck").Bind("caption", "ready");
        using var source = from.LoadDocumentFromMemory("""
            <rml><body><div id="panel"><div id="leaf" data-attr-title="caption"
                data-event-click="caption = 'selected'"/></div></body></rml>
            """);
        using var destination = to.LoadDocumentFromMemory("""
            <rml><body data-model="deck"><div id="slot" data-attr-title="caption"/></body></rml>
            """);
        to.Update();
        var slot = destination["slot"];
        var panel = source["panel"];
        var leaf = source["leaf"];
        Assert.Equal("ready", slot.GetAttribute("title"));
        Assert.Null(leaf.GetAttribute("title"));

        var detached = source.Root.RemoveChild(panel);
        Assert.Same(detached, destination.AdoptElement(detached));
        Assert.True(panel.IsDetached);
        Assert.Null(leaf.OwnerDocument);
        leaf.DispatchEvent("click");
        to.Update();
        Assert.Equal("ready", model.GetString("caption"));
        Assert.Equal("ready", slot.GetAttribute("title"));
        Assert.Null(leaf.GetAttribute("title"));

        slot.AppendChild(panel);
        to.Update();
        Assert.Same(destination, leaf.OwnerDocument);
        Assert.Equal("ready", leaf.GetAttribute("title"));
        leaf.Click();
        to.Update();
        Assert.Equal("selected", model.GetString("caption"));
        Assert.Equal("selected", leaf.GetAttribute("title"));
        Assert.Equal("selected", slot.GetAttribute("title"));
    }
}
