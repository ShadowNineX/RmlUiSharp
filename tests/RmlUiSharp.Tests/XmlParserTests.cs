using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class XmlParserTests
{
    [Fact]
    public void ReportsOwnedEventsWithNativeCDataAndInnerMarkupRules()
    {
        using var ui = RmlUi.Create();
        var parser = ui.CreateXmlParser().RegisterCDataTag("script").RegisterInnerXmlAttribute("raw");
        Assert.True(parser.IsCDataTag("SCRIPT"));
        Assert.False(ui.CreateXmlParser().IsCDataTag("script"));

        const string prefix = "ignore this prefix!";
        const string markup = """
            <root label="航空 &amp; maps">
            <Script>if (a < b) takeOff();</Script><container raw><nested value='2'>飛行</nested></container><leaf/>
            </ROOT>
            """;
        using var stream = new ShortReads(Encoding.UTF8.GetBytes(prefix + markup)) { Position = prefix.Length };
        var events = new List<RmlXmlEvent>();
        var result = parser.Parse(stream, events.Add, "views/flight.rml");

        Assert.True(result.IsComplete);
        Assert.Equal(stream.Length, stream.Position);
        Assert.True(stream.CanRead);
        Assert.True(stream.ReadCount > 1);
        var opens = events.OfType<RmlXmlElementStart>().ToArray();
        Assert.All(opens, node => Assert.Null(node.ParserContext));
        Assert.Equal(new[] { "root", "Script", "container", "leaf" }, opens.Select(node => node.Name));
        Assert.Equal(new[] { "Script", "container", "leaf", "ROOT" }, events.OfType<RmlXmlElementEnd>().Select(node => node.Name));
        Assert.Equal("航空 & maps", Assert.Single(opens[0].Attributes).Value);
        Assert.Equal(new RmlXmlLocation("views/flight.rml", 2, 2), opens[1].Location);
        Assert.All(events, node => Assert.Equal("views/flight.rml", node.Location.SourceUrl));

        var data = events.OfType<RmlXmlData>().ToArray();
        Assert.Equal("if (a < b) takeOff();", Assert.Single(data, node => node.Kind == RmlXmlDataKind.CData).Text);
        Assert.Equal("<nested value='2'>飛行</nested>", Assert.Single(data, node => node.Kind == RmlXmlDataKind.InnerXml).Text);
    }

    [Fact]
    public void ReportsMismatchedAndIncompleteTagsAlongsideNativeDiagnostics()
    {
        var logger = new RecordingLogger();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        var parser = ui.CreateXmlParser();
        using var mismatched = new MemoryStream("<root>\n<leaf></root>"u8.ToArray());
        var events = new List<RmlXmlEvent>();
        var first = parser.Parse(mismatched, events.Add, "views/broken.rml");

        Assert.False(first.IsComplete);
        Assert.Equal(new RmlXmlLocation("views/broken.rml", 2, 2), first.Diagnostic!.Location);
        Assert.Equal("root", Assert.IsType<RmlXmlElementEnd>(events[^1]).Name);
        Assert.Contains(logger.Warnings, warning => warning.Contains("XML parse error", StringComparison.Ordinal) &&
            warning.Contains("views/broken.rml", StringComparison.Ordinal));

        using var incomplete = new MemoryStream("<root>"u8.ToArray());
        Assert.False(parser.Parse(incomplete, _ => { }).IsComplete);
        using var empty = new MemoryStream();
        Assert.False(parser.Parse(empty, _ => { }).IsComplete);
    }

    [Fact]
    public void VisitorExceptionStopsFurtherEventsAndParserCanBeReused()
    {
        using var ui = RmlUi.Create();
        var parser = ui.CreateXmlParser();
        using var stream = new MemoryStream("<root><leaf/></root>"u8.ToArray());
        var expected = new InvalidOperationException("Visitor failed.");
        var events = new List<RmlXmlEvent>();

        var actual = Assert.Throws<InvalidOperationException>(() => parser.Parse(stream, node =>
        {
            events.Add(node);
            throw expected;
        }));
        Assert.Same(expected, actual);
        Assert.Equal("root", Assert.IsType<RmlXmlElementStart>(Assert.Single(events)).Name);
        Assert.True(stream.CanRead);

        stream.Position = 0;
        events.Clear();
        Assert.True(parser.Parse(stream, events.Add).IsComplete);
        Assert.Equal(4, events.Count);
    }

    [Fact]
    public void StandaloneParsingDoesNotLoadAssetsOrCreateDocuments()
    {
        var opened = new List<string>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path => { opened.Add(path); return null; }).Build();
        using var context = ui.CreateContext("standalone-xml", 320, 240);
        opened.Clear();
        using var stream = new MemoryStream("<rml><head><link type='text/rcss' href='a.rcss'/><script src='a.lua'/></head><body/></rml>"u8.ToArray());
        var events = new List<RmlXmlEvent>();
        Assert.True(ui.CreateXmlParser().Parse(stream, events.Add, "views/inspect.rml").IsComplete);
        Assert.Equal(new[] { "rml", "head", "link", "script", "body" }, events.OfType<RmlXmlElementStart>().Select(node => node.Name));
        Assert.Empty(opened);
        Assert.Equal(0, context.DocumentCount);
    }

    [Fact]
    public void PersistentCDataTagsAffectDocumentParsingUntilSessionShutdown()
    {
        const string markup = "<rml><body><raw-tag id='slot'>left<strong>middle</strong>right</raw-tag></body></rml>";
        var translator = new CDataTranslator();
        using (var ui = RmlUi.CreateBuilder().WithSystemInterface(translator).Build())
        {
            Assert.Same(ui, ui.RegisterPersistentXmlCDataTag("RAW-TAG"));
            Assert.False(ui.CreateXmlParser().IsCDataTag("raw-tag"));
            using var context = ui.CreateContext("cdata-first", 320, 240);
            using var doc = context.LoadDocumentFromMemory(markup);
            Assert.Equal("captured", doc["slot"].TextContent);
        }

        using var fresh = RmlUi.CreateBuilder().WithSystemInterface(translator).Build();
        using var nextContext = fresh.CreateContext("cdata-next", 320, 240);
        using var nextDoc = nextContext.LoadDocumentFromMemory(markup);
        Assert.Equal("leftmiddleright", nextDoc["slot"].TextContent);
        Assert.NotNull(nextDoc.Query("strong"));
    }

    private sealed class ShortReads(byte[] bytes) : MemoryStream(bytes)
    {
        public int ReadCount { get; private set; }
        public override int Read(Span<byte> buffer)
        {
            ReadCount++;
            return base.Read(buffer[..Math.Min(buffer.Length, 7)]);
        }
    }

    private sealed class RecordingLogger : IRmlSystemInterface
    {
        internal List<string> Warnings { get; } = [];

        public bool? LogMessage(RmlLogType type, string message)
        {
            if (type == RmlLogType.Warning) Warnings.Add(message);
            return true;
        }
    }

    private sealed class CDataTranslator : IRmlSystemInterface
    {
        public (string Text, int Count)? TranslateString(string input) =>
            input == "left<strong>middle</strong>right" ? ("captured", 1) : null;
    }
}
