using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ParsedDocumentHeaderTests
{
    [Fact]
    public void StandaloneHeadersAccumulateNativeResourcesWithoutLoadingADocument()
    {
        var system = new HeaderResolver();
        var opened = new List<string>();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(system).WithFileInterface(path =>
        {
            opened.Add(path);
            return null;
        }).Build();

        var handlerCalls = 0;
        ui.RegisterXmlNodeHandler("header-body-probe", new(OnStart: _ =>
        {
            handlerCalls++;
            return RmlXmlNodeCreation.UseParent;
        }));

        using var context = ui.CreateContext("header-inspect", 200, 150);
        RmlXmlDocumentHeaderSnapshot? captured;
        using (var stream = RmlMemoryStream.FromReadOnly("""
            <rml>
              <head>
                <title>First title</title>
                <link type="text/template" href="common.rml"/>
                <link type="text/rcss" href="skin.rcss"/>
                <style>#panel { height: 27px; }</style>
              </head>
              <head>
                <title>Final title</title>
                <script src="logic.lua"/>
                <script>return 1 < 2</script>
              </head>
              <body><header-body-probe/></body>
            </rml>
            """u8, "views/inspect.rml"))
        {
            captured = ui.ParseDocumentHeader(stream);
            Assert.True(stream.CanRead);
        }

        Assert.Empty(opened);
        Assert.Equal(0, context.DocumentCount);
        Assert.Equal(0, handlerCalls);
        var head = Assert.IsType<RmlXmlDocumentHeaderSnapshot>(captured);
        Assert.Equal("views/inspect.rml", head.SourceUrl);
        Assert.Equal("Translated title", head.Title);
        Assert.Equal("common.rml", Assert.Single(head.TemplateResources));
        Assert.Collection(head.StyleSheets,
            linked => Assert.Equal(new RmlXmlHeaderResource("bundle/skin.rcss", null, 0), linked),
            inline => Assert.Equal(new RmlXmlHeaderResource("views/inspect.rml", "#panel { height: 27px; }", 6), inline));
        Assert.Collection(head.Scripts,
            linked => Assert.Equal(new RmlXmlHeaderResource("views/logic.lua", null, 0), linked),
            inline =>
            {
                Assert.Equal(new RmlXmlHeaderResource("views/inspect.rml", "return 1 < 2", 11), inline);
            });
        Assert.Contains(("views/inspect.rml", "logic.lua"), system.Paths);
    }

    [Fact]
    public void StandaloneHeaderRejectsRegisteredHandlersBeforeDispatch()
    {
        using var ui = RmlUi.Create();
        var handlerCalls = 0;
        ui.RegisterXmlNodeHandler("header-probe", new(OnStart: _ =>
        {
            handlerCalls++;
            return RmlXmlNodeCreation.UseParent;
        }));

        using var rejected = RmlMemoryStream.FromReadOnly("<head><header-probe/></head>"u8);
        var error = Assert.Throws<RmlException>(() => ui.ParseDocumentHeader(rejected));
        Assert.Contains("header-probe", error.Message);
        Assert.Equal(0, handlerCalls);
        Assert.True(rejected.CanRead);

        using var incomplete = RmlMemoryStream.FromReadOnly("<head><title>unclosed</title>"u8);
        Assert.Throws<RmlException>(() => ui.ParseDocumentHeader(incomplete));

        using var noHead = RmlMemoryStream.FromReadOnly("<rml><body><header-probe/></body></rml>"u8);
        Assert.Null(ui.ParseDocumentHeader(noHead));
        Assert.Equal(0, handlerCalls);

        using var valid = RmlMemoryStream.FromReadOnly("<head><title>Preview</title></head>"u8);
        Assert.Equal("Preview", ui.ParseDocumentHeader(valid)?.Title);
    }

    [Fact]
    public void ReplaysParsedHeaderWithItsResolvedLinksAfterTheSourceCloses()
    {
        var system = new HeaderResolver();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(system).WithFileInterface(path =>
        {
            var text = path switch
            {
                "bundle/skin.rcss" => "#panel { width: 43px; }",
                "bundle/common.rml" => "<template name='common'><head><style>#panel { margin-left: 6px; }</style></head><body></body></template>",
                _ => null
            };
            return text is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(text));
        }).Build();

        RmlXmlDocumentHeaderSnapshot? captured = null;
        ui.RegisterXmlNodeHandler("capture-header", new(OnStart: entry =>
        {
            captured = entry.ParserContext?.Header;
            return RmlXmlNodeCreation.UseParent;
        }) { IncludeParserContext = true });

        using var context = ui.CreateContext("header-replay", 200, 150);
        using (context.LoadDocumentFromMemory("""
            <rml><head>
              <title>Flight deck</title>
              <link type="text/template" href="common.rml"/>
              <link type="text/rcss" href="skin.rcss"/>
              <link type="text/rcss" href="unavailable.rcss"/>
              <script src="unavailable.lua"/>
              <style>#panel { height: 27px; }</style>
            </head><body><capture-header/></body></rml>
            """, "views/source.rml"))
        {
            Assert.NotNull(captured);
        }

        ui.ClearStyleSheetCache();
        ui.ClearTemplateCache();
        system.Paths.Clear();
        var header = Assert.IsType<RmlXmlDocumentHeaderSnapshot>(captured);
        Assert.Collection(header.StyleSheets,
            linked => Assert.Equal("bundle/skin.rcss", linked.Path),
            unavailable => Assert.Equal(new RmlXmlHeaderResource("", null, 0), unavailable),
            inline => Assert.True(inline.IsInline));
        Assert.Equal(new RmlXmlHeaderResource("", null, 0), Assert.Single(header.Scripts));
        Assert.Throws<ArgumentException>(() => RmlDocumentResource.External(""));
        Assert.Equal("common.rml", Assert.Single(header.TemplateResources));
        using var target = context.LoadDocumentFromMemory("<rml><body><div id='panel'/></body></rml>", "views/target.rml").Show();

        Assert.Same(target, target.ProcessParsedHeader(header));
        Assert.False(target.IsVisible);
        Assert.Equal("Flight deck", target.Title);
        Assert.Equal("views/source.rml", target.SourceUrl);
        Assert.Contains(("views/source.rml", "common.rml"), system.Paths);
        Assert.DoesNotContain(("views/source.rml", "bundle/skin.rcss"), system.Paths);

        target.Show();
        context.Update();
        var panel = target["panel"];
        Assert.Equal(new RmlNumericValue(43, RmlUnit.Px), panel.GetStyleProperty("width")?.NumericValue);
        Assert.Equal(new RmlNumericValue(27, RmlUnit.Px), panel.GetStyleProperty("height")?.NumericValue);
        Assert.Equal(new RmlNumericValue(6, RmlUnit.Px), panel.GetStyleProperty("margin-left")?.NumericValue);
    }

    private sealed class HeaderResolver : IRmlSystemInterface
    {
        public List<(string Source, string Path)> Paths { get; } = [];

        public (string Text, int Count)? TranslateString(string input) =>
            input == "Final title" ? ("Translated title", 1) : null;

        public string? JoinPath(string documentPath, string path)
        {
            Paths.Add((documentPath, path));
            return path switch
            {
                "skin.rcss" => "bundle/skin.rcss",
                "common.rml" => "bundle/common.rml",
                "unavailable.rcss" or "unavailable.lua" => "",
                "bundle/skin.rcss" => "incorrect/double-resolution.rcss",
                _ => null
            };
        }
    }
}
