using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StyleSheetContainerTests
{
    private const string Document = "<rml><body><div id='box'/></body></rml>";
    private const string BaseSheet = "#box { display:block; width:20px; height:10px; }";

    [Fact]
    public void CombineAndMergePreserveCascadeAndDocumentOwnsAnIndependentCopy()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("sheet-cascade", 200, 100);
        using var document = context.LoadDocumentFromMemory(Document).Show();
        Assert.Null(document.GetStyleSheetContainer());
        using var baseSheet = ui.LoadStyleSheetFromMemory(BaseSheet);
        using var overrideSheet = ui.LoadStyleSheetFromMemory("#box { width:45px; }");
        Assert.Null(baseSheet.GetCompiledStyleSheet());
        using var combined = baseSheet.Combine(overrideSheet);
        Assert.NotSame(baseSheet, combined);
        Assert.Same(document, document.SetStyleSheetContainer(combined));
        context.Update();
        Assert.Equal(45, document["box"].Bounds.Width);
        Assert.Equal(10, document["box"].Bounds.Height);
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
    public void VirtualFilesAndDiskFilesLoadAndCacheCanBeCleared()
    {
        int opens = 0;
        var streams = new List<MemoryStream>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            if (path != "virtual.rcss") return null;
            opens++;
            var stream = new MemoryStream(Encoding.UTF8.GetBytes(BaseSheet));
            streams.Add(stream);
            return stream;
        }).Build();
        using var context = ui.CreateContext("sheet-files", 100, 100);
        using var first = ui.LoadStyleSheet("virtual.rcss");
        Assert.True(opens > 0);
        Assert.All(streams, s => Assert.False(s.CanRead));
        Assert.Same(ui, ui.ClearStyleSheetCache());
        using var second = ui.LoadStyleSheet("virtual.rcss");
        Assert.True(opens >= 2);
        using var document = context.LoadDocumentFromMemory(Document).Show();
        document.SetStyleSheetContainer(first);
        context.Update();
        Assert.Equal(20, document["box"].Bounds.Width);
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
