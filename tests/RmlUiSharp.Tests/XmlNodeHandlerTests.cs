namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class XmlNodeHandlerTests
{
    [Fact]
    public void HandlesNativeStartDataAndEndWithOrdinaryBuiltInParsing()
    {
        var starts = new List<RmlXmlElementStart>();
        var data = new List<RmlXmlNodeData>();
        var ends = new List<RmlXmlNodeEnd>();
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("FLIGHT-LINE", new(
            OnStart: start => { starts.Add(start); return RmlXmlNodeCreation.CreateElement; },
            OnEnd: ends.Add,
            OnData: entry => { data.Add(entry); return RmlXmlNodeDataAction.Suppress; }));
        using var context = ui.CreateContext("xml-handler-controls", 320, 240);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>Flight plan</title><style>flight-line { display: block; width: 42px; }</style></head>
            <body><flight-line id="line" label="Air &amp; Sea">discard me<strong>kept</strong></flight-line>
            <select id="destination"><option value="one">One</option><option value="two">Two</option></select>
            <tabset id="tabs"><tabs><tab>Plan</tab></tabs><panels><panel>Details</panel></panels></tabset>
            </body></rml>
            """, "views/flight.rml").Show();
        context.Update();

        Assert.Equal("Flight plan", document.Title);
        Assert.Equal(42, document["line"].Bounds.Width);
        Assert.Equal("kept", document["line"].TextContent);
        Assert.Equal(2, document["destination"].OptionCount);
        Assert.Equal(1, document["tabs"].TabCount);
        var opened = Assert.Single(starts);
        Assert.Equal("flight-line", opened.Name);
        Assert.Equal("Air & Sea", opened.Attributes["label"]);
        Assert.Equal("views/flight.rml", opened.Location.SourceUrl);
        var contents = Assert.Single(data);
        Assert.Equal("flight-line", contents.OpeningName);
        Assert.Equal("discard me", contents.Text);
        Assert.Equal(RmlXmlDataKind.Text, contents.Kind);
        var closed = Assert.Single(ends);
        Assert.Equal("flight-line", closed.OpeningName);
        Assert.Equal("flight-line", closed.ClosingName);
        Assert.Equal(opened.Location.SourceUrl, closed.Location.SourceUrl);
    }

    [Fact]
    public void CanUseExistingParentAndRegistrationEndsAtShutdown()
    {
        const string markup = "<rml><body><flight-group id='wrapper'><strong id='child'>Ready</strong></flight-group></body></rml>";
        int calls = 0;
        using (var ui = RmlUi.Create())
        {
            ui.RegisterXmlNodeHandler("flight-group", new(OnStart: _ => { calls++; return RmlXmlNodeCreation.UseParent; }));
            using var context = ui.CreateContext("xml-handler-first", 320, 240);
            using var document = context.LoadDocumentFromMemory(markup);
            Assert.Null(document.GetById("wrapper"));
            Assert.Equal("Ready", document["child"].TextContent);
            Assert.Equal(1, calls);
        }

        using var next = RmlUi.Create();
        using var nextContext = next.CreateContext("xml-handler-next", 320, 240);
        using var nextDocument = nextContext.LoadDocumentFromMemory(markup);
        Assert.Equal("Ready", nextDocument["wrapper"].TextContent);
        Assert.Equal(1, calls);
        Assert.Same(next, next.RegisterXmlNodeHandler("flight-group", new()));
    }

    [Fact]
    public void VisitorFailurePreservesExceptionAndDiscardsIncompleteDocument()
    {
        var failure = new InvalidOperationException("XML handler failure.");
        var ended = new List<RmlXmlNodeEnd>();
        bool fail = true;
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("flight-slot", new(
            OnStart: _ => fail ? throw failure : RmlXmlNodeCreation.CreateElement,
            OnEnd: ended.Add));
        using var context = ui.CreateContext("xml-handler-error", 320, 240);
        const string markup = "<rml><body><flight-slot id='slot'>Ready</flight-slot></body></rml>";

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => context.LoadDocumentFromMemory(markup)));
        Assert.Equal(0, context.DocumentCount);
        Assert.Empty(ended);

        fail = false;
        using var document = context.LoadDocumentFromMemory(markup);
        Assert.Equal("Ready", document["slot"].TextContent);
        Assert.Equal("flight-slot", Assert.Single(ended).ClosingName);
    }

    [Fact]
    public void PersistentCDataRulesStillClassifyCustomNodeContents()
    {
        var data = new List<RmlXmlNodeData>();
        using var ui = RmlUi.Create();
        ui.RegisterPersistentXmlCDataTag("flight-code").RegisterXmlNodeHandler("flight-code", new(OnData: entry =>
        {
            data.Add(entry);
            return RmlXmlNodeDataAction.Suppress;
        }));
        using var context = ui.CreateContext("xml-handler-cdata", 320, 240);
        using var document = context.LoadDocumentFromMemory("<rml><body><flight-code id='code'>a < b</flight-code></body></rml>");
        Assert.Empty(document["code"].TextContent);
        var contents = Assert.Single(data);
        Assert.Equal("a < b", contents.Text);
        Assert.Equal(RmlXmlDataKind.CData, contents.Kind);
    }

    [Theory]
    [InlineData("head")]
    [InlineData("title")]
    [InlineData("select")]
    [InlineData("option")]
    [InlineData("tabs")]
    [InlineData("svg")]
    [InlineData("lottie")]
    [InlineData("flight slot")]
    public void RefusesReservedOrInvalidNames(string name)
    {
        using var ui = RmlUi.Create();
        Assert.Throws<RmlException>(() => ui.RegisterXmlNodeHandler(name, new()));
    }

    [Fact]
    public void RefusesDuplicateRegistrationRegardlessOfAsciiCase()
    {
        using var ui = RmlUi.Create();
        ui.RegisterXmlNodeHandler("Flight-Slot", new());
        Assert.Throws<RmlException>(() => ui.RegisterXmlNodeHandler("flight-slot", new()));
    }
}
