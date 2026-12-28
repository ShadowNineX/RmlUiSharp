namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class StreamSourceIsolationTests
{
    public enum Loader { Document, Xml, StyleSheet, Factory }

    [Theory]
    [InlineData(Loader.Document)]
    [InlineData(Loader.Xml)]
    [InlineData(Loader.StyleSheet)]
    [InlineData(Loader.Factory)]
    public void VirtualFileNameCannotReenterOrDisposeTheOwningSession(Loader loader)
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("source-isolation", 100, 100);
        using var parent = context.LoadDocumentFromMemory("<rml><body><div id='root'/></body></rml>");
        var root = parent["root"];
        var parser = ui.CreateXmlParser();
        using var stream = new CallbackFileStream();
        stream.Write(loader switch
        {
            Loader.Document => "<rml><head><title>Source</title></head><body/></rml>"u8,
            Loader.Xml => "<root/>"u8,
            Loader.StyleSheet => "div { width: 42px; }"u8,
            Loader.Factory => "<div/>"u8,
            _ => throw new ArgumentOutOfRangeException(nameof(loader))
        });

        var attempts = 0;
        stream.GetName = () =>
        {
            attempts++;
            Assert.Throws<InvalidOperationException>(ui.Dispose);
            Assert.Throws<InvalidOperationException>(() => context.Update());
            return "views/source.rml";
        };
        Load("views/source.rml", sourceUrl: null);
        Assert.Equal(1, attempts);
        Assert.Equal("div", root.TagName);

        var failure = new IOException("virtual file name failed");
        stream.GetName = () => throw failure;
        Assert.Same(failure, Assert.Throws<IOException>(() => Load("unused.rml", sourceUrl: null)));
        Load("override/source.rml", sourceUrl: "override/source.rml");
        Assert.True(stream.CanRead);
        context.Update();

        void Load(string expectedSource, string? sourceUrl)
        {
            stream.Position = 0;
            switch (loader)
            {
                case Loader.Document:
                    using (var loaded = context.LoadDocument(stream, sourceUrl))
                    {
                        Assert.Equal("Source", loaded.Title);
                        Assert.Equal(expectedSource, loaded.SourceUrl);
                    }
                    break;
                case Loader.Xml:
                    var seen = new List<RmlXmlEvent>();
                    Assert.True(parser.Parse(stream, seen.Add, sourceUrl).IsComplete);
                    Assert.NotEmpty(seen);
                    Assert.All(seen, entry => Assert.Equal(expectedSource, entry.Location.SourceUrl));
                    break;
                case Loader.StyleSheet:
                    using (ui.LoadStyleSheet(stream, sourceUrl)) { }
                    break;
                case Loader.Factory:
                    Assert.True(root.InstanceElementStream(stream, sourceUrl));
                    break;
            }
        }
    }

    private sealed class CallbackFileStream() : FileStream(
        Path.Combine(Path.GetTempPath(), $"rml-source-{Guid.NewGuid():N}.tmp"),
        FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose)
    {
        public Func<string> GetName { get; set; } = () => throw new InvalidOperationException("Set the source callback first.");
        public override string Name => GetName();
    }
}
