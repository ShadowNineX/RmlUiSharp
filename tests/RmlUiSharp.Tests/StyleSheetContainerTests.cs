using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StyleSheetContainerTests
{
    private const string Document = "<rml><body><div id='box'/></body></rml>";
    private const string BaseSheet = "#box { display:block; width:20px; height:10px; }";

    [Fact]
    public void ClearingADocumentStylesheetInvalidatesItsDescendantsAndKeepsOwnedCopiesReusable()
    {
        const string styledDocument = """
            <rml>
              <head><style>
                @keyframes fade { from { opacity: 0; } to { opacity: 1; } }
                @media (min-width: 100px) {
                    #parent { color: red; }
                    #parent #child { width: 42px; opacity: 0.3; }
                }
              </style></head>
              <body style="color: blue;">
                <div id="parent" style="display: block;"><div id="child" style="display: block; height: 8px;"/></div>
              </body>
            </rml>
            """;
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("clear-stylesheet", 200, 100);
        using var document = context.LoadDocumentFromMemory(styledDocument).Show();
        using var other = context.LoadDocumentFromMemory(styledDocument).Show();
        context.Update();

        var child = document["child"];
        var otherChild = other["child"];
        var liveView = Assert.IsType<RmlStyleSheet>(document.GetStyleSheet());
        Assert.NotNull(liveView.GetKeyframes("fade"));
        using var previous = Assert.IsType<RmlStyleSheetContainer>(document.GetStyleSheetContainer());
        Assert.Equal(42f, child.Bounds.Width);
        Assert.Equal(0.3f, child.GetComputedStyle().Opacity);
        Assert.Equal(new RmlColor(255, 0, 0), child.GetComputedStyle().Color);

        Assert.Throws<ArgumentNullException>(() => document.SetStyleSheetContainer(null!));
        Assert.Same(document, document.ClearStyleSheetContainer());
        Assert.Same(document, document.ClearStyleSheetContainer());
        Assert.Null(document.GetStyleSheetContainer());
        Assert.Null(document.GetStyleSheet());
        Assert.Null(child.GetStyleSheet());
        Assert.Throws<RmlException>(() => liveView.GetKeyframes("fade"));
        context.Update();

        Assert.NotEqual(42f, child.Bounds.Width);
        Assert.Equal(8f, child.Bounds.Height);
        Assert.Equal(1f, child.GetComputedStyle().Opacity);
        Assert.Equal(new RmlColor(0, 0, 255), child.GetComputedStyle().Color);
        Assert.Equal(42f, otherChild.Bounds.Width);
        Assert.Equal(0.3f, otherChild.GetComputedStyle().Opacity);
        Assert.Equal(new RmlColor(255, 0, 0), otherChild.GetComputedStyle().Color);

        Assert.True(previous.UpdateCompiledStyleSheet(context));
        Assert.Same(document, document.SetStyleSheetContainer(previous));
        previous.Dispose();
        context.Update();
        Assert.Equal(42f, child.Bounds.Width);
        Assert.Equal(0.3f, child.GetComputedStyle().Opacity);
        Assert.Equal(new RmlColor(255, 0, 0), child.GetComputedStyle().Color);
        Assert.NotNull(liveView.GetKeyframes("fade"));
    }

    [Fact]
    public void CombineAndMergePreserveCascadeAndDocumentOwnsAnIndependentCopy()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-cascade", 200, 100);
        using var document = context.LoadDocumentFromMemory(Document).Show();
        Assert.Null(document.GetStyleSheetContainer());
        using var baseSheet = ui.LoadStyleSheetFromMemory(BaseSheet);
        using var overrideSheet = ui.LoadStyleSheetFromMemory("/* 航空 */\n#box { width:45px; }");
        Assert.Null(baseSheet.GetCompiledStyleSheet());
        using var combined = baseSheet.Combine(overrideSheet);
        Assert.NotSame(baseSheet, combined);
        Assert.Same(document, document.SetStyleSheetContainer(combined));
        context.Update();
        Assert.Equal(45, document["box"].Bounds.Width);
        Assert.Equal(10, document["box"].Bounds.Height);
        var source = document["box"].GetLocalStyleProperty("width")!.Source;
        Assert.NotNull(source);
        Assert.Empty(source.Path);
        Assert.Equal(2, source.LineNumber);
        Assert.NotNull(document.GetStyleSheet());
        Assert.NotNull(document["box"].GetStyleSheet());
        Assert.Null(document.GetStyleSheet()!.GetKeyframes("missing"));

        combined.Dispose();
        using var copy = document.GetStyleSheetContainer();
        Assert.NotNull(copy);
        Assert.True(copy.UpdateCompiledStyleSheet(context));
        Assert.NotNull(copy.GetCompiledStyleSheet());
        Assert.Null(copy.GetCompiledStyleSheet()!.GetKeyframes("missing"));
        Assert.Same(baseSheet, baseSheet.Merge(overrideSheet));
        using var second = context.LoadDocumentFromMemory(Document).Show();
        second.SetStyleSheetContainer(baseSheet);
        baseSheet.Dispose();
        context.Update();
        Assert.Equal(45, second["box"].Bounds.Width);
        Assert.Equal(45, document["box"].Bounds.Width);
    }

    [Fact]
    public void ComposedStylesheetsPreserveThemeAndDensityRulesAcrossDocumentContexts()
    {
        using var ui = RmlUi.Create();
        using var standard = ui.CreateContext("standard-density", 200, 100).SetTheme("night");
        using var highDensity = ui.CreateContext("high-density", 200, 100).SetTheme("night").SetScale(2);
        using var baseSheet = ui.LoadStyleSheetFromMemory(BaseSheet, "ui/base.rcss");
        using var theme = ui.LoadStyleSheetFromMemory("""
            @media (theme: night) { #box { width:50px; } }
            """, "ui/theme.rcss");
        using var density = ui.LoadStyleSheetFromMemory("""
            @media (theme: night) and (min-resolution: 2x) { #box { width:70px; } }
            """, "ui/density.rcss");
        using var combined = baseSheet.Combine(theme);
        Assert.Same(combined, combined.Merge(density));
        baseSheet.Dispose();
        theme.Dispose();
        density.Dispose();

        using var first = standard.LoadDocumentFromMemory(Document).Show().SetStyleSheetContainer(combined);
        using var second = highDensity.LoadDocumentFromMemory(Document).Show().SetStyleSheetContainer(combined);
        standard.Update();
        highDensity.Update();
        var standardBox = first["box"];
        var highDensityBox = second["box"];

        AssertWidthFrom(standardBox, 50, "ui/theme.rcss");
        AssertWidthFrom(highDensityBox, 70, "ui/density.rcss");
        Assert.Equal(10, standardBox.Bounds.Height);
        Assert.Equal(10, highDensityBox.Bounds.Height);

        highDensity.SetTheme("night", false).Update();
        AssertWidthFrom(highDensityBox, 20, "ui/base.rcss");
        AssertWidthFrom(standardBox, 50, "ui/theme.rcss");

        standard.SetScale(2).Update();
        AssertWidthFrom(standardBox, 70, "ui/density.rcss");
        AssertWidthFrom(highDensityBox, 20, "ui/base.rcss");

        static void AssertWidthFrom(RmlElement element, float width, string source)
        {
            Assert.Equal(width, element.Bounds.Width);
            Assert.Equal(source, element.GetLocalStyleProperty(RmlPropertyId.Width)?.Source?.Path);
        }
    }

    [Fact]
    public void MediaRulesAreCompiledSeparatelyForEachDocumentContext()
    {
        using var ui = RmlUi.Create();
        using var small = ui.CreateContext("sheet-small", 100, 100);
        using var large = ui.CreateContext("sheet-large", 300, 100);
        using var sheet = ui.LoadStyleSheetFromMemory("""
            #box { display:block; width:20px; height:10px; }
            @media (min-width: 200px) { #box { width:60px; } }
            """);
        using var first = small.LoadDocumentFromMemory(Document).Show();
        using var second = large.LoadDocumentFromMemory(Document).Show();
        first.SetStyleSheetContainer(sheet);
        second.SetStyleSheetContainer(sheet);
        small.Update();
        large.Update();
        Assert.Equal(20, first["box"].Bounds.Width);
        Assert.Equal(60, second["box"].Bounds.Width);
        small.Resize(250, 100).Update();
        Assert.Equal(60, first["box"].Bounds.Width);
        large.Resize(100, 100).Update();
        Assert.Equal(20, second["box"].Bounds.Width);
        Assert.Equal(60, first["box"].Bounds.Width);

        using var fresh = ui.LoadStyleSheetFromMemory("@media (min-width: 200px) { #box { width:60px; } }");
        Assert.Null(fresh.GetCompiledStyleSheet());
        Assert.True(fresh.UpdateCompiledStyleSheet(small));
        Assert.NotNull(fresh.GetCompiledStyleSheet());
        Assert.False(fresh.UpdateCompiledStyleSheet(small));
        Assert.True(fresh.UpdateCompiledStyleSheet(large));
    }

    [Fact]
    public void MediaQueriesSnapshotEachDocumentsLastCompilationAndSurviveDisposal()
    {
        using var ui = RmlUi.Create();
        using var small = ui.CreateContext("media-read-small", 120, 100).SetTheme("night");
        using var wide = ui.CreateContext("media-read-wide", 320, 100).SetTheme("night");
        using var baseSheet = ui.LoadStyleSheetFromMemory(BaseSheet);
        using var theme = ui.LoadStyleSheetFromMemory("""
            @media (min-width: 200px) and (theme: night) { #box { width:52px; } }
            """);
        using var compact = ui.LoadStyleSheetFromMemory("""
            @media not (min-width: 140px) { #box { width:31px; } }
            """);
        using var combined = baseSheet.Combine(theme).Merge(compact);

        var unevaluated = combined.GetMediaQueries();
        Assert.False(unevaluated.IsCompiled);
        Assert.Equal(2, unevaluated.Queries.Count);
        Assert.All(unevaluated.Queries, query => Assert.Null(query.IsActive));
        Assert.False(unevaluated.Queries[0].IsNegated);
        Assert.Equal(new RmlNumericValue(200, RmlUnit.Px), unevaluated.Queries[0].Features["min-width"].NumericValue);
        Assert.Equal("night", unevaluated.Queries[0].Features["theme"].Value);
        Assert.True(unevaluated.Queries[1].IsNegated);

        using var first = small.LoadDocumentFromMemory(Document).SetStyleSheetContainer(combined).Show();
        using var second = wide.LoadDocumentFromMemory(Document).SetStyleSheetContainer(combined).Show();
        small.Update();
        wide.Update();
        var firstMatch = first.GetMediaQueries();
        var secondMatch = second.GetMediaQueries();
        Assert.True(firstMatch.IsCompiled);
        Assert.True(secondMatch.IsCompiled);
        Assert.Equal(new bool?[] { false, true }, firstMatch.Queries.Select(query => query.IsActive));
        Assert.Equal(new bool?[] { true, false }, secondMatch.Queries.Select(query => query.IsActive));
        Assert.Equal(31, first["box"].Bounds.Width);
        Assert.Equal(52, second["box"].Bounds.Width);

        using var documentCopy = Assert.IsType<RmlStyleSheetContainer>(second.GetStyleSheetContainer());
        Assert.False(documentCopy.GetMediaQueries().IsCompiled);
        Assert.True(documentCopy.UpdateCompiledStyleSheet(wide));
        Assert.Equal(new bool?[] { true, false }, documentCopy.GetMediaQueries().Queries.Select(query => query.IsActive));
        small.Resize(240, 100).SetTheme("night", false);
        Assert.Equal(new bool?[] { false, false }, first.GetMediaQueries().Queries.Select(query => query.IsActive));
        small.Update();
        Assert.Equal(new bool?[] { false, false }, first.GetMediaQueries().Queries.Select(query => query.IsActive));
        Assert.Equal(20, first["box"].Bounds.Width);

        baseSheet.UpdateCompiledStyleSheet(small);
        var withoutQueries = baseSheet.GetMediaQueries();
        Assert.True(withoutQueries.IsCompiled);
        Assert.Empty(withoutQueries.Queries);
        first.Dispose();
        combined.Dispose();
        Assert.Equal(new bool?[] { false, true }, firstMatch.Queries.Select(query => query.IsActive));
        Assert.Throws<ObjectDisposedException>(() => first.GetMediaQueries());
    }

    [Fact]
    public void MediaQueriesReportOnlyFeaturesEvaluatedByTheNativeCompiler()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("media-custom-feature", 200, 100);
        using var sheet = ui.LoadStyleSheetFromMemory("""
            @media (--custom: night) { #box { height: 15px; } }
            @media (min-width: 150px) and (--custom: night) { #box { width: 52px; } }
            """);

        var unevaluated = Assert.Single(sheet.GetMediaQueries().Queries);
        Assert.Null(unevaluated.IsActive);
        var feature = Assert.Single(unevaluated.Features);
        Assert.Equal("min-width", feature.Key);
        Assert.Equal(new RmlNumericValue(150, RmlUnit.Px), feature.Value.NumericValue);

        Assert.True(sheet.UpdateCompiledStyleSheet(context));
        Assert.True(Assert.Single(sheet.GetMediaQueries().Queries).IsActive);
        context.Resize(100, 100);
        Assert.True(sheet.UpdateCompiledStyleSheet(context));
        Assert.False(Assert.Single(sheet.GetMediaQueries().Queries).IsActive);
    }

    [Fact]
    public void MediaBlockStylesheetsExposeIndividualRulesBeforeCompilationAndSurviveReload()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("media-block-source", 120, 100);
        using var document = context.LoadDocumentFromMemory(Document).Show();
        using var sheet = ui.LoadStyleSheetFromMemory("""
            #box { height: 10px; }
            @media (min-width: 200px) {
                #box { width: 52px; }
                @keyframes reveal { from { opacity: 0.25; } to { opacity: 0.75; } }
                @decorator shine : horizontal-gradient { start-color: #ff0000; stop-color: #0000ff; }
                @spritesheet icons { src: /assets/icons.tga; pilot: 16px 32px 24px 12px; }
            }
            @media not (min-width: 140px) { #box { width: 31px; } }
            """, "ui/blocks.rcss");

        var parsed = sheet.GetMediaBlocks();
        Assert.False(parsed.IsCompiled);
        Assert.All(parsed.Blocks, block => Assert.Null(block.IsActive));
        Assert.Equal(2, sheet.GetMediaQueries().Queries.Count);
        var baseBlock = parsed.Blocks[0];
        Assert.Empty(baseBlock.Features);
        var wideBlock = Assert.Single(parsed.Blocks, block => block.Features.Count > 0 && !block.IsNegated);
        var compactBlock = Assert.Single(parsed.Blocks, block => block.IsNegated);
        Assert.True(baseBlock.Index < wideBlock.Index && wideBlock.Index < compactBlock.Index);

        using var basic = sheet.OpenMediaBlockStyleSheet(baseBlock.Index);
        using var wide = sheet.OpenMediaBlockStyleSheet(wideBlock.Index);
        using var compact = sheet.OpenMediaBlockStyleSheet(compactBlock.Index);
        var element = document["box"];
        var height = Assert.Single(basic.GetElementProperties(element));
        Assert.Equal("height", height.Name);
        Assert.Equal(new RmlNumericValue(10, RmlUnit.Px), height.NumericValue);
        var width = Assert.Single(wide.GetElementProperties(element));
        Assert.Equal("width", width.Name);
        Assert.Equal(new RmlNumericValue(52, RmlUnit.Px), width.NumericValue);
        Assert.Equal(new RmlNumericValue(31, RmlUnit.Px), Assert.Single(compact.GetElementProperties(element)).NumericValue);
        Assert.NotNull(wide.GetKeyframes("reveal"));
        Assert.Null(compact.GetKeyframes("reveal"));
        Assert.Null(compact.GetNamedDecorator("shine"));
        Assert.Null(compact.GetSprite("pilot"));
        Assert.Null(sheet.GetCompiledStyleSheet());

        Assert.True(sheet.UpdateCompiledStyleSheet(context));
        Assert.False(sheet.GetMediaBlocks().Blocks[wideBlock.Index].IsActive);
        context.Resize(320, 100);
        Assert.True(sheet.UpdateCompiledStyleSheet(context));
        Assert.True(sheet.GetMediaBlocks().Blocks[wideBlock.Index].IsActive);
        using (sheet.ReloadFromMemory("#box { width: 66px; }"))
            Assert.Empty(sheet.GetMediaQueries().Queries);
        sheet.Dispose();

        Assert.NotNull(wide.GetKeyframes("reveal"));
        Assert.Equal("horizontal-gradient", wide.GetNamedDecorator("shine")!.Type);
        Assert.Equal("ui/blocks.rcss", wide.GetSprite("pilot")!.DefinitionSource);
        Assert.Equal(new RmlBounds(16, 32, 24, 12), wide.GetSprite("pilot")!.Rectangle);
        Assert.Equal(new RmlNumericValue(52, RmlUnit.Px), Assert.Single(wide.GetElementProperties(element)).NumericValue);
        wide.Dispose();
        Assert.Throws<ObjectDisposedException>(() => wide.GetKeyframes("reveal"));
    }

    [Fact]
    public void DocumentMediaBlockStylesheetSurvivesDocumentDisposal()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("media-block-document", 120, 100);
        using var document = context.LoadDocumentFromMemory(Document).Show();
        var empty = document.GetMediaBlocks();
        Assert.False(empty.IsCompiled);
        Assert.Empty(empty.Blocks);
        Assert.Throws<ArgumentOutOfRangeException>(() => document.OpenMediaBlockStyleSheet(0));
        using var sheet = ui.LoadStyleSheetFromMemory("""
            @media (min-width: 200px) {
                @keyframes reveal { from { opacity: 0.25; } to { opacity: 0.75; } }
            }
            """);
        document.SetStyleSheetContainer(sheet);
        context.Update();

        var blocks = document.GetMediaBlocks();
        Assert.True(blocks.IsCompiled);
        var wide = Assert.Single(blocks.Blocks, block => block.Features.ContainsKey("min-width"));
        Assert.False(wide.IsActive);
        Assert.Throws<ArgumentOutOfRangeException>(() => document.OpenMediaBlockStyleSheet(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.OpenMediaBlockStyleSheet(blocks.Blocks.Count));
        context.Resize(320, 100).Update();
        Assert.True(document.GetMediaBlocks().Blocks[wide.Index].IsActive);
        using var first = document.OpenMediaBlockStyleSheet(wide.Index);
        using var retained = document.OpenMediaBlockStyleSheet(wide.Index);
        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => first.GetKeyframes("reveal"));
        Assert.NotNull(retained.GetKeyframes("reveal"));
        Assert.NotNull(document.GetStyleSheet()!.GetKeyframes("reveal"));
        document.ClearStyleSheetContainer();
        document.Dispose();
        sheet.Dispose();

        Assert.NotNull(retained.GetKeyframes("reveal"));
    }

    [Theory]
    [InlineData(int.MaxValue - 1)]
    [InlineData(int.MaxValue)]
    public void SourceLinesStayAtTheNativeLimitAcrossMemoryAndStreamLoads(int beginLineNumber)
    {
        const string sourceUrl = "assets/line-limit.rcss";
        // Cross the parser's 4092-byte buffer inside a comment, then continue with a valid rule.
        var rules = BaseSheet + "\r\n/*" + new string('x', 4100)
            + "\n*/\n#second { display:block; width:45px; height:10px; }\r\n}";
        var diagnostics = new StyleDiagnostics();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(diagnostics).Build();
        using var context = ui.CreateContext("sheet-line-limit", 100, 100);
        using var document = context.LoadDocumentFromMemory(
            "<rml><body><div id='box'/><div id='second'/></body></rml>").Show();
        var bytes = Encoding.UTF8.GetBytes(rules);
        using var stream = RmlMemoryStream.FromReadOnly(bytes, sourceUrl);
        using var text = ui.LoadStyleSheetFromMemory(rules, sourceUrl, beginLineNumber);
        using var span = ui.LoadStyleSheetFromMemory(bytes.AsSpan(), sourceUrl, beginLineNumber);
        using var streamed = ui.LoadStyleSheet(stream, beginLineNumber: beginLineNumber);

        Assert.True(stream.CanRead);
        foreach (var sheet in new[] { text, span, streamed })
        {
            document.SetStyleSheetContainer(sheet);
            context.Update();
            Assert.Equal(20, document["box"].Bounds.Width);
            Assert.Equal(45, document["second"].Bounds.Width);
            Assert.Equal(beginLineNumber, document["box"].GetLocalStyleProperty("width")!.Source!.LineNumber);
            var source = document["second"].GetLocalStyleProperty("width")!.Source!;
            Assert.EndsWith(sourceUrl, source.Path);
            Assert.Equal(int.MaxValue, source.LineNumber);
        }

        Assert.Equal(3, diagnostics.Messages.Count(message =>
            message.Contains("Invalid character '}'", StringComparison.Ordinal)
            && message.Contains("assets/line-limit.rcss:2147483647.", StringComparison.Ordinal)));
    }

    [Fact]
    public void MemoryAndStreamsPreserveSourceMetadataAndBorrowStreams()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-sources", 100, 100);
        var bytes = Encoding.UTF8.GetBytes(BaseSheet);
        using var stream = new ShortReads(Encoding.UTF8.GetBytes("skip" + BaseSheet)) { Position = 4 };
        using var text = ui.LoadStyleSheetFromMemory(BaseSheet, "text.rcss", 17);
        using var span = ui.LoadStyleSheetFromMemory(bytes.AsSpan(), "span.rcss", 17);
        using var memory = ui.LoadStyleSheetFromMemory(bytes.AsMemory(), "memory.rcss", 17);
        using var streamed = ui.LoadStyleSheet(stream, "stream.rcss", 17);
        using var rmlStream = RmlMemoryStream.FromReadOnly(bytes, "assets/theme.rcss");
        using var labeled = ui.LoadStyleSheet(rmlStream, beginLineNumber: 17);
        rmlStream.Position = 0;
        using var overridden = ui.LoadStyleSheet(rmlStream, "override/theme.rcss", 17);
        Array.Clear(bytes);
        Assert.True(stream.CanRead);
        Assert.True(stream.Reads > 1);
        Assert.True(rmlStream.CanRead);
        Assert.Equal("assets/theme.rcss", rmlStream.SourceUrl);
        foreach (var (sheet, path) in new[]
        {
            (text, "text.rcss"), (span, "span.rcss"), (memory, "memory.rcss"), (streamed, "stream.rcss"),
            (labeled, "assets/theme.rcss"), (overridden, "override/theme.rcss")
        })
        {
            using var document = context.LoadDocumentFromMemory(Document).Show();
            document.SetStyleSheetContainer(sheet);
            context.Update();
            Assert.Equal(20, document["box"].Bounds.Width);
            var source = document["box"].GetLocalStyleProperty("width")!.Source;
            Assert.NotNull(source);
            Assert.EndsWith(path, source.Path);
            Assert.Equal(17, source.LineNumber);
        }
    }

    [Fact]
    public void ReloadReplacesRulesAndLiveViewsFollowTheNewCompilation()
    {
        const string oldKeyframes = "@keyframes before { from { opacity:0; } to { opacity:1; } }";
        const string newRules = "#box { display:block; width:45px; height:10px; } "
            + "@keyframes after { from { opacity:0; } to { opacity:1; } }";
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-reload", 100, 100);
        using var originalDocument = context.LoadDocumentFromMemory(Document).Show();
        using var updatedDocument = context.LoadDocumentFromMemory(Document).Show();
        using var container = ui.LoadStyleSheetFromMemory(BaseSheet + oldKeyframes);
        originalDocument.SetStyleSheetContainer(container);
        Assert.True(container.UpdateCompiledStyleSheet(context));
        var view = Assert.IsType<RmlStyleSheet>(container.GetCompiledStyleSheet());
        var snapshot = Assert.IsType<RmlKeyframes>(view.GetKeyframes("before"));

        var bytes = Encoding.UTF8.GetBytes("skip" + newRules);
        using var stream = RmlMemoryStream.FromReadOnly(bytes, "assets/reloaded.rcss");
        stream.Position = 4;
        using var previous = container.Reload(stream, beginLineNumber: 17);
        Assert.True(stream.CanRead);
        Assert.NotNull(previous.GetCompiledStyleSheet()?.GetKeyframes("before"));
        Assert.Null(container.GetCompiledStyleSheet());
        Assert.Throws<RmlException>(() => view.GetKeyframes("before"));
        Assert.True(container.UpdateCompiledStyleSheet(context));
        Assert.Null(view.GetKeyframes("before"));
        Assert.NotNull(view.GetKeyframes("after"));
        Assert.Equal(2, snapshot.Blocks.Count);

        updatedDocument.SetStyleSheetContainer(container);
        context.Update();
        Assert.Equal(20, originalDocument["box"].Bounds.Width);
        Assert.Equal(45, updatedDocument["box"].Bounds.Width);
        var source = updatedDocument["box"].GetLocalStyleProperty("width")!.Source;
        Assert.NotNull(source);
        Assert.EndsWith("assets/reloaded.rcss", source.Path);
        Assert.Equal(17, source.LineNumber);
    }

    [Fact]
    public void FailedReloadPreservesCompilationAndRules()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-reload-failure", 100, 100);
        using var document = context.LoadDocumentFromMemory(Document).Show();
        using var container = ui.LoadStyleSheetFromMemory(BaseSheet);
        Assert.True(container.UpdateCompiledStyleSheet(context));
        var view = Assert.IsType<RmlStyleSheet>(container.GetCompiledStyleSheet());

        using var failing = new FailingStream();
        Assert.Same(failing.Error, Assert.Throws<IOException>(() => container.Reload(failing)));
        Assert.True(failing.CanRead);
        Assert.Throws<RmlException>(() => container.ReloadFromMemory(ReadOnlyMemory<byte>.Empty));
        Assert.False(container.UpdateCompiledStyleSheet(context));
        Assert.Contains(view.GetElementProperties(document["box"]),
            property => property.Name == "width" && property.NumericValue.Number == 20);

        using var previous = container.ReloadFromMemory("#box { width:45px; }");
        Assert.NotNull(previous.GetCompiledStyleSheet());
        previous.Dispose();
        Assert.Throws<ObjectDisposedException>(() => previous.ReloadFromMemory(BaseSheet));
    }

    [Fact]
    public void ClearingStyleSheetCacheRefreshesLinkedVirtualRulesAndKeepsLiveSheets()
    {
        const string source = "views/styles/skin.rcss";
        const string linked = """
            <rml><head><link type="text/rcss" href="styles/skin.rcss"/></head>
            <body><div id="box"/></body></rml>
            """;
        string rules = BaseSheet;
        var streams = new List<MemoryStream>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            if (path != source) return null;
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(rules));
            streams.Add(stream);
            return stream;
        }).Build();
        using var context = ui.CreateContext("sheet-cache", 100, 100);
        using var original = context.LoadDocumentFromMemory(linked, "views/original.rml").Show();
        Assert.Single(streams);

        rules = "#box { display:block; width:44px; height:10px; }";
        using var direct = ui.LoadStyleSheet(source);
        using var standalone = context.LoadDocumentFromMemory(Document).Show();
        standalone.SetStyleSheetContainer(direct);
        using var cached = context.LoadDocumentFromMemory(linked, "views/cached.rml").Show();
        context.Update();

        Assert.Equal(2, streams.Count);
        Assert.Equal(20, original["box"].Bounds.Width);
        Assert.Equal(20, cached["box"].Bounds.Width);
        Assert.Equal(44, standalone["box"].Bounds.Width);

        Assert.Same(ui, ui.ClearStyleSheetCache());
        Assert.Equal(2, streams.Count);
        using var refreshed = context.LoadDocumentFromMemory(linked, "views/refreshed.rml").Show();
        context.Update();

        Assert.Equal(44, refreshed["box"].Bounds.Width);
        Assert.Equal(3, streams.Count);
        Assert.All(streams, stream => Assert.False(stream.CanRead));
        Assert.Equal(source, refreshed["box"].GetLocalStyleProperty(RmlPropertyId.Width)?.Source?.Path);
        Assert.Equal(20, original["box"].Bounds.Width);
        Assert.Equal(20, cached["box"].Bounds.Width);
        Assert.Equal(44, standalone["box"].Bounds.Width);
    }

    [Fact]
    public void FileInfoAndPathReadDiskWithDefaultFileInterface()
    {
        var directory = Path.Combine(Path.GetTempPath(), "rmluisharp-sheet-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "theme.rcss");
        try
        {
            File.WriteAllText(path, BaseSheet);
            using var ui = RmlUi.Create();
            using var context = ui.CreateContext("sheet-disk", 100, 100);
            using var fromPath = ui.LoadStyleSheet(path);
            using var fromFile = ui.LoadStyleSheet(new FileInfo(path));
            using var first = context.LoadDocumentFromMemory(Document).Show();
            using var second = context.LoadDocumentFromMemory(Document).Show();
            first.SetStyleSheetContainer(fromPath);
            second.SetStyleSheetContainer(fromFile);
            context.Update();
            Assert.Equal(20, first["box"].Bounds.Width);
            Assert.Equal(20, second["box"].Bounds.Width);
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(directory);
        }
    }

    [Fact]
    public void RejectedInputsAndDisposedObjectsDoNotCorruptTheSession()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-errors", 100, 100);
        using var document = context.LoadDocumentFromMemory(Document).Show();
        using var good = ui.LoadStyleSheetFromMemory(BaseSheet);
        var disposed = ui.LoadStyleSheetFromMemory(BaseSheet);
        disposed.Dispose();
        Assert.Throws<ObjectDisposedException>(() => disposed.Combine(good));
        Assert.Throws<ObjectDisposedException>(() => good.Combine(disposed));
        Assert.Throws<ObjectDisposedException>(() => disposed.UpdateCompiledStyleSheet(context));
        Assert.Throws<ObjectDisposedException>(() => disposed.GetCompiledStyleSheet());
        Assert.Throws<ObjectDisposedException>(() => document.SetStyleSheetContainer(disposed));
        Assert.Throws<ArgumentNullException>(() => good.Combine(null!));
        Assert.Throws<ArgumentNullException>(() => good.Merge(null!));
        Assert.Throws<ArgumentNullException>(() => good.UpdateCompiledStyleSheet(null!));
        Assert.Throws<ArgumentNullException>(() => ui.LoadStyleSheet((Stream)null!));
        using var failing = new FailingStream();
        Assert.Same(failing.Error, Assert.Throws<IOException>(() => ui.LoadStyleSheet(failing)));
        Assert.True(failing.CanRead);
        document.SetStyleSheetContainer(good);
        context.Update();
        Assert.Equal(20, document["box"].Bounds.Width);
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => document.GetStyleSheetContainer());
        Assert.Throws<ObjectDisposedException>(() => document.GetStyleSheet());
    }

    [Fact]
    public void MergeRejectsCompiledTargetWhileCombineAcceptsItAndSelfMergeWorks()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-merge-state", 100, 100);
        using var first = ui.LoadStyleSheetFromMemory(BaseSheet);
        using var second = ui.LoadStyleSheetFromMemory("#box { width:45px; }");
        Assert.Same(first, first.Merge(first));
        first.UpdateCompiledStyleSheet(context);
        Assert.Throws<InvalidOperationException>(() => first.Merge(second));
        Assert.Throws<InvalidOperationException>(() => first.Merge(first));
        using var combined = first.Combine(second);
        using var document = context.LoadDocumentFromMemory(Document).Show();
        document.SetStyleSheetContainer(combined);
        context.Update();
        Assert.Equal(45, document["box"].Bounds.Width);
    }

    [Fact]
    public void NativeParserRejectsEmptyInputsAndTheSessionRemainsUsable()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-inputs", 100, 100);
        // StyleSheetParser::Parse returns false when no media block was produced.
        Assert.Throws<RmlException>(() => ui.LoadStyleSheetFromMemory(""));
        Assert.Throws<RmlException>(() => ui.LoadStyleSheetFromMemory(ReadOnlySpan<byte>.Empty));
        using var source = new MemoryStream();
        Assert.Throws<RmlException>(() => ui.LoadStyleSheet(source));
        Assert.True(source.CanRead);
        Assert.Same(ui, ui.ClearStyleSheetCache());
        Assert.Same(ui, ui.ClearTemplateCache());
        Assert.Throws<RmlException>(() => ui.LoadStyleSheet("does-not-exist-sheet.rcss"));
        Assert.Throws<ArgumentNullException>(() => ui.LoadStyleSheet((string)null!));
        Assert.Throws<ArgumentNullException>(() => ui.LoadStyleSheet((FileInfo)null!));
        Assert.Throws<ArgumentNullException>(() => ui.LoadStyleSheetFromMemory((string)null!));
        Assert.Throws<ArgumentException>(() => ui.LoadStyleSheetFromMemory("a\0b"));
        Assert.Throws<ArgumentException>(() => ui.LoadStyleSheetFromMemory(new byte[] { 1, 0, 2 }.AsSpan()));
        Assert.ThrowsAny<ArgumentException>(() => ui.LoadStyleSheetFromMemory("", beginLineNumber: 0));
        Assert.ThrowsAny<ArgumentException>(() => ui.LoadStyleSheetFromMemory(ReadOnlySpan<byte>.Empty, beginLineNumber: -1));
        using var stream = new MemoryStream();
        Assert.ThrowsAny<ArgumentException>(() => ui.LoadStyleSheet(stream, beginLineNumber: 0));
        stream.Dispose();
        Assert.Throws<ArgumentException>(() => ui.LoadStyleSheet(stream));
        using var document = context.LoadDocumentFromMemory(Document).Show();
        using var valid = ui.LoadStyleSheetFromMemory(BaseSheet);
        document.SetStyleSheetContainer(valid);
        context.Update();
        Assert.Equal(20, document["box"].Bounds.Width);
    }

    [Fact]
    public void ContainerFromDisposedSessionCannotBeUsedByANewSession()
    {
        var oldUi = RmlUi.Create();
        var old = oldUi.LoadStyleSheetFromMemory(BaseSheet);
        oldUi.Dispose();
        using var ui = RmlUi.Create();
        using var current = ui.LoadStyleSheetFromMemory(BaseSheet);
        using var context = ui.CreateContext("sheet-new-session", 100, 100);
        using var document = context.LoadDocumentFromMemory(Document);
        Assert.Throws<ObjectDisposedException>(() => old.Combine(current));
        Assert.Throws<ObjectDisposedException>(() => current.Combine(old));
        Assert.Throws<ObjectDisposedException>(() => old.UpdateCompiledStyleSheet(context));
        Assert.Throws<ObjectDisposedException>(() => document.SetStyleSheetContainer(old));
        old.Dispose();
        current.UpdateCompiledStyleSheet(context);
        Assert.NotNull(current.GetCompiledStyleSheet());
    }

    private sealed class StyleDiagnostics : IRmlSystemInterface
    {
        public List<string> Messages { get; } = [];

        public bool? LogMessage(RmlLogType type, string message)
        {
            Messages.Add(message);
            return true;
        }
    }

    private sealed class ShortReads(byte[] bytes) : MemoryStream(bytes)
    {
        public int Reads { get; private set; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            Reads++;
            return base.Read(buffer, offset, Math.Min(count, 5));
        }
        public override int Read(Span<byte> buffer)
        {
            Reads++;
            return base.Read(buffer[..Math.Min(buffer.Length, 5)]);
        }
    }

    private sealed class FailingStream() : MemoryStream([1])
    {
        public IOException Error { get; } = new("stylesheet read failed");
        public override int Read(byte[] buffer, int offset, int count) => throw Error;
        public override int Read(Span<byte> buffer) => throw Error;
    }
}
