using System.Numerics;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class FontTests
{
    private const string Markup = """
        <rml><head><style>body { font-family: demo; font-size: 16px; color: #ffffff; }</style></head>
        <body><div>Airship</div></body></rml>
        """;

    private const string MultilineMarkup = """
        <rml><head><style>body { font-family: demo; font-size: 16px; line-height: 20px; white-space: pre; }</style></head>
        <body><div>Deck
        Bridge</div></body></rml>
        """;

    [Fact]
    public void RcssFontFaceLoadsEachDeclaredPathFromADocumentRelativeStyleSheet()
    {
        var sheet = """
            @font-face {
                font-family: demo;
                src: "fonts/first.ttf", "fonts/second.ttf";
                font-style: italic;
                font-weight: bold;
                -rmlui-face-index: 2;
                -rmlui-fallback-face: true;
            }
            body { font-family: demo; font-style: italic; font-weight: bold; font-size: 18px; }
            """u8.ToArray();
        var opened = new List<string>();
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).WithFileInterface(path =>
        {
            opened.Add(path);
            return path == "views/styles/fonts.rcss" ? new MemoryStream(sheet) : null;
        }).Build();
        using var context = ui.CreateContext("rcss-font-face", 300, 160);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><link type="text/rcss" href="styles/fonts.rcss"/></head>
            <body>Airship</body></rml>
            """, "views/panel.rml").Show();
        context.Update();

        // RmlUi resolves the link against the document and forwards each font path as declared.
        Assert.Equal(["views/styles/fonts.rcss"], opened);
        Assert.Equal([
            new("fonts/first.ttf", 2, "demo", RmlFontStyle.Italic, RmlFontWeight.Bold, true),
            new("fonts/second.ttf", 2, "demo", RmlFontStyle.Italic, RmlFontWeight.Bold, true)
        ], engine.Sources);
        Assert.Empty(engine.Bytes);
        Assert.Contains(("demo", RmlFontStyle.Italic, RmlFontWeight.Bold, 18), engine.FaceRequests);
    }

    [Fact]
    public void FreeTypeRendersFromCopiedBytesAndReleasesAtlas()
    {
        var renderer = new RecordingRenderer();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf"));
            ui.LoadFont(bytes, "demo");
            Array.Clear(bytes);
            using var context = ui.CreateContext("fonts", 300, 160);
            using var doc = context.LoadDocumentFromMemory(Markup).Show();
            context.Update().Render();
            Assert.True(renderer.Uploaded);
            Assert.Contains((nuint)42, renderer.Draws);
        }
        Assert.Contains((nuint)42, renderer.Released);
    }

    private static string FontPath => Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf");

    [Theory]
    [InlineData("path")]
    [InlineData("file")]
    [InlineData("array")]
    [InlineData("span")]
    [InlineData("memory")]
    [InlineData("stream")]
    [InlineData("nonseekable")]
    public void FreeTypeInfersMetadataAndDrawsAfterSourceIsReleased(string source)
    {
        var renderer = new RecordingRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        byte[] bytes = File.ReadAllBytes(FontPath);
        byte[] padded = [0xff, 0x00, .. bytes];
        using (var stream = new MemoryStream(padded) { Position = 2 })
        using (var forward = new ForwardOnlyStream(bytes))
        {
            var result = source switch
            {
                "path" => ui.LoadFont(FontPath),
                "file" => ui.LoadFont(new FileInfo(FontPath)),
                "array" => ui.LoadFont(bytes),
                "span" => ui.LoadFont(padded.AsSpan(2)),
                "memory" => ui.LoadFont(padded.AsMemory(2)),
                "stream" => ui.LoadFont(stream),
                "nonseekable" => ui.LoadFont(forward),
                _ => throw new ArgumentOutOfRangeException(nameof(source))
            };
            Assert.Same(ui, result);
            if (source == "stream")
                Assert.Equal(stream.Length, stream.Position);
            if (source == "nonseekable")
                Assert.True(forward.CanRead);
        }

        Array.Clear(bytes);
        Array.Clear(padded);
        using var context = ui.CreateContext("metadata", 300, 160);
        using var doc = context.LoadDocumentFromMemory(Markup.Replace("demo", "LatoLatin")).Show();
        context.Update().Render();
        Assert.True(renderer.Uploaded);
        Assert.Contains((nuint)42, renderer.Draws);
    }

    [Fact]
    public void CustomEngineReceivesOnlySelectedBytesAndAllOverrides()
    {
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        ReadOnlyMemory<byte> data = new byte[] { 0, 1, 2, 3, 4 }.AsMemory(1, 3);
        ui.LoadFont(data);
        Assert.Equal(new byte[] { 1, 2, 3 }, engine.Bytes);
        Assert.Null(engine.Sources[0].Family);
        using var input = new MemoryStream([0, 6, 8]) { Position = 1 };
        ui.LoadFont(input, "deck", RmlFontStyle.Italic, RmlFontWeight.Bold, fallback: true, faceIndex: 3);
        Assert.Equal(new byte[] { 6, 8 }, engine.Bytes);
        Assert.Equal(new RmlFontSource(null, 3, "deck", RmlFontStyle.Italic, RmlFontWeight.Bold, true), engine.Sources[1]);
        var file = new FileInfo("reader.ttf");
        ui.LoadFont(file, "reader");
        Assert.Equal(file.FullName, engine.Sources[2].Path);
    }

    [Fact]
    public void InvalidSourcesAreRejectedAndBadOptionsDoNotConsumeAStream()
    {
        using var ui = RmlUi.Create();
        using var stream = new MemoryStream([1, 2, 3]);
        Assert.Throws<ArgumentNullException>(() => ui.LoadFont((FileInfo)null!));
        Assert.Throws<ArgumentNullException>(() => ui.LoadFont((Stream)null!));
        Assert.Throws<ArgumentException>(() => ui.LoadFont(ReadOnlyMemory<byte>.Empty));
        Assert.Throws<ArgumentException>(() => ui.LoadFont(stream, " "));
        Assert.Throws<ArgumentException>(() => ui.LoadFont(stream, style: RmlFontStyle.Italic));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.LoadFont(stream, faceIndex: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.LoadFont(stream, style: (RmlFontStyle)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => ui.LoadFont(stream, weight: (RmlFontWeight)1001));
        Assert.Equal(0, stream.Position);
        Assert.Throws<RmlException>(() => ui.LoadFont(stream));
        Assert.Throws<ArgumentException>(() => ui.LoadFont(stream));
        stream.Dispose();
        Assert.Throws<ArgumentException>(() => ui.LoadFont(stream));
        Assert.Throws<RmlException>(() => ui.LoadFont(FontPath + ".missing"));
        ui.LoadFont(FontPath);
    }

    private sealed class ForwardOnlyStream(byte[] data) : Stream
    {
        private int _offset;
        private bool _disposed;
        public override bool CanRead => !_disposed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = Math.Min(Math.Min(count, 307), data.Length - _offset);
            data.AsSpan(_offset, read).CopyTo(buffer.AsSpan(offset));
            _offset += read;
            return read;
        }
        protected override void Dispose(bool disposing) { _disposed = true; base.Dispose(disposing); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public void CustomFontEngineReceivesFileMemoryLayoutAndGeometryRequests()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build())
        {
            Assert.True(engine.Initialized);
            ui.LoadFont("default.ttf", fallback: true)
              .LoadFont("bold.ttf", "demo", RmlFontStyle.Italic, RmlFontWeight.Bold, faceIndex: 2)
              .LoadFont([1, 2, 3], "demo");
            Assert.True(engine.Sources[0].Fallback);
            Assert.Null(engine.Sources[0].Family);
            Assert.Equal(2, engine.Sources[1].FaceIndex);
            Assert.Equal(RmlFontWeight.Bold, engine.Sources[1].Weight);
            Assert.Equal(RmlFontStyle.Italic, engine.Sources[1].Style);
            Assert.Null(engine.Sources[2].Path);
            Assert.Equal(new byte[] { 1, 2, 3 }, engine.Bytes);
            using var context = ui.CreateContext("fonts", 300, 160);
            using var doc = context.LoadDocumentFromMemory(Markup).Show();
            context.Update().Render();
            Assert.True(engine.Measured);
            Assert.Contains("Airship", engine.Runs);
            Assert.Contains((nuint)19, renderer.Draws);
            Assert.Equal("box-font-atlas", renderer.Source);
            ui.ReleaseFontResources();
            Assert.True(engine.Released);
        }
        Assert.True(engine.Stopped);
        Assert.Contains((nuint)19, renderer.Released);
    }

    [Fact]
    public void CustomFontReceivesKerningAndEffectFingerprintFromRml()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        ui.LoadFont([1, 2, 3], "demo");
        using var context = ui.CreateContext("font-shaping", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
              body {
                font-family: demo;
                font-size: 16px;
                font-kerning: none;
                font-effect: shadow(1px 1px #ff0000), shadow(1.0px 1px #FF0000), shadow(2px 1px #ff0000);
              }
            </style></head><body><div>Airship</div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Contains(RmlKerning.None, engine.Kernings);
        Assert.Equal(3, engine.Effects.Count);
        Assert.All(engine.Effects, effect =>
        {
            Assert.Equal(new RmlColor(255, 0, 0), effect.Color);
            Assert.Equal(RmlEffectLayer.Back, effect.Layer);
        });
        Assert.Equal(engine.Effects[0].Fingerprint, engine.Effects[1].Fingerprint);
        Assert.NotEqual(engine.Effects[0].Fingerprint, engine.Effects[2].Fingerprint);
    }

    [Fact]
    public void CustomFontRendersMeshesFromEveryLine()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-lines", 300, 160);
        using var doc = context.LoadDocumentFromMemory(MultilineMarkup).Show();

        context.Update().Render();

        Assert.Equal(["Deck", "Bridge"], engine.Runs.Select(text => text.TrimEnd()));
        Assert.Equal([Vector2.Zero, new Vector2(0, 20)], engine.GeneratedRuns.Select(entry => entry.Style.Baseline));
        Assert.Equal([(nuint)19, 19], renderer.Draws);
    }

    [Fact]
    public void FailedGlyphGenerationDiscardsThatRunsMeshesAndRetriesOnTheNextRender()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-retry", 300, 160);
        using var doc = context.LoadDocumentFromMemory(MultilineMarkup).Show();
        var error = new InvalidOperationException("glyph generation failed");
        engine.AfterGlyphMesh = run =>
        {
            if (run.Text == "Bridge")
                throw error;
        };

        context.Update();
        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Equal([(nuint)19], renderer.Draws);

        engine.AfterGlyphMesh = null;
        renderer.Draws.Clear();
        context.Render();
        Assert.Equal([(nuint)19, 19], renderer.Draws);
    }

    [Fact]
    public void CustomFontReceivesShapingInputsAndPremultipliedVisualStyle()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-run", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-size: 16px; font-kerning: none; letter-spacing: 2px;
                   opacity: 0.5; color: #ff0000; font-effect: shadow(1px 1px #000000); }
            </style></head><body lang="he" dir="rtl"><div>🚀 Ship</div></body></rml>
            """).Show();

        context.Update().Render();

        var (run, style) = Assert.Single(engine.GeneratedRuns);
        Assert.Equal(new RmlTextRun(11, "🚀 Ship", "he", RmlDirection.RightToLeft, RmlKerning.None, 2), run);
        Assert.Contains(("demo", RmlFontStyle.Normal, RmlFontWeight.Normal, 16), engine.FaceRequests);
        Assert.Contains((nuint)11, engine.MetricsRequests);
        Assert.Contains(engine.Measurements, entry => entry is { Previous: 0x1f680, Run.Text: " Ship" } && entry.Run.Language == run.Language);
        Assert.Equal((nuint)22, style.Effects);
        Assert.Equal(0.5f, style.Opacity);
        Assert.Equal(new RmlColor(style.Color.Alpha, 0, 0, style.Color.Alpha), style.Color);
        Assert.InRange(style.Color.Alpha, (byte)127, (byte)128);
        Assert.Equal(Vector2.Zero, style.Baseline);
    }

    [Theory]
    [InlineData("ar", "rtl", RmlDirection.RightToLeft)]
    [InlineData("", "auto", RmlDirection.Auto)]
    [InlineData("ja", "ltr", RmlDirection.LeftToRight)]
    public void RemovingTextAttributesReflowsAndRendersWithInheritedShaping(string language, string direction, RmlDirection expectedDirection)
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("inherited-shaping", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body { font-family: demo; font-size: 16px; }</style></head>
            <body lang="he" dir="rtl"><div id="target"><span>Ship</span></div></body></rml>
            """).Show();
        var target = doc["target"].SetAttribute("lang", language).SetAttribute("dir", direction);
        var shaped = new RmlTextRun(11, "Ship", language, expectedDirection, RmlKerning.Auto, 0);

        context.Update().Render();
        Assert.Equal(shaped, Assert.Single(engine.GeneratedRuns).Run);
        Assert.Contains((shaped, 0), engine.Measurements);
        Assert.Single(renderer.Draws);

        engine.GeneratedRuns.Clear();
        engine.Measurements.Clear();
        renderer.Draws.Clear();
        target.RemoveAttribute("lang").RemoveAttribute("dir");
        context.Update().Render();

        var inherited = shaped with { Language = "he", Direction = RmlDirection.RightToLeft };
        Assert.Equal(inherited, Assert.Single(engine.GeneratedRuns).Run);
        Assert.Contains((inherited, 0), engine.Measurements);
        Assert.Single(renderer.Draws);
    }

    [Theory]
    [InlineData(false, "rtl")]
    [InlineData(true, "rtl")]
    [InlineData(false, "")]
    [InlineData(false, "invalid")]
    public void RemovingTextAttributesPreservesExplicitInlineShaping(bool usePropertyIds, string direction)
    {
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(new RecordingRenderer()).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("authored-shaping", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body { font-family: demo; font-size: 16px; }</style></head>
            <body lang="en" dir="ltr"><div id="target">Ship</div></body></rml>
            """).Show();
        var target = doc["target"].SetAttribute("lang", "ar").SetAttribute("dir", direction);

        if (usePropertyIds)
            target.SetStyle(RmlPropertyId.Language, "ar").SetStyle(RmlPropertyId.Direction, "rtl");
        else
            target.SetAttribute("style", "-rmlui-language: ar; -rmlui-direction: rtl;");
        target.RemoveAttribute("lang").RemoveAttribute("dir");
        context.Update().Render();

        var styled = new RmlTextRun(11, "Ship", "ar", RmlDirection.RightToLeft, RmlKerning.Auto, 0);
        Assert.Equal(styled, Assert.Single(engine.GeneratedRuns).Run);
        Assert.Contains((styled, 0), engine.Measurements);
    }

    [Theory]
    [InlineData("invalid", false)]
    [InlineData("", false)]
    [InlineData("", true)]
    public void RemovingMalformedTextAttributesClearsTheirLastAcceptedShaping(string direction, bool useNonStringAttributes)
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("malformed-shaping", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body { font-family: demo; font-size: 16px; }</style></head>
            <body lang="en" dir="ltr"><div id="target" lang="ar" dir="rtl">Ship</div></body></rml>
            """).Show();
        var target = doc["target"];
        var shaped = new RmlTextRun(11, "Ship", "ar", RmlDirection.RightToLeft, RmlKerning.Auto, 0);

        context.Update().Render();
        Assert.Equal(shaped, Assert.Single(engine.GeneratedRuns).Run);
        if (useNonStringAttributes)
            target.SetAttribute("lang", 1).SetAttribute("dir", 2);
        else
            target.SetAttribute("dir", direction);
        context.Update();

        var computed = target.GetComputedStyle();
        Assert.Equal("ar", computed.GetString("language"));
        Assert.Equal(RmlDirection.RightToLeft, computed.GetKeyword<RmlDirection>("direction"));

        engine.GeneratedRuns.Clear();
        engine.Measurements.Clear();
        renderer.Draws.Clear();
        target.RemoveAttribute("lang").RemoveAttribute("dir");
        context.Update().Render();

        var inherited = shaped with { Language = "en", Direction = RmlDirection.LeftToRight };
        Assert.Equal(inherited, Assert.Single(engine.GeneratedRuns).Run);
        Assert.Contains((inherited, 0), engine.Measurements);
        Assert.Single(renderer.Draws);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReapplyingSavedTextStylesKeepsThemAfterAttributeRemoval(bool useDictionary, bool replace)
    {
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(new RecordingRenderer()).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("saved-shaping", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>body { font-family: demo; font-size: 16px; }</style></head>
            <body lang="en" dir="ltr"><div id="target" lang="ar" dir="rtl">Ship</div></body></rml>
            """).Show();
        var target = doc["target"];
        Assert.True(target.TryGetParsedLocalStyleProperty(RmlPropertyId.Language, out var language));
        using var savedLanguage = language;
        Assert.True(target.TryGetParsedLocalStyleProperty(RmlPropertyId.Direction, out var direction));
        using var savedDirection = direction;
        Assert.Equal(-1, savedLanguage.Value.ParserIndex);
        Assert.Equal(-1, savedDirection.Value.ParserIndex);
        Assert.Null(savedLanguage.Value.Source);
        Assert.Null(savedDirection.Value.Source);

        if (useDictionary)
        {
            using var saved = target.GetStyle().CopyInlineDeclarations();
            if (replace)
                target.ReplaceInlineStyles(saved);
            else
                target.SetStyles(saved);
        }
        else
        {
            target.SetStyle(savedLanguage).SetStyle(savedDirection);
        }

        target.RemoveAttribute("lang").RemoveAttribute("dir");
        Assert.False(target.HasAttribute("lang"));
        Assert.False(target.HasAttribute("dir"));
        context.Update().Render();

        var authored = new RmlTextRun(11, "Ship", "ar", RmlDirection.RightToLeft, RmlKerning.Auto, 0);
        Assert.Equal(authored, Assert.Single(engine.GeneratedRuns).Run);
        Assert.Contains((authored, 0), engine.Measurements);
    }

    [Fact]
    public void CloningTextAttributesKeepsTheirInlineValuesRemovable()
    {
        using var ui = RmlUi.CreateBuilder().Build();
        using var context = ui.CreateContext("cloned-shaping", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body><div id="target" lang="ar" dir="rtl">Ship</div></body></rml>
            """);
        var target = doc["target"];
        var clone = target.Clone();
        Assert.Equal("ar", clone.GetLocalStyleProperty("-rmlui-language")?.Value);
        Assert.Equal((int)RmlDirection.RightToLeft, clone.GetLocalStyleProperty("-rmlui-direction")?.Value);

        clone.RemoveAttribute("lang").RemoveAttribute("dir");

        Assert.Null(clone.GetLocalStyleProperty("-rmlui-language"));
        Assert.Null(clone.GetLocalStyleProperty("-rmlui-direction"));
        Assert.Equal("ar", target.GetLocalStyleProperty("-rmlui-language")?.Value);
        Assert.Equal((int)RmlDirection.RightToLeft, target.GetLocalStyleProperty("-rmlui-direction")?.Value);
        clone.ReleaseDetached();
    }

    [Theory]
    [InlineData(true, "A🚀B…")]
    [InlineData(false, "A...")]
    public void CustomFontOverflowRemeasuresWholeScalarsAndDrawsOnlyTheAbbreviatedRun(bool hasEllipsis, string expected)
    {
        var renderer = new RecordingRenderer { EnableLayers = true };
        var engine = new DemoFont
        {
            HasEllipsis = hasEllipsis,
            TextureSource = run => run.Text == expected ? "abbreviated-font-atlas" : "box-font-atlas"
        };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-overflow", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            div { width: 40px; overflow: hidden; white-space: nowrap; text-overflow: ellipsis;
                  font-family: demo; font-size: 16px; font-kerning: normal; letter-spacing: 1px; }
            </style></head><body><div lang="ja" dir="ltr">A🚀BCDE</div></body></rml>
            """).Show();

        context.Update().Render();

        // DemoFont charges 8px per UTF-16 code unit. Five units fit. Three dots
        // leave two units, so retaining half of the rocket would fit but is invalid.
        var full = new RmlTextRun(11, "A🚀BCDE", "ja", RmlDirection.LeftToRight, RmlKerning.Normal, 1);
        Assert.Equal([full, full with { Text = expected }], engine.GeneratedRuns.Select(entry => entry.Run));
        var suffix = hasEllipsis ? "…" : "...";
        var attempts = engine.Measurements.Where(entry => entry.Run.Text.EndsWith(suffix, StringComparison.Ordinal)).ToArray();
        string[] prefixes = hasEllipsis ? ["A🚀BCD", "A🚀BC", "A🚀B"] : ["A🚀BCD", "A🚀BC", "A🚀B", "A🚀", "A"];
        Assert.Equal(prefixes.Select(prefix => (full with { Text = prefix + suffix }, 0)), attempts);
        Assert.Equal((nuint)20, Assert.Single(renderer.Draws));

        context.Render();
        Assert.Equal(2, engine.GeneratedRuns.Count);
        Assert.Equal([(nuint)20, 20], renderer.Draws);
    }

    [Fact]
    public void CustomFontVersionAndResourceReleaseRegenerateCachedGlyphGeometry()
    {
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithRenderer(new RecordingRenderer()).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-version", 300, 160);
        using var doc = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render();
        context.Render();
        Assert.Equal((nuint)11, Assert.Single(engine.GeneratedRuns).Run.Face);

        engine.Version = int.MinValue;
        context.Render();
        Assert.Equal([(nuint)11, 11], engine.GeneratedRuns.Select(entry => entry.Run.Face));

        ui.ReleaseFontResources();
        context.Render();
        Assert.True(engine.Released);
        Assert.Equal([(nuint)11, 11, 12], engine.GeneratedRuns.Select(entry => entry.Run.Face));
    }

    [Fact]
    public void FontFaceHandleTracksComputedFamilyAndFontResourceGeneration()
    {
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        Assert.Same(engine, ui.FontEngine);
        using var context = ui.CreateContext("native-font-handle", 240, 120);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-style: italic; font-weight: bold; font-size: 19px;
                font-kerning: none; letter-spacing: 1.5px; }
            </style></head>
            <body lang="he" dir="rtl"><div id="target">Ship</div></body></rml>
            """).Show();
        var target = doc["target"];
        var previous = new Rune(0x1f680);
        var run = new RmlTextRun(11, "é", "he", RmlDirection.RightToLeft, RmlKerning.None, 1.5f);

        context.Update();
        Assert.Equal(run.Face, target.FontFaceHandle);
        Assert.Contains(("demo", RmlFontStyle.Italic, RmlFontWeight.Bold, 19), engine.FaceRequests);
        engine.Measurements.Clear();
        Assert.Equal(8, target.MeasureText(run.Text, previous));
        Assert.Equal((run, previous.Value), Assert.Single(engine.Measurements));

        target.SetStyle(RmlPropertyId.FontFamily, "missing");
        context.Update();
        Assert.Equal((nuint)0, target.FontFaceHandle);
        engine.Measurements.Clear();
        Assert.Equal(0, target.MeasureText(run.Text, previous));
        Assert.Empty(engine.Measurements);

        target.RemoveStyle(RmlPropertyId.FontFamily);
        context.Update();
        Assert.Equal(run.Face, target.FontFaceHandle);
        ui.ReleaseFontResources();
        Assert.True(engine.Released);
        var refreshed = run with { Face = 12 };
        Assert.Equal(refreshed.Face, target.FontFaceHandle);
        engine.Measurements.Clear();
        Assert.Equal(8, target.MeasureText(run.Text, previous));
        Assert.Equal((refreshed, previous.Value), Assert.Single(engine.Measurements));
    }

    [Fact]
    public void CustomFontVersionRefreshesFallbackTextureOnTheSameFace()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont();
        engine.TextureSource = run => run.Text.Contains("🚀", StringComparison.Ordinal) &&
            engine.Sources.Any(source => source.Fallback && source.Family == "symbols")
                ? "rocket-fallback-atlas" : "box-font-atlas";
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-fallback-version", 300, 160);
        using var doc = context.LoadDocumentFromMemory(Markup.Replace("Airship", "A🚀B", StringComparison.Ordinal)).Show();

        context.Update().Render();
        var initial = Assert.Single(engine.GeneratedRuns).Run;
        Assert.Equal("A🚀B", initial.Text);
        Assert.Equal((nuint)19, Assert.Single(renderer.Draws));

        ui.LoadFont("custom-font"u8, "symbols", fallback: true);
        Assert.True(Assert.Single(engine.Sources).Fallback);
        context.Render();
        Assert.Single(engine.GeneratedRuns);
        Assert.Equal([(nuint)19, 19], renderer.Draws);

        engine.Version++;
        context.Render().Render();
        Assert.Equal([initial, initial], engine.GeneratedRuns.Select(entry => entry.Run));
        Assert.Equal([(nuint)19, 19, 21, 21], renderer.Draws);
        Assert.False(engine.Released);
    }

    [Fact]
    public void DebuggerLoadsItsEmbeddedFacesThroughTheCustomEngine()
    {
        var engine = new DemoFont();
        using var ui = RmlUi.CreateBuilder().WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-debugger", 640, 480);
        using var debugger = RmlDebugger.Initialize(context);

        Assert.Equal([
            new(null, 0, "rmlui-debugger-font", RmlFontStyle.Normal, RmlFontWeight.Normal, false),
            new(null, 0, "rmlui-debugger-font", RmlFontStyle.Italic, RmlFontWeight.Normal, false)
        ], engine.Sources);
        Assert.NotEmpty(engine.Bytes);
    }

    [Fact]
    public void GeneratedGlyphAtlasReusesUploadsAndReleasesEachRenderersTexture()
    {
        byte[] source = [128, 0, 0, 128, 255, 255, 255, 255];
        var atlas = new RmlGlyphAtlas(2, 1, source);
        Array.Clear(source);
        var firstRenderer = new RecordingRenderer();
        var secondRenderer = new RecordingRenderer { UploadHandle = 43 };
        var engine = new DemoFont { Atlas = atlas };
        using (var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).WithFontEngine(engine).Build())
        {
            using var first = ui.CreateContext("font-atlas-first", 300, 160);
            using var second = ui.CreateContext("font-atlas-second", 300, 160, secondRenderer);
            using var firstDoc = first.LoadDocumentFromMemory(MultilineMarkup).Show();
            using var secondDoc = second.LoadDocumentFromMemory(MultilineMarkup).Show();

            first.Update().Render().Render();
            second.Update().Render();
            Assert.Equal<IRmlRenderBackend?>([firstRenderer, firstRenderer, secondRenderer, secondRenderer], engine.RunRenderers);
            AssertAtlasUpload(Assert.Single(firstRenderer.Uploads));
            AssertAtlasUpload(Assert.Single(secondRenderer.Uploads));
            Assert.Equal([(nuint)42, 42, 42, 42], firstRenderer.Draws);
            Assert.Equal([(nuint)43, 43], secondRenderer.Draws);
            Assert.Null(firstRenderer.Source);
            Assert.Null(secondRenderer.Source);

            ui.ReleaseTextures(firstRenderer);
            Assert.Equal([(nuint)42], firstRenderer.Released);
            Assert.Empty(secondRenderer.Released);
            first.Render();
            Assert.Equal(2, firstRenderer.Uploads.Count);
            Assert.Single(secondRenderer.Uploads);

            ui.ReleaseFontResources();
            Assert.Equal([(nuint)42, 42], firstRenderer.Released);
            Assert.Equal([(nuint)43], secondRenderer.Released);
            first.Render();
            second.Render();
            Assert.Equal(3, firstRenderer.Uploads.Count);
            Assert.Equal(2, secondRenderer.Uploads.Count);
        }

        Assert.Equal([(nuint)42, 42, 42], firstRenderer.Released);
        Assert.Equal([(nuint)43, 43], secondRenderer.Released);
        Assert.Equal(2, atlas.Width);
        Assert.Equal(1, atlas.Height);

        static void AssertAtlasUpload((int Width, int Height, byte[] Pixels) upload)
        {
            Assert.Equal((2, 1), (upload.Width, upload.Height));
            Assert.Equal(new byte[] { 128, 0, 0, 128, 255, 255, 255, 255 }, upload.Pixels);
        }
    }

    [Fact]
    public void TransferredGlyphTextureRetriesAndRoutesEachHandleToItsRenderer()
    {
        var firstRenderer = new RecordingRenderer();
        var secondRenderer = new RecordingRenderer();
        var requests = new List<IRmlRenderBackend>();
        var error = new InvalidOperationException("texture allocation failed");
        var texture = new RmlGlyphTexture(renderer =>
        {
            requests.Add(renderer);
            return requests.Count switch
            {
                1 => throw error,
                2 => new(41, 2, 1),
                3 => new(42, 3, 1),
                _ => new(43, 2, 1)
            };
        });
        var font = new DemoFont { Texture = texture };
        using (var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).WithFontEngine(font).Build())
        {
            using var first = ui.CreateContext("callback-texture-first", 180, 90);
            using var second = ui.CreateContext("callback-texture-second", 180, 90, secondRenderer);
            using var firstDoc = first.LoadDocumentFromMemory("<rml><body style='font-family:demo'>One</body></rml>").Show();
            using var secondDoc = second.LoadDocumentFromMemory("<rml><body style='font-family:demo'>Two</body></rml>").Show();
            first.Update();
            Assert.Same(error, Assert.Throws<InvalidOperationException>(() => first.Render()));
            first.Render().Render();
            second.Update().Render().Render();
            Assert.Equal(new IRmlRenderBackend[] { firstRenderer, firstRenderer, secondRenderer }, requests);
            Assert.Equal([(nuint)0, 41, 41], firstRenderer.Draws);
            Assert.Equal([(nuint)42, 42], secondRenderer.Draws);
            Assert.Empty(firstRenderer.Uploads);
            Assert.Empty(secondRenderer.Uploads);

            ui.ReleaseTextures(firstRenderer);
            Assert.Equal([(nuint)41], firstRenderer.Released);
            Assert.Empty(secondRenderer.Released);
            first.Render();
            Assert.Same(firstRenderer, requests[^1]);
            Assert.Equal((nuint)43, firstRenderer.Draws[^1]);
        }
        Assert.Equal([(nuint)41, 43], firstRenderer.Released);
        Assert.Equal([(nuint)42], secondRenderer.Released);
    }

    [Fact]
    public void RejectedGlyphTextureIsReleasedOnItsRendererAndTheDrawCanRetry()
    {
        var defaultRenderer = new RecordingRenderer();
        var renderer = new RecordingRenderer();
        int requests = 0;
        var font = new DemoFont
        {
            Texture = new RmlGlyphTexture(backend =>
            {
                Assert.Same(renderer, backend);
                return ++requests == 1 ? new(91, 0, 1) : new(92, 3, 1);
            })
        };
        using var ui = RmlUi.CreateBuilder().WithRenderer(defaultRenderer).WithFontEngine(font).Build();
        using var context = ui.CreateContext("callback-invalid-dimensions", 180, 90, renderer);
        using var document = context.LoadDocumentFromMemory("<rml><body style='font-family:demo'>One</body></rml>").Show();
        context.Update();

        var error = Assert.Throws<RmlException>(() => context.Render());
        Assert.Contains("positive dimensions", error.Message);
        Assert.Equal((nuint)91, Assert.Single(renderer.Released));
        Assert.Empty(defaultRenderer.Released);
        Assert.DoesNotContain((nuint)91, renderer.Draws);
        context.Render().Render();
        Assert.Equal(2, requests);
        Assert.Equal([(nuint)0, 92, 92], renderer.Draws);
        ui.ReleaseTextures(renderer);
        Assert.Equal([(nuint)91, 92], renderer.Released);
        Assert.Empty(defaultRenderer.Released);
    }

    [Fact]
    public void GlyphTextureFactoriesSurviveResourceReleaseAndRendererReplacement()
    {
        var first = new RecordingRenderer();
        var replacement = new RecordingRenderer();
        var requests = new List<IRmlRenderBackend>();
        var font = new DemoFont
        {
            Texture = new RmlGlyphTexture(renderer =>
            {
                requests.Add(renderer);
                return new((nuint)requests.Count, 2, 1);
            })
        };
        using var ui = RmlUi.CreateBuilder().WithFontEngine(font).Build();
        using (var original = ui.CreateContext("original", 180, 90, first))
        using (var doc = original.LoadDocumentFromMemory(MultilineMarkup).Show())
        {
            original.Update().Render();
            ui.ReleaseFontResources();
            original.Update().Render();
            Assert.Equal([first, first], requests);
        }
        ui.ReleaseRenderManagers();
        Assert.Equal([(nuint)1, 2], first.Released);
        using var next = ui.CreateContext("replacement", 180, 90, replacement);
        using var nextDoc = next.LoadDocumentFromMemory(MultilineMarkup).Show();
        next.Update().Render();
        Assert.Equal([first, first, replacement], requests);
        Assert.Equal((nuint)3, replacement.Draws[^1]);
    }

    [Fact]
    public void CapturedGlyphTextureSamplesItsLayerAndReleasesTheCapture()
    {
        var renderer = new RecordingRenderer { EnableLayers = true, FailFirstCapture = true };
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer)
            .WithFontEngine(new DemoFont { Texture = RmlGlyphTexture.CaptureLayer() }).Build())
        {
            using var context = ui.CreateContext("font-layer-capture", 180, 90);
            using var doc = context.LoadDocumentFromMemory("""
                <rml><head><style>
                body { font-family: demo; font-size: 16px; }
                #clip { display: block; width: 70px; height: 24px; overflow: hidden; }
                #layer { display: block; width: 100px; height: 32px; filter: opacity(0.5); }
                </style></head>
                <body><div id="clip"><div id="layer">Capture</div></div></body></rml>
                """).Show();
            context.Update().Render().Render().Render();
            Assert.Equal(2, renderer.Captures.Count);
            Assert.All(renderer.Captures, clip => Assert.True(clip.Width > 0 && clip.Height > 0));
            Assert.Equal([(nuint)0, 51, 51], renderer.Draws);
            ui.ReleaseTextures();
            Assert.Equal([(nuint)51], renderer.Released);
            context.Render();
            Assert.Equal(3, renderer.Captures.Count);
            Assert.Equal((nuint)52, renderer.Draws[^1]);
        }
        Assert.Equal([(nuint)51, 52], renderer.Released);
    }

    [Fact]
    public void GlyphAtlasRejectsNonpositiveDimensionsAndMismatchedBuffers()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlGlyphAtlas(0, 1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RmlGlyphAtlas(1, -1, []));
        Assert.Throws<ArgumentException>(() => new RmlGlyphAtlas(1, 1, [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => new RmlGlyphAtlas(1, 1, [1, 2, 3, 4, 5]));
        Assert.Throws<ArgumentException>(() => new RmlGlyphAtlas(int.MaxValue, int.MaxValue, []));
    }

    [Fact]
    public void TextDecoratorRebuildsItsAtlasAfterFontResourceRelease()
    {
        var renderer = new RecordingRenderer();
        var engine = new DemoFont { Atlas = new(1, 1, [255, 255, 255, 255]) };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFontEngine(engine).Build();
        using var context = ui.CreateContext("font-atlas-decorator", 300, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { font-family: demo; font-size: 16px; }
            div { display: block; width: 100px; height: 24px; decorator: text("Bridge"); }
            </style></head><body><div/></body></rml>
            """).Show();

        context.Update().Render();
        Assert.Equal((nuint)11, Assert.Single(engine.GeneratedRuns).Run.Face);
        Assert.Single(renderer.Uploads);

        ui.ReleaseFontResources();
        Assert.Equal([(nuint)42], renderer.Released);
        context.Render();
        Assert.Equal([(nuint)11, 12], engine.GeneratedRuns.Select(entry => entry.Run.Face));
        Assert.Equal(2, renderer.Uploads.Count);
        Assert.Equal([(nuint)42, 42], renderer.Draws);
    }

    [Fact]
    public void CallbackFailuresAreRethrownOnTheManagedSideAndSessionCanRestart()
    {
        var error = Assert.Throws<ApplicationException>(() =>
            RmlUi.CreateBuilder().WithFontEngine(new DemoFont { FailStart = true }).Build());
        Assert.Equal("font startup", error.Message);
        var renderer = new RecordingRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("callback", 200, 80);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body><div style="display:block;width:60px;height:30px;background-color:#ff0000"/></body></rml>
            """).Show();
        renderer.DuringDraw = () => context.Update();
        context.Update();
        Assert.Throws<InvalidOperationException>(() => context.Render());
        renderer.DuringDraw = null;
        context.Render();
        Assert.NotEmpty(renderer.Draws);
    }

    private sealed class RecordingRenderer : IRmlRenderer
    {
        private RmlClip? _clip;
        private int _layerDepth;
        public bool EnableLayers { get; init; }
        public bool FailFirstCapture { get; init; }
        public RmlRendererCapabilities Capabilities => EnableLayers
            ? RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters | RmlRendererCapabilities.Scissor
            : RmlRendererCapabilities.None;
        public List<RmlClip> Captures { get; } = [];
        public bool Uploaded => Uploads.Count > 0;
        public List<(int Width, int Height, byte[] Pixels)> Uploads { get; } = [];
        public nuint UploadHandle { get; init; } = 42;
        public string? Source { get; private set; }
        public List<nuint> Draws { get; } = [];
        public List<nuint> Released { get; } = [];
        public Action? DuringDraw { get; set; }

        public RmlTexture LoadTexture(string source)
        {
            Source = source;
            if (source.EndsWith("rocket-fallback-atlas", StringComparison.Ordinal))
                return new(21u, 1, 1);
            return new(source.EndsWith("abbreviated-font-atlas", StringComparison.Ordinal) ? 20u : 19u, 1, 1);
        }

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            if (pixels.Length == width * height * 4 && !pixels.IsEmpty)
                Uploads.Add((width, height, pixels.ToArray()));
            return UploadHandle;
        }

        public void ReleaseTexture(nuint texture) => Released.Add(texture);

        public void SetScissor(RmlClip? clip) => _clip = clip;
        public nuint PushLayer() => (nuint)(++_layerDepth);
        public void PopLayer() => _layerDepth--;
        public nuint CompileFilter(string name, RmlFilterParameters parameters) => (nuint)1;
        public nuint SaveLayerAsTexture()
        {
            Assert.True(_layerDepth > 0);
            Captures.Add(Assert.IsType<RmlClip>(_clip));
            return FailFirstCapture && Captures.Count == 1 ? 0 : (nuint)(49 + Captures.Count);
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            DuringDraw?.Invoke();
            if (!vertices.IsEmpty && !indices.IsEmpty)
                Draws.Add(texture);
        }
    }

    private sealed class DemoFont : IRmlFontEngine
    {
        public bool HasEllipsis { get; init; }
        public bool FailStart { get; init; }
        public bool Initialized { get; private set; }
        public bool Stopped { get; private set; }
        public bool Measured { get; private set; }
        public bool Released { get; private set; }
        public byte[] Bytes { get; private set; } = [];
        public List<RmlFontSource> Sources { get; } = [];
        public List<string> Runs { get; } = [];
        public List<RmlKerning> Kernings { get; } = [];
        public List<RmlFontEffect> Effects { get; } = [];
        public List<(RmlTextRun Run, int Previous)> Measurements { get; } = [];
        public List<(RmlTextRun Run, RmlTextStyle Style)> GeneratedRuns { get; } = [];
        public List<IRmlRenderBackend?> RunRenderers { get; } = [];
        public List<(string Family, RmlFontStyle Style, RmlFontWeight Weight, int Size)> FaceRequests { get; } = [];
        public List<nuint> MetricsRequests { get; } = [];
        public int Version { get; set; }
        public Action<RmlTextRun>? AfterGlyphMesh { get; set; }
        public RmlGlyphAtlas? Atlas { get; init; }
        public RmlGlyphTexture? Texture { get; init; }
        public Func<RmlTextRun, string>? TextureSource { get; set; }

        public void Initialize()
        {
            if (FailStart)
                throw new ApplicationException("font startup");
            Initialized = true;
        }

        public void Shutdown() => Stopped = true;
        public void ReleaseFontResources() => Released = true;
        public bool LoadFontFace(RmlFontSource source, ReadOnlySpan<byte> data)
        {
            Sources.Add(source);
            Bytes = data.ToArray();
            return true;
        }

        public nuint ResolveFace(string family, RmlFontStyle style, RmlFontWeight weight, int size)
        {
            FaceRequests.Add((family, style, weight, size));
            return family == "demo" ? (Released ? 12u : 11u) : 0u;
        }

        public RmlFontMetrics GetMetrics(nuint face)
        {
            MetricsRequests.Add(face);
            return new(16, 12, 4, 16, 8, 2, 1, HasEllipsis);
        }

        public nuint PrepareEffects(nuint face, ReadOnlySpan<RmlFontEffect> effects)
        {
            Effects.AddRange(effects.ToArray());
            return effects.IsEmpty ? 0u : 22u;
        }

        public int MeasureText(in RmlTextRun run, int previousCharacter)
        {
            Measured = true;
            Kernings.Add(run.Kerning);
            Measurements.Add((run, previousCharacter));
            return run.Text.Length * 8;
        }

        public int GenerateText(in RmlTextRun run, in RmlTextStyle style, RmlMeshWriter meshes)
        {
            Runs.Add(run.Text);
            Kernings.Add(run.Kerning);
            GeneratedRuns.Add((run, style));
            RunRenderers.Add(meshes.Renderer);
            var p = style.Baseline;
            ReadOnlySpan<RmlVertex> vertices = [new(p, style.Color), new(p + new Vector2(8, 0), style.Color, new(1, 0)),
                new(p - new Vector2(0, 12), style.Color, new(0, 1))];
            if (Atlas is { } atlas)
                meshes.AddWithAtlas(vertices, [0, 1, 2], atlas);
            else if (Texture is { } texture)
                meshes.AddWithTexture(vertices, [0, 1, 2], texture);
            else
                meshes.Add(vertices, [0, 1, 2], TextureSource?.Invoke(run) ?? "box-font-atlas");
            AfterGlyphMesh?.Invoke(run);
            return run.Text.Length * 8;
        }

        public int GetVersion(nuint face) => Version;
    }
}
