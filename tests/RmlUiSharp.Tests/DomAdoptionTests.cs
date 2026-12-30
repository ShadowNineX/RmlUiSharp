namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DomAdoptionTests
{
    private sealed class OwnedElement : IRmlCustomElement
    {
        public int Releases { get; private set; }
        public void OnRelease() => Releases++;
    }

    [Fact]
    public void AdoptionKeepsExistingAliasesAndSubscriptionsAliveAfterSourceClose()
    {
        var behavior = new OwnedElement();
        using var ui = RmlUi.Create();
        ui.RegisterElementInstancer("movable-panel", _ => behavior);
        using var context = ui.CreateContext("adoption", 160, 120);
        using var source = context.LoadDocumentFromMemory("""
            <rml><head><style>#leaf { display: block; width: 10px; height: 12px; }</style></head>
              <body><movable-panel id="panel" style="display:block">
                <div id="leaf">ready</div>
              </movable-panel></body>
            </rml>
            """).Show();
        using var destination = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #slot { display: block; }
              #leaf { display: block; width: 40px; height: 12px; }
            </style></head>
              <body><div id="slot"/></body>
            </rml>
            """).Show();
        context.Update();

        var panel = source["panel"];
        var leaf = source["leaf"];
        Assert.Equal(10f, leaf.Bounds.Width);
        var leafAlias = Assert.Single(panel.QueryAll("#leaf"));
        var text = Assert.IsType<RmlElement>(leaf.FirstChild);
        var style = Assert.IsAssignableFrom<RmlStyleSheet>(leaf.GetStyleSheet());
        var endpointMatched = false;
        var deferredCount = 0;
        RmlEventElements observed = default;
        using var intercept = leaf.InterceptWithEndpoints("click", (_, endpoints) =>
        {
            endpointMatched = endpoints.Target.Matches(leafAlias);
            return RmlEventPropagation.Continue;
        });
        using var subscription = leafAlias.SubscribeWithElements("click", (_, endpoints) =>
        {
            deferredCount++;
            observed = endpoints;
        });

        var detached = source.Root.RemoveChild(panel);
        Assert.Same(detached, destination.AdoptElement(detached));
        Assert.Null(leaf.OwnerDocument);
        Assert.True(panel.IsDetached);
        source.Close();
        context.Update();
        Assert.Equal(0, behavior.Releases);
        Assert.Equal("ready", text.GetTextNodeText());

        destination["slot"].AppendChild(panel);
        context.Update();
        Assert.Same(destination, leafAlias.OwnerDocument);
        Assert.Equal(40f, leaf.Bounds.Width);
        Assert.Contains(style.GetElementProperties(leafAlias),
            property => property.Name == "width" && property.NumericValue.Number == 40);
        leaf.Click();
        ui.DispatchEvents();
        Assert.True(endpointMatched);
        Assert.Equal(1, deferredCount);
        Assert.Same(destination, observed.Target.Element?.OwnerDocument);
        subscription.Dispose();
        leaf.Click();
        ui.DispatchEvents();
        Assert.Equal(1, deferredCount);

        destination.Close();
        context.Update();
        Assert.Equal(1, behavior.Releases);
        Assert.Throws<ObjectDisposedException>(() => leafAlias.TagName);
    }

    [Fact]
    public void KeepsTheLatestDetachedOwnerAcrossRepeatedAdoptionAndRelease()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("repeat-adoption", 100, 100);
        using var first = context.CreateDocument();
        using var second = context.CreateDocument();
        using var third = context.CreateDocument();

        var root = first.CreateElement("div");
        root.AppendChild(first.CreateTextNode("text"));
        second.AdoptElement(root);
        var alias = Assert.IsType<RmlElement>(root.FirstChild);
        first.AdoptElement(root);
        third.AdoptElement(root);
        first.Close();
        second.Close();
        context.Update();
        Assert.Equal("text", alias.GetTextNodeText());
        root.ReleaseDetached();
        Assert.Throws<RmlException>(() => alias.TagName);
    }

    [Fact]
    public void AdoptionRejectsInvalidRootsAndBindingsBeforeChangingOwnership()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("adoption-rejection", 100, 100);
        using var otherContext = ui.CreateContext("other-adoption-context", 100, 100);
        using var source = context.CreateDocument();
        using var destination = context.CreateDocument();
        using var foreign = otherContext.CreateDocument();
        var root = source.CreateElement("div");
        var leaf = root.AppendChild(source.CreateTextNode("ready"));

        Assert.Throws<ArgumentException>(() => foreign.AdoptElement(root));
        Assert.Throws<RmlException>(() => destination.AdoptElement(source.Root));
        Assert.Throws<RmlException>(() => destination.AdoptElement(leaf));
        Assert.Throws<RmlException>(() => destination.AdoptElement(source.CreateElement("img")));
        root.SetAttribute("data-model", "demo");
        Assert.Throws<RmlException>(() => destination.AdoptElement(root));
        root.RemoveAttribute("data-model");
        using (context.CreateDataModel("demo"))
            Assert.Throws<RmlException>(() => destination.AdoptElement(root));
        var nonDom = root.AppendChild(source.CreateElement("div"), dom: false);
        Assert.Throws<RmlException>(() => destination.AdoptElement(root));
        root.RemoveChild(nonDom).ReleaseDetached();

        source.Root.AppendChild(root);
        Assert.Same(source, leaf.OwnerDocument);
        source.Close();
        Assert.Throws<ObjectDisposedException>(() => leaf.GetTextNodeText());
    }

    [Theory]
    [InlineData("document")]
    [InlineData("context")]
    [InlineData("session")]
    public void AdoptedDetachedRootIsDestroyedWithDestination(string close)
    {
        var behavior = new OwnedElement();
        using var ui = RmlUi.Create();
        ui.RegisterElementInstancer("movable-panel", _ => behavior);
        using var context = ui.CreateContext("adoption-detached-close", 100, 100);
        using var source = context.CreateDocument();
        using var destination = context.CreateDocument();
        var root = source.CreateElement("movable-panel");
        destination.AdoptElement(root);

        source.Close();
        Assert.Equal(0, behavior.Releases);
        switch (close)
        {
            case "document": destination.Close(); break;
            case "context": context.Dispose(); break;
            case "session": ui.Dispose(); break;
        }
        Assert.Equal(1, behavior.Releases);
        Assert.Throws<ObjectDisposedException>(() => root.IsDetached);
        context.Dispose();
        Assert.Equal(1, behavior.Releases);
    }

    [Fact]
    public void AdoptionRejectsAnElementWithAnActiveDecorator()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("adoption-effects", 100, 100);
        using var source = context.LoadDocumentFromMemory("""
            <rml><head><style>
                @decorator shade : horizontal-gradient { start-color: red; stop-color: blue; }
                #panel { decorator: shade; }
            </style></head><body><div id="panel"/></body></rml>
            """).Show();
        using var destination = context.CreateDocument();
        context.Update();
        var panel = source["panel"];
        Assert.True(panel.GetComputedStyle().HasDecorator);
        source.Root.RemoveChild(panel);
        Assert.Throws<RmlException>(() => destination.AdoptElement(panel));
        source.Root.AppendChild(panel);
        Assert.Same(source, panel.OwnerDocument);
    }
}
