using System.Text;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StyleReloadTests
{
    [Fact]
    public void ReloadReopensDocumentAndStylesWithoutReplacingTheLiveDom()
    {
        string documentSource = Document(10, "original", "before");
        string stylesheet = "#box { display:block; width:21px; }";
        var opened = new List<string>();
        var streams = new List<PrefixedStream>();
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            opened.Add(path);
            string? contents = path switch
            {
                "views/menu.rml" => documentSource,
                "views/theme.rcss" => stylesheet,
                _ => null
            };
            if (contents is null) return null;
            var stream = new PrefixedStream(contents);
            streams.Add(stream);
            return stream;
        }).Build();
        using var context = ui.CreateContext("reload-styles", 200, 150);
        using var document = context.LoadDocument("views/menu.rml").Show();
        context.Update();
        var box = document["box"];
        Assert.Equal(21, box.Bounds.Width);
        Assert.Equal(10, box.Bounds.Height);
        Assert.Equal("original", document.Title);
        Assert.Contains("before", box.InnerRml);

        documentSource = Document(24, "replacement title", "replacement body");
        stylesheet = "#box { display:block; width:63px; }";
        context.Update();
        Assert.Equal(21, box.Bounds.Width);
        Assert.Same(document, document.ReloadStyles());
        context.Update();
        Assert.Equal(63, box.Bounds.Width);
        Assert.Equal(24, box.Bounds.Height);
        Assert.Equal("original", document.Title);
        Assert.Contains("before", box.InnerRml);
        Assert.DoesNotContain("replacement body", box.InnerRml);

        stylesheet = "#box { display:block; width:41px; }";
        document.ReloadStyles();
        context.Update();
        Assert.Equal(41, box.Bounds.Width);
        Assert.Equal(24, box.Bounds.Height);
        Assert.Equal(3, opened.Count(path => path == "views/menu.rml"));
        Assert.Equal(3, opened.Count(path => path == "views/theme.rcss"));
        Assert.All(streams, stream =>
        {
            Assert.True(stream.Disposed);
            Assert.True(stream.BytesRead > 0);
        });
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => document.ReloadStyles());
    }

    [Fact]
    public void ReloadOfUnavailableSourceKeepsExistingStyleAndReportsWarning()
    {
        var diagnostics = new Diagnostics();
        var paths = new List<string>();
        using var ui = RmlUi.CreateBuilder().WithSystemInterface(diagnostics).WithFileInterface(path =>
        {
            paths.Add(path);
            return null;
        }).Build();
        using var context = ui.CreateContext("missing-reload", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#box { display:block; width:31px; height:12px; }</style></head>
            <body><div id="box"></div></body></rml>
            """, "views/missing.rml").Show();
        context.Update();
        Assert.Equal(31, document["box"].Bounds.Width);
        Assert.Same(document, document.ReloadStyles());
        context.Update();
        Assert.Equal(31, document["box"].Bounds.Width);
        Assert.Contains("views/missing.rml", paths);
        Assert.Contains(diagnostics.Messages, message => message.Contains("reload style sheet", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ReloadPropagatesFileCallbackFailureAndCanRecover()
    {
        bool fail = false;
        string stylesheet = "#box { display:block; width:17px; }";
        var error = new IOException("Document source unavailable");
        using var ui = RmlUi.CreateBuilder().WithFileInterface(path =>
        {
            if (path == "views/menu.rml")
            {
                if (fail) throw error;
                return new PrefixedStream(Document(12, "title", "contents"));
            }
            return path == "views/theme.rcss" ? new PrefixedStream(stylesheet) : null;
        }).Build();
        using var context = ui.CreateContext("reload-recovery", 100, 100);
        using var document = context.LoadDocument("views/menu.rml").Show();
        context.Update();
        Assert.Equal(17, document["box"].Bounds.Width);
        fail = true;
        Assert.Same(error, Assert.Throws<IOException>(() => document.ReloadStyles()));
        context.Update();
        Assert.Equal(17, document["box"].Bounds.Width);
        fail = false;
        stylesheet = "#box { display:block; width:48px; }";
        document.ReloadStyles();
        context.Update();
        Assert.Equal(48, document["box"].Bounds.Width);
    }

    private static string Document(int height, string title, string body) => $$"""
        <rml><head><title>{{title}}</title><link type="text/rcss" href="theme.rcss" />
        <style>#box { height:{{height}}px; }</style></head><body><div id="box">{{body}}</div></body></rml>
        """;

    private sealed class Diagnostics : IRmlSystemInterface
    {
        public List<string> Messages { get; } = [];
        public bool? LogMessage(RmlLogType type, string message) { Messages.Add(message); return true; }
    }

    // Exercise the file bridge's logical stream start and ownership with real native document and stylesheet reads.
    private sealed class PrefixedStream : MemoryStream
    {
        private const int PrefixLength = 6;
        public PrefixedStream(string contents) : base(Encoding.UTF8.GetBytes("prefix" + contents)) => Position = PrefixLength;
        public bool Disposed { get; private set; }
        public int BytesRead { get; private set; }
        public override int Read(Span<byte> buffer)
        {
            int count = base.Read(buffer[..Math.Min(buffer.Length, 7)]);
            BytesRead += count;
            return count;
        }
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }
}
