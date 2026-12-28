using System.Numerics;
using System.Text;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class FileSystemTests
{
    private const string Svg = """
        <svg xmlns="http://www.w3.org/2000/svg" width="13" height="9"><rect width="13" height="9" fill="#ff0000"/></svg>
        """;
    private const string Lottie = """
        {"v":"5.7.4","fr":24,"ip":0,"op":24,"w":16,"h":16,"layers":[
         {"ty":1,"ind":1,"ip":0,"op":24,"w":16,"h":16,"sw":16,"sh":16,"sc":"#00ff00",
          "ks":{"o":{"a":0,"k":100},"r":{"a":0,"k":0},"p":{"a":0,"k":[0,0,0]},
          "a":{"a":0,"k":[0,0,0]},"s":{"a":0,"k":[100,100,100]}}}]}
        """;

    [Fact]
    public void DocumentUsesAnOwnedStreamAndBothExtensionsUseWholeFileBytes()
    {
        const string prefix = "offset ";
        const string suffix = " trailing";
        var svgBytes = Encoding.UTF8.GetBytes(prefix + Svg + suffix);
        var documentStream = new TrackedStream("""
            <rml><head><title>Asset browser</title></head><body>
              <svg src="飛行機.svg"/><lottie src="gear.json" style="display:block;width:16px;height:16px"/>
            </body></rml>
            """);
        using var files = new Files(path => path == "views/panel.rml" ? documentStream : null, path => path switch
        {
            "views/飛行機.svg" => (true, svgBytes.AsMemory(prefix.Length, svgBytes.Length - prefix.Length - suffix.Length)),
            "views/gear.json" => (true, Encoding.UTF8.GetBytes(Lottie)),
            _ => default
        });
        var renderer = new TextureRecorder();
        using (var ui = RmlUi.CreateBuilder().WithSvg().WithLottie().WithRenderer(renderer).WithFileSystem(files).Build())
        {
            Assert.Same(files, ui.FileSystem);
            using var context = ui.CreateContext("assets", 100, 100);
            using var document = context.LoadDocument("views/panel.rml").Show();
            context.Update().Render();

            Assert.Equal("Asset browser", document.Title);
            Assert.Equal("views/panel.rml", Assert.Single(files.Opened));
            Assert.Contains("views/飛行機.svg", files.Loaded);
            Assert.Contains("views/gear.json", files.Loaded);
            Assert.Contains((byte)255, renderer.DrawnRedChannels);
            Assert.Contains((byte)255, renderer.DrawnGreenChannels);
            Assert.Equal(1, documentStream.DisposeCount);
        }
        Assert.Equal(1, documentStream.DisposeCount);
        Assert.False(files.IsDisposed);
    }

    [Fact]
    public void MissingAndEmptyFilesHaveDistinctOutcomesAndNeverFallBackToOpen()
    {
        using var files = new Files(_ => throw new InvalidOperationException("Unexpected stream open."), path =>
            path == "views/empty.svg" ? (true, ReadOnlyMemory<byte>.Empty) : (false, Encoding.UTF8.GetBytes(Svg)));
        var renderer = new TextureRecorder();
        using var ui = RmlUi.CreateBuilder().WithSvg().WithRenderer(renderer).WithSystemInterface(renderer).WithFileSystem(files).Build();
        using var context = ui.CreateContext("assets", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>Assets</title></head><body><svg src="empty.svg"/><svg src="missing.svg"/></body></rml>
            """, "views/panel.rml").Show();
        context.Update().Render();

        Assert.Equal("views/panel.rml", document.SourceUrl);
        Assert.Empty(files.Opened);
        Assert.Contains("views/empty.svg", files.Loaded);
        Assert.Contains("views/missing.svg", files.Loaded);
        Assert.Contains(renderer.Diagnostics, message => message.Contains("Could not load SVG data for item views/empty.svg", StringComparison.Ordinal));
        Assert.Contains(renderer.Diagnostics, message => message.Contains("Could not load SVG file views/missing.svg", StringComparison.Ordinal));
        Assert.Empty(renderer.DrawnRedChannels);
        Assert.Empty(renderer.DrawnGreenChannels);
    }

    [Fact]
    public void FailingWholeFileCallbackPreservesOriginalErrorAndAllowsAnotherLoad()
    {
        var original = new IOException("Asset archive is unavailable.");
        using var files = new Files(_ => null, path => path == "views/error.svg" ? throw original : (true, Encoding.UTF8.GetBytes(Svg)));
        var renderer = new TextureRecorder();
        using var ui = RmlUi.CreateBuilder().WithSvg().WithRenderer(renderer).WithFileSystem(files).Build();
        using var context = ui.CreateContext("assets", 100, 100);

        var actual = Assert.Throws<IOException>(() => RenderSvg(context, "error.svg"));
        Assert.Same(original, actual);
        RenderSvg(context, "valid.svg");
        Assert.Contains((byte)255, renderer.DrawnRedChannels);
    }

    [Fact]
    public void WholeFileCallbackUsesTheNativeReentryGuard()
    {
        RmlUi? owner = null;
        using var files = new Files(_ => null, _ =>
        {
            owner!.GetContext("assets");
            return default;
        });
        using var ui = RmlUi.CreateBuilder().WithSvg().WithRenderer(new TextureRecorder()).WithFileSystem(files).Build();
        owner = ui;
        using var context = ui.CreateContext("assets", 100, 100);

        var error = Assert.Throws<InvalidOperationException>(() => RenderSvg(context, "guard.svg"));
        Assert.Equal("Do not re-enter RmlUi from a native callback.", error.Message);
        Assert.Same(context, ui.GetContext("assets"));
    }

    [Fact]
    public void OpenerRegistrationReplacesTheProviderAndKeepsTheNativeFallback()
    {
        using var unused = new Files(_ => throw new InvalidOperationException("Stale opener."), _ => throw new InvalidOperationException("Stale loader."));
        var asset = new TrackedStream(Svg);
        var renderer = new TextureRecorder();
        using var ui = RmlUi.CreateBuilder().WithSvg().WithRenderer(renderer).WithFileSystem(unused)
            .WithFileInterface(path => path == "views/icon.svg" ? asset : null).Build();
        using var context = ui.CreateContext("assets", 100, 100);
        RenderSvg(context, "icon.svg");

        Assert.Null(ui.FileSystem);
        Assert.Empty(unused.Opened);
        Assert.Empty(unused.Loaded);
        Assert.Equal(1, asset.DisposeCount);
        Assert.Contains((byte)255, renderer.DrawnRedChannels);
    }

    private static void RenderSvg(RmlContext context, string fileName)
    {
        using var document = context.LoadDocumentFromMemory($"""
            <rml><head><title>Assets</title></head><body><svg src="{fileName}"/></body></rml>
            """, "views/panel.rml").Show();
        context.Update().Render();
    }

    private sealed class Files(Func<string, Stream?> open, Func<string, (bool Found, ReadOnlyMemory<byte> Contents)> load) : IRmlFileInterface, IDisposable
    {
        public List<string> Opened { get; } = [];
        public List<string> Loaded { get; } = [];
        public bool IsDisposed { get; private set; }

        public Stream? OpenFile(string path)
        {
            Opened.Add(path);
            return open(path);
        }

        public bool TryLoadFile(string path, out ReadOnlyMemory<byte> contents)
        {
            Loaded.Add(path);
            var result = load(path);
            contents = result.Contents;
            return result.Found;
        }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class TrackedStream(string text) : MemoryStream(Encoding.UTF8.GetBytes(text))
    {
        public int DisposeCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }
    }

    private sealed class TextureRecorder : IRmlRenderer, IRmlSystemInterface
    {
        private readonly Dictionary<nuint, (byte Red, byte Green)> _textures = [];
        private nuint _nextTexture;
        public List<byte> DrawnRedChannels { get; } = [];
        public List<byte> DrawnGreenChannels { get; } = [];
        public List<string> Diagnostics { get; } = [];

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            var index = 4 * (width * (height / 2) + width / 2);
            var handle = ++_nextTexture;
            _textures.Add(handle, (pixels[index], pixels[index + 1]));
            return handle;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (!_textures.TryGetValue(texture, out var color)) return;
            DrawnRedChannels.Add(color.Red);
            DrawnGreenChannels.Add(color.Green);
        }

        public void ReleaseTexture(nuint texture) => _textures.Remove(texture);

        public bool? LogMessage(RmlLogType type, string message)
        {
            Diagnostics.Add(message);
            return true;
        }
    }
}
