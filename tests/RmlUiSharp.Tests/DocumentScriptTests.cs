namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DocumentScriptTests
{
    [Fact]
    public void ReceivesNativeTemplateAndDocumentScriptsInLoadOrder()
    {
        var scripts = new List<RmlDocumentScript>();
        var opened = new List<string>();
        using var ui = RmlUi.CreateBuilder()
            .WithFileInterface(path =>
            {
                opened.Add(path);
                return path == "views/shared/layout.rml" ? new MemoryStream("""
                    <template name="layout">
                      <head><script src="logic.rmlscript"/></head>
                      <body></body>
                    </template>
                    """u8.ToArray()) : null;
            })
            .WithDocumentScriptLoader(script =>
            {
                scripts.Add(script);
                return true;
            }).Build();
        using var context = ui.CreateContext("scripts", 200, 150);
        using var document = context.LoadDocumentFromMemory("""
            <rml>
              <head>
                <link type="text/template" href="shared/layout.rml"/>
                <script>東京 < 12</script>
                <script src="scripts/run.rmlscript"/>
              </head>
              <body/>
            </rml>
            """, "views/menu.rml");

        Assert.Equal([
            new("scripts", "views/menu.rml", "views/shared/logic.rmlscript", 0, null),
            new("scripts", "views/menu.rml", "views/menu.rml", 4, "東京 < 12"),
            new("scripts", "views/menu.rml", "views/scripts/run.rmlscript", 0, null)
        ], scripts);
        Assert.Equal(["views/shared/layout.rml"], opened);
    }

    [Fact]
    public void ReplaysParsedAndAuthoredHeadersAndReceivesExplicitScriptLoads()
    {
        var scripts = new List<RmlDocumentScript>();
        using var ui = RmlUi.CreateBuilder().WithDocumentScriptLoader(script =>
        {
            scripts.Add(script);
            return false;
        }).Build();
        using var context = ui.CreateContext("scripts", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>", "views/menu.rml");
        using var input = RmlMemoryStream.FromReadOnly("""
            <head>
              <script src="embedded.rmlscript"/>
            </head>
            """u8, "views/parsed/header.rml");
        var parsed = Assert.IsType<RmlXmlDocumentHeaderSnapshot>(ui.ParseDocumentHeader(input));
        Assert.Empty(scripts);

        document.ProcessParsedHeader(parsed);
        document.ProcessHeader(new("views/authored/header.rml", scripts:
            [RmlDocumentResource.Inline("body", "inline.rmlscript", 17), RmlDocumentResource.External("external.rmlscript")]));
        document.LoadInlineScript("", "explicit.rmlscript", 0).LoadExternalScript("relative.rmlscript");

        Assert.Equal([
            new("scripts", "views/parsed/header.rml", "views/parsed/embedded.rmlscript", 0, null),
            new("scripts", "views/authored/header.rml", "inline.rmlscript", 17, "body"),
            new("scripts", "views/authored/header.rml", "views/authored/external.rmlscript", 0, null),
            new("scripts", "views/authored/header.rml", "explicit.rmlscript", 0, ""),
            new("scripts", "views/authored/header.rml", "relative.rmlscript", 0, null)
        ], scripts);
        Assert.True(scripts[3].IsInline);
    }

    [Fact]
    public void ScriptCallbacksCannotReenterAndFailuresDiscardTheIncompleteDocument()
    {
        var failure = new IOException("script loader failed");
        RmlContext? context = null;
        using (var ui = RmlUi.CreateBuilder().WithDocumentScriptLoader(script =>
        {
            Assert.Throws<InvalidOperationException>(() => context!.DocumentCount);
            throw failure;
        }).Build())
        {
            using (context = ui.CreateContext("scripts", 200, 150))
            {
                Assert.Same(failure, Assert.Throws<IOException>(() => context.LoadDocumentFromMemory(
                    "<rml><head><script>fail</script></head><body/></rml>")));
                Assert.Equal(0, context.DocumentCount);
                using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");
                Assert.Same(failure, Assert.Throws<IOException>(() => document.LoadExternalScript("fail.rmlscript")));
                Assert.Equal(1, context.DocumentCount);
            }
        }

        using var next = RmlUi.Create();
        using var nextContext = next.CreateContext("scripts", 200, 150);
        using var nextDocument = nextContext.LoadDocumentFromMemory("<rml><head><script>ignored</script></head><body/></rml>");
        Assert.Equal(1, nextContext.DocumentCount);
    }
}
