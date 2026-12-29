using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ParsedDocumentHeaderTests
{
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
