using System.IO.Compression;
using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DocumentLoadingTests
{
    private const string Markup = """
        <rml><head><title>飛行機</title></head>
        <body id="main"><input id="a" tabindex="1"/><input id="b" tabindex="2"/></body></rml>
        """;

    [Fact]
    public void SeekableStreamIsReadDirectlyAndLeftOpen()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("streams", 320, 240);
        using var stream = new ShortReads(Encoding.UTF8.GetBytes("prefix" + Markup)) { Position = 6 };
        using var doc = context.LoadDocument(stream, "assets/menu.rml");
        Assert.Equal("飛行機", doc.Title);
        Assert.EndsWith("assets/menu.rml", doc.SourceUrl);
        Assert.True(stream.ReadCount > 1);
        Assert.Equal(stream.Length, stream.Position);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void BoundedSeekableDocumentsUseEachSegmentAndItsSelectedSource()
    {
        const string prefix = "unused bytes\n";
        const string next = "<rml><head><title>終点</title></head><body/></rml>";
        const string source = "views/航空/menu.rml";
        const string overrideSource = "views/地図/next.rml";
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("seekable-segments", 100, 100);
        using var stream = RmlMemoryStream.FromReadOnly(Encoding.UTF8.GetBytes(prefix + Markup + next), source);
        stream.Position = prefix.Length;
        int firstLength = Encoding.UTF8.GetByteCount(Markup);

        using var first = context.LoadDocument(stream, sourceUrl: null, byteCount: firstLength);
        Assert.Equal(prefix.Length + firstLength, stream.Position);
        Assert.Equal("飛行機", first.Title);
        Assert.Equal(source, first.SourceUrl);

        using var second = context.LoadDocument(stream, overrideSource, Encoding.UTF8.GetByteCount(next));
        Assert.Equal("終点", second.Title);
        Assert.Equal(overrideSource, second.SourceUrl);
        Assert.Equal(source, stream.SourceUrl);
        Assert.Equal(stream.Length, stream.Position);
        Assert.True(stream.CanRead);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundedDocumentsRejectCursorMovementDuringDocumentOpen(bool moveBeforeSegment)
    {
        const string prefix = "<rml><head><title>Outside the segment</title></head><body/></rml>";
        const string source = "views/moved.rml";
        int byteCount = Encoding.UTF8.GetByteCount(Markup);
        long movedPosition = moveBeforeSegment ? 0 : prefix.Length + 1;
        using var stream = new ShortReads(Encoding.UTF8.GetBytes(prefix + Markup)) { Position = prefix.Length };
        using (var ui = RmlUi.CreateBuilder().WithPlugin(new MoveStreamOnDocumentOpen(source, stream, movedPosition)).Build())
        using (var context = ui.CreateContext("moved-segment", 100, 100))
        {
            Assert.Throws<IOException>(() => context.LoadDocument(stream, source, byteCount));
            Assert.Equal(0, context.DocumentCount);
            Assert.Equal(0, stream.ReadCount);
            Assert.Equal(movedPosition, stream.Position);

            stream.Position = prefix.Length;
            using var document = context.LoadDocument(stream, "views/recovered.rml", byteCount);
            Assert.Equal("飛行機", document.Title);
            Assert.Equal(stream.Length, stream.Position);
        }

        Assert.True(stream.CanRead);
    }

    [Fact]
    public void BoundedForwardOnlyDocumentLeavesTheFollowingBytesUnread()
    {
        var markup = Encoding.UTF8.GetBytes(new string(' ', 9000) + Markup);
        using var compressed = new MemoryStream();
        using (var writer = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            writer.Write(markup);
            writer.Write("tail"u8);
        }
        compressed.Position = 0;
        using var stream = new GZipStream(compressed, CompressionMode.Decompress);
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("forward-segments", 100, 100);
        const string source = "views/航路/entry.rml";
        Assert.False(stream.CanSeek);

        using var document = context.LoadDocument(stream, source, markup.Length);
        Assert.Equal("飛行機", document.Title);
        Assert.Equal(source, document.SourceUrl);
        Span<byte> tail = stackalloc byte[4];
        stream.ReadExactly(tail);
        Assert.True(tail.SequenceEqual("tail"u8));

        Assert.Throws<EndOfStreamException>(() => context.LoadDocument(stream, source, 1));
        Assert.Equal(1, context.DocumentCount);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void OversizedForwardOnlyDocumentSegmentFailsAtEarlyEndOfStream()
    {
        using var compressed = new MemoryStream();
        using (var writer = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            writer.Write("<rml><body/></rml>"u8);
        compressed.Position = 0;
        using var stream = new GZipStream(compressed, CompressionMode.Decompress);
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("oversized-segment", 100, 100);

        Assert.Throws<EndOfStreamException>(() => context.LoadDocument(stream, "views/short.rml", int.MaxValue));
        Assert.Equal(0, context.DocumentCount);
        Assert.True(stream.CanRead);
        Assert.Equal(-1, stream.ReadByte());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IncompleteSeekableDocumentSegmentsLeaveTheStreamOpenAndDoNotLoadADocument(bool reportsFullLength)
    {
        const string prefix = "unused bytes";
        byte[] bytes = Encoding.UTF8.GetBytes(prefix + Markup);
        using MemoryStream stream = reportsFullLength ? new PrematureEndStream(bytes) : new MemoryStream(bytes);
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("truncated-segment", 100, 100);
        stream.Position = prefix.Length;

        Assert.Throws<ArgumentOutOfRangeException>("byteCount", () => context.LoadDocument(stream, null, 0));
        Assert.Equal(prefix.Length, stream.Position);
        Assert.Throws<EndOfStreamException>(() => context.LoadDocument(stream, null, bytes.Length - prefix.Length + 1));
        Assert.Equal(reportsFullLength ? bytes.Length : prefix.Length, stream.Position);
        Assert.Equal(0, context.DocumentCount);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void StreamFailurePreservesExceptionAndSessionRecovers()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("errors", 200, 200);
        Assert.Throws<ArgumentNullException>("stream", () => context.LoadDocument((Stream)null!));
        using var unreadable = new MemoryStream();
        unreadable.Dispose();
        Assert.Throws<ArgumentException>("stream", () => context.LoadDocument(unreadable));
        using var input = new FailingStream();
        var error = Assert.Throws<IOException>(() => context.LoadDocument(input));
        Assert.Same(input.Error, error);
        Assert.Equal(0, context.DocumentCount);
        using var doc = context.LoadDocumentFromMemory(Markup);
        Assert.Equal("飛行機", doc.Title);
    }

    [Fact]
    public void VirtualFileInterfaceOwnsItsStreamsAndResolvesStylesAndFonts()
    {
        var streams = new List<Stream>();
        var paths = new List<string>();
        var services = new SystemServices();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(services).WithFileInterface(path =>
        {
            paths.Add(path);
            Stream? stream = path switch
            {
                "views/menu.rml" => new ShortReads("""
                    <rml><head><link type="text/rcss" href="colors.rcss"/></head>
                    <body><div id="box">greeting</div></body></rml>
                    """u8.ToArray()),
                "theme/colors.rcss" => new MemoryStream("#box { display:block; width:71px; height:12px; }"u8.ToArray()),
                "ui.ttf" => File.OpenRead(Path.Combine(AppContext.BaseDirectory, "LatoLatin-Regular.ttf")),
                "error" => throw new IOException("Asset archive unavailable"),
                _ => null
            };
            if (stream is not null) streams.Add(stream);
            return stream;
        }).Build();
        using var context = ui.CreateContext("assets", 300, 240);
        ui.LoadFont("ui.ttf");
        Assert.Throws<RmlException>(() => context.LoadDocument("missing.rml"));
        Assert.Throws<IOException>(() => context.LoadDocument("error"));
        using var doc = context.LoadDocument("views/menu.rml").Show();
        context.Update();
        Assert.Contains("theme/colors.rcss", paths);
        Assert.Equal(71, doc["box"].Bounds.Width);
        Assert.Contains("こんにちは", doc["box"].InnerRml);
        Assert.All(streams, s => Assert.False(s.CanRead));
        Assert.Contains(services.Messages, m => m.Contains("missing.rml"));
        context.MouseMove(2, 2);
        context.MouseDown();
        context.MouseUp();
        Assert.True(services.ClockCalls > 0);
    }

    [Fact]
    public void VirtualResourcePathsRejectMalformedUtf16WithoutAliasingUnicode()
    {
        const string directory = "views/航路/\ufffd";
        const string malformedDirectory = "views/航路/\ud800";
        const string documentPath = directory + "/panel.rml";
        const string stylePath = directory + "/theme.rcss";
        const string relativeStylePath = directory + "/relative.rcss";
        const string scriptPath = directory + "/boot.rmlscript";
        const string memorySource = directory + "/memory.rml";
        const string sheetText = "#probe { display: block; width: 48px; }";
        const string linkedMarkup = """
            <rml><head><link type="text/rcss" href="relative.rcss"/></head>
            <body><div id="probe"/></body></rml>
            """;
        var paths = new List<string>();
        var scripts = new List<RmlDocumentScript>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            paths.Add(path);
            return path switch
            {
                documentPath => new MemoryStream(Encoding.UTF8.GetBytes(Markup)),
                stylePath or relativeStylePath => new MemoryStream(Encoding.UTF8.GetBytes(sheetText)),
                _ => null
            };
        }).WithDocumentScriptLoader(script =>
        {
            scripts.Add(script);
            return true;
        }).Build();
        using var context = ui.CreateContext("resource-path-identity", 200, 150);
        using var document = context.LoadDocumentFromMemory("<rml><body/></rml>");

        Assert.Throws<EncoderFallbackException>(() => context.LoadDocument(malformedDirectory + "/panel.rml"));
        Assert.Throws<EncoderFallbackException>(() => ui.LoadStyleSheet(malformedDirectory + "/theme.rcss"));
        Assert.Throws<EncoderFallbackException>(() => document.LoadExternalScript(malformedDirectory + "/boot.rmlscript"));
        Assert.Throws<EncoderFallbackException>(() => context.LoadDocumentFromMemory(linkedMarkup, malformedDirectory + "/memory.rml"));
        Assert.Throws<EncoderFallbackException>(() => ui.LoadStyleSheetFromMemory(sheetText, malformedDirectory + "/memory.rcss"));
        Assert.Empty(paths);
        Assert.Empty(scripts);
        Assert.Equal(1, context.DocumentCount);

        using var file = context.LoadDocument(documentPath);
        Assert.Equal(documentPath, file.SourceUrl);
        Assert.Equal("飛行機", file.Title);
        using var sheet = ui.LoadStyleSheet(stylePath);
        document.LoadExternalScript(scriptPath);
        Assert.Equal(scriptPath, Assert.Single(scripts).SourcePath);

        using var memory = context.LoadDocumentFromMemory(linkedMarkup, memorySource).Show();
        context.Update();
        Assert.Equal(memorySource, memory.SourceUrl);
        Assert.Equal(48f, memory["probe"].Bounds.Width);
        Assert.Equal([documentPath, stylePath, relativeStylePath], paths);
    }

    [Fact]
    public void FilesMemoryAndForwardOnlyStreamsLoadTheSameDocument()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sources", 300, 240);
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, Markup);
            using var file = File.OpenRead(path);
            using var compressed = new MemoryStream();
            using (var writer = new System.IO.Compression.GZipStream(compressed, System.IO.Compression.CompressionLevel.Fastest, true))
                writer.Write(Encoding.UTF8.GetBytes(Markup));
            compressed.Position = 0;
            using var reader = new System.IO.Compression.GZipStream(compressed, System.IO.Compression.CompressionMode.Decompress);
            Assert.False(reader.CanSeek);
            var bytes = Encoding.UTF8.GetBytes(Markup);
            using var disk = context.LoadDocument(new FileInfo(path));
            using var fileStream = context.LoadDocument(file);
            using var nonseekable = context.LoadDocument(reader);
            using var array = context.LoadDocumentFromMemory(bytes);
            using var memory = context.LoadDocumentFromMemory(bytes.AsMemory());
            using var span = context.LoadDocumentFromMemory(bytes.AsSpan());
            Array.Clear(bytes);
            Assert.Equal(6, context.DocumentCount);
            Assert.Equal(disk.SourceUrl.Replace('\\', '/'), fileStream.SourceUrl.Replace('\\', '/'));
            Assert.All(new[] { disk, fileStream, nonseekable, array, memory, span }, doc => Assert.Equal("飛行機", doc.Title));
            Assert.True(reader.CanRead);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void DocumentLookupFlagsOrderingAndUnloadPreserveObjectIdentity()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("stack", 400, 300);
        using var other = ui.CreateContext("other", 400, 300);
        context.DocumentsBaseTag = "body";
        Assert.Equal("body", context.DocumentsBaseTag);
        using var main = context.LoadDocumentFromMemory(Markup).Show(RmlModalFlag.Modal, RmlFocusFlag.Document, RmlScrollFlag.None);
        Assert.True(main.IsModal);
        Assert.True(main.Show(RmlModalFlag.Keep, RmlFocusFlag.Keep).IsModal);
        Assert.False(main.Show(false).IsModal);
        Assert.Same(main, context.GetDocument("main"));
        Assert.Null(context.GetDocument("absent"));
        Assert.Same(main, context.GetDocument(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.GetDocument(1));
        using var second = context.CreateDocument().Show();
        main.PullToFront().UpdateDocument();
        Assert.Same(main, context.GetDocument(1));
        main.PushToBack();
        Assert.Same(main, context.GetDocument(0));
        context.Update();
        Assert.Equal("b", main.FindNextTabElement(main["a"])?.ElementId);
        Assert.Throws<ArgumentException>(() => other.UnloadDocument(main));
        context.UnloadDocument(second);
        Assert.True(second.IsDisposed);
        var child = main["a"];
        context.UnloadAllDocuments().Update();
        Assert.True(main.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => child.Focus());
        Assert.Equal(0, context.DocumentCount);
    }

    private sealed class SystemServices : IRmlSystemInterface
    {
        public List<string> Messages { get; } = [];
        public int ClockCalls { get; private set; }
        public double? GetElapsedTime() => ++ClockCalls / 60.0;
        public bool? LogMessage(RmlLogType type, string message) { Messages.Add(message); return true; }
        public string? JoinPath(string documentPath, string path) => path == "colors.rcss" ? "theme/colors.rcss" : null;
        public (string Text, int Count)? TranslateString(string input) => input == "greeting" ? ("こんにちは", 1) : null;
    }

    private sealed class MoveStreamOnDocumentOpen(string source, Stream stream, long position) : IRmlPlugin
    {
        public RmlPluginEvents Events => RmlPluginEvents.Document;

        public void OnDocumentOpen(string contextName, string path)
        {
            if (path == source) stream.Position = position;
        }
    }

    private sealed class ShortReads(byte[] bytes) : MemoryStream(bytes)
    {
        public int ReadCount { get; private set; }
        public override int Read(Span<byte> buffer)
        {
            ReadCount++;
            return base.Read(buffer[..Math.Min(buffer.Length, 7)]);
        }

        public override void CopyTo(Stream destination, int bufferSize) =>
            throw new InvalidOperationException("Seekable input should be read directly.");
    }

    private sealed class PrematureEndStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override long Length => base.Length + 1;
    }

    private sealed class FailingStream() : MemoryStream(new byte[64])
    {
        public IOException Error { get; } = new("Short read");
        public override int Read(Span<byte> buffer) => throw Error;
    }
}
