using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ResourceUrlTests
{
    [Fact]
    public void RelativeAssetUsesNativePathAndQueryRulesAndOutlivesSession()
    {
        const string input = "ui/screens/../menu.final.rml?theme=dark&search=two+words&theme=light&caf%C3%A9=%E2%98%83&flag";
        RmlUrl? url;
        using (var ui = RmlUi.Create())
            Assert.True(ui.TryParseUrl(input, out url));

        Assert.NotNull(url);
        Assert.Equal(input, url.Original);
        Assert.Equal("file", url.Protocol);
        Assert.Equal("", url.Host);
        Assert.Equal(0, url.Port);
        Assert.Equal("ui/", url.Path);
        Assert.Equal("menu.final", url.FileName);
        Assert.Equal("rml", url.Extension);
        Assert.Equal("ui/menu.final.rml", url.PathedFileName);
        Assert.Equal(4, url.Parameters.Count);
        Assert.Equal("light", url.Parameters["theme"]);
        Assert.Equal("two words", url.Parameters["search"]);
        Assert.Equal("☃", url.Parameters["café"]);
        Assert.Equal("", url.Parameters["flag"]);
        Assert.Equal("caf%C3%A9=%E2%98%83&flag=&search=two%20words&theme=light", url.QueryString);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)url.Parameters).Add("new", "value"));
    }

    [Fact]
    public void AuthorityAndFileUrlComponentsMatchNativeParsing()
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParseUrl("https://sample-user@assets.invalid:8443/views/main.rml", out var absolute));
        Assert.Equal("https", absolute.Protocol);
        Assert.Equal("sample-user", absolute.Login);
        Assert.Equal("", absolute.Password);
        Assert.Equal("assets.invalid", absolute.Host);
        Assert.Equal(8443, absolute.Port);
        Assert.Equal("views/main.rml", absolute.PathedFileName);

        Assert.True(ui.TryParseUrl("file:///views/main.rml", out var file));
        Assert.Equal("file", file.Protocol);
        Assert.Equal("", file.Host);
        Assert.Equal(-1, file.Port);
        Assert.Equal("views/main.rml", file.PathedFileName);

        Assert.True(ui.TryParseUrl("file:///C|/views/screen%40home.rml", out var drivePath));
        Assert.Equal("C|/views/screen%40home.rml", drivePath.PathedFileName);

        Assert.True(ui.TryParseUrl("", out var empty));
        Assert.Equal("", empty.Protocol);
        Assert.Equal("", empty.PathedFileName);
        Assert.Empty(empty.Parameters);
    }

    [Fact]
    public void NormalizedDocumentSourceReconstructsTheNativeAsciiQuery()
    {
        const string input = "views/section/../menu.rml?search%2Dmode=two+words%2bmore%26end";
        const string canonicalQuery = "search-mode=two%20words%2Bmore%26end";
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("normalized-source-query", 100, 100);

        Assert.True(ui.TryParseUrl(input, out var url));
        Assert.Equal(input, url.Original);
        Assert.Equal("two words+more&end", url.Parameters["search-mode"]);
        Assert.Equal(canonicalQuery, url.QueryString);

        using var document = context.LoadDocumentFromMemory("<rml><head><title>Menu</title></head><body/></rml>", input);
        Assert.Equal("views/menu.rml?" + canonicalQuery, document.SourceUrl);
    }

    [Fact]
    public void InvalidInputReturnsFalseWithoutReachingNativeUrlLogging()
    {
        var logger = new RecordingSystem();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(logger).Build();
        logger.Messages.Clear();
        string[] invalid =
        [
            "https:/example.invalid/sample-only",
            "https://sample-user:sample-only@example.invalid:not-a-port/ui.rml",
            "https://example.invalid:2147483648/ui.rml",
            "https://example.invalid:80x/ui.rml",
            "https://example.invalid/ui@screen.rml",
            "ui.rml?flag&&other",
            "ui.rml?\" \"",
            "ui.rml?name=%",
            "ui.rml?name=%GG",
            "ui.rml?name=%FF",
            "ui\0.rml",
            "ui\ud800.rml"
        ];
        foreach (var value in invalid)
        {
            Assert.False(ui.TryParseUrl(value, out var url));
            Assert.Null(url);
        }
        Assert.Empty(logger.Messages);

        Assert.True(ui.TryParseUrl("ui.rml", out var recovered));
        Assert.Equal("ui.rml", recovered.PathedFileName);
    }

    [Theory]
    [InlineData("?flag&&other")]
    [InlineData("?\" \"")]
    [InlineData("?name=%")]
    public void DocumentStylesheetAndXmlSourceQueriesFailBeforeReadingInput(string query)
    {
        const string markup = "<rml><head><title>Recovered</title></head><body/></rml>";
        const string css = "body { width:42px; }";
        var opened = new List<string>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path => { opened.Add(path); return null; }).Build();
        using var context = ui.CreateContext("invalid-source", 300, 240);
        using var documentStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(markup));
        using var sheetStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(css));
        var rml = "views/menu.rml" + query;
        var rcss = "views/theme.rcss" + query;

        Assert.Throws<RmlException>(() => context.LoadDocument(rml));
        Assert.Throws<RmlException>(() => context.LoadDocumentFromMemory(markup, rml));
        Assert.Throws<RmlException>(() => context.LoadDocumentFromMemory("<rml><body/></rml>"u8, rml));
        Assert.Throws<RmlException>(() => context.LoadDocument(documentStream, rml));
        Assert.Throws<RmlException>(() => ui.LoadStyleSheet(rcss));
        Assert.Throws<RmlException>(() => ui.LoadStyleSheetFromMemory(css, rcss));
        Assert.Throws<RmlException>(() => ui.LoadStyleSheetFromMemory("body { width:42px; }"u8, rcss));
        Assert.Throws<RmlException>(() => ui.LoadStyleSheet(sheetStream, rcss));
        var parser = ui.CreateXmlParser();
        Assert.Throws<RmlException>(() => parser.Parse(documentStream, _ => { }, rml));

        Assert.Empty(opened);
        Assert.Equal(0, context.DocumentCount);
        Assert.Equal(0, documentStream.Position);
        Assert.Equal(0, sheetStream.Position);
        using var document = context.LoadDocument(documentStream, @"C:\views\menu.rml?theme=dark");
        Assert.Equal("Recovered", document.Title);
        using var stylesheet = ui.LoadStyleSheet(sheetStream, "views/theme.rcss?version=1");
        Assert.True(stylesheet.UpdateCompiledStyleSheet(context));
        documentStream.Position = 0;
        Assert.True(parser.Parse(documentStream, _ => { }, "views/menu.rml?theme=dark").IsComplete);
    }

    [Theory]
    [InlineData("https://assets.invalid:2147483648/views/menu.rml")]
    [InlineData("https://viewer@assets.invalid:9999999999999999/views/menu.rml")]
    public void StructuredSourcePortsAreCheckedBeforeNativeParsing(string source)
    {
        const string markup = "<rml><head><title>Recovered</title></head><body/></rml>";
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("invalid-port", 300, 240);
        using var documentStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(markup));

        Assert.Throws<RmlException>(() => context.LoadDocumentFromMemory(markup, source));
        Assert.Throws<RmlException>(() => context.LoadDocumentFromMemory("<rml><body/></rml>"u8, source));
        Assert.Throws<RmlException>(() => context.LoadDocument(documentStream, source));
        Assert.Throws<RmlException>(() => ui.LoadStyleSheetFromMemory("body { width:42px; }", source));
        Assert.Equal(0, documentStream.Position);
        Assert.Equal(0, context.DocumentCount);

        const string validSource = "https://viewer@assets.invalid:8443/views/menu.rml";
        using var document = context.LoadDocument(documentStream, validSource);
        Assert.Equal("Recovered", document.Title);
        Assert.Equal(validSource, document.SourceUrl);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferencedStylesheetWithMalformedQueryDoesNotPreventFollowingValidStylesheet(bool useResolver)
    {
        const string markup = """
            <rml><head>
                <link type='text/rcss' href='invalid.rcss?flag&amp;&amp;other'/>
                <link type='text/rcss' href='valid.rcss?version=1'/>
            </head><body><div id='box'>Layout probe</div></body></rml>
            """;
        var opened = new List<string>();
        var system = new RecordingSystem { ResolveResources = useResolver };
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(system).WithFileInterface(path =>
        {
            opened.Add(path);
            return path == "views/valid.rcss" ? new MemoryStream("#box { display:block; width:42px; height:7px; }"u8.ToArray()) : null;
        }).Build();
        using var context = ui.CreateContext("invalid-reference", 300, 240);
        using var document = context.LoadDocumentFromMemory(markup, "views/menu.rml").Show();
        context.Update();

        Assert.Contains(system.Messages, message => message.Contains("malformed resource path or URL", StringComparison.Ordinal));
        Assert.DoesNotContain(opened, path => path.Length == 0 || path.Contains("invalid.rcss", StringComparison.Ordinal));
        Assert.Contains("views/valid.rcss", opened);
        Assert.Equal(42, document["box"].Bounds.Width);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectedImagePathDoesNotReachRendererAndOtherTexturesStillLoad(bool useResolver)
    {
        const string markup = """
            <rml><head><title>Texture probe</title></head><body>
                <img src='missing.png?flag&amp;&amp;other'/>
                <img src='available.png?version=1'/>
                <img src='?direct'/>
            </body></rml>
            """;
        var renderer = new RecordingRenderer();
        var system = new RecordingSystem { ResolveResources = useResolver };
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(system).WithRenderer(renderer).Build();
        using var context = ui.CreateContext("invalid-texture", 300, 240);
        using var document = context.LoadDocumentFromMemory(markup, "views/menu.rml").Show();
        context.Update();
        context.Render();

        Assert.Contains(system.Messages, message => message.Contains("malformed resource path or URL", StringComparison.Ordinal));
        Assert.Equal(["views/available.png", "?direct"], renderer.Loaded);
        Assert.Contains((nuint)1, renderer.Drawn);
        Assert.Contains((nuint)2, renderer.Drawn);
    }

    [Fact]
    public void QueryComponentRoundTripsUtf8AndRejectsMalformedEscapes()
    {
        const string original = "café ☃+/-._~";
        var encoded = RmlUrl.EncodeQueryComponent(original);
        Assert.Equal("caf%C3%A9%20%E2%98%83%2B%2F-._~", encoded);
        Assert.True(RmlUrl.TryDecodeQueryComponent(encoded, out var decoded));
        Assert.Equal(original, decoded);
        Assert.True(RmlUrl.TryDecodeQueryComponent("a+b%2bc", out var form));
        Assert.Equal("a b+c", form);
        Assert.True(RmlUrl.TryDecodeQueryComponent("", out var empty));
        Assert.Equal("", empty);
        Assert.False(RmlUrl.TryDecodeQueryComponent("%C3", out var invalidUtf8));
        Assert.Null(invalidUtf8);
        Assert.False(RmlUrl.TryDecodeQueryComponent("%0", out _));
        Assert.False(RmlUrl.TryDecodeQueryComponent("%zz", out _));
        Assert.False(RmlUrl.TryDecodeQueryComponent("\ud800", out _));
    }

    private sealed class RecordingSystem : IRmlSystemInterface
    {
        internal List<string> Messages { get; } = [];
        internal bool ResolveResources { get; init; }

        public string? JoinPath(string documentPath, string path)
        {
            if (!ResolveResources) return null;
            if (path.StartsWith("invalid.rcss", StringComparison.Ordinal)) return "views/invalid.rcss?flag&&other";
            if (path.StartsWith("missing.png", StringComparison.Ordinal)) return "https://assets.invalid:2147483648/missing.png";
            return null;
        }

        public bool? LogMessage(RmlLogType type, string message)
        {
            Messages.Add(message);
            return true;
        }
    }

    private sealed class RecordingRenderer : IRmlRenderer
    {
        internal List<string> Loaded { get; } = [];
        internal HashSet<nuint> Drawn { get; } = [];

        public RmlTexture LoadTexture(string source)
        {
            ArgumentException.ThrowIfNullOrEmpty(source);
            Loaded.Add(source);
            return new((nuint)Loaded.Count, 8, 8);
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
            Drawn.Add(texture);
    }
}
