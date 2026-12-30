using System.Numerics;
using System.Text;
using System.Text.Json;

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
    private const string RedPng = "iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAYAAACp8Z5+AAAAEklEQVR4nGP4z8DwHxkzkC4AADxAH+HggXe0AAAAAElFTkSuQmCC";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LottieExternalImagesCanUseTheManagedFileProvider(bool wholeFile)
    {
        const string animation = "views/animations/raster.json";
        const string image = "views/images/飛行機.png";
        var renderer = new TextureRecorder();
        var builder = RmlUi.CreateBuilder().WithLottie(useFileInterfaceForExternalImages: true).WithRenderer(renderer);
        var paths = new List<string>();
        byte[]? Resolve(string name)
        {
            paths.Add(name);
            return name switch
            {
                animation => LottieImage("飛行機.png", "images/./nested/../"),
                image => Convert.FromBase64String(RedPng),
                _ => null
            };
        }

        using var files = new Files(_ => throw new InvalidOperationException("Expected a whole-file read."), path =>
            Resolve(path) is { } data ? (true, data) : default);
        if (wholeFile) builder.WithFileSystem(files);
        else builder.WithFileInterface(path => Resolve(path) is { } data ? new MemoryStream(data) : null);
        using var ui = builder.Build();
        RenderLottieImage(ui, "views/animation.rml", "animations/raster.json");

        Assert.Equal([animation, image], paths);
        Assert.Contains(renderer.DrawnRedChannels, value => value >= 250);
    }

    [Fact]
    public void LottieExternalImagesRequireAnExplicitFileProvider()
    {
        Assert.Throws<InvalidOperationException>(() => RmlUi.CreateBuilder()
            .WithLottie(useFileInterfaceForExternalImages: true).Build());
    }

    [Fact]
    public void FirstLottieRegistrationDeterminesExternalImageLoadingMode()
    {
        Assert.Throws<InvalidOperationException>(() => RmlUi.CreateBuilder()
            .WithLottie(useFileInterfaceForExternalImages: true).WithLottie().Build());

        using var ui = RmlUi.CreateBuilder().WithLottie().WithLottie(useFileInterfaceForExternalImages: true).Build();
    }

    [Theory]
    [InlineData("../outside.png")]
    [InlineData("images/../../outside.png")]
    [InlineData("/outside.png")]
    [InlineData(".. /outside.png")]
    [InlineData("relative.png\0extra")]
    public void LottieExternalImagesIgnoreInvalidRelativePaths(string path)
    {
        const string animation = "views/raster.json";
        using var files = new Files(_ => null, name => name == animation ? (true, LottieImage(path)) : default);
        using var ui = RmlUi.CreateBuilder().WithFileSystem(files).WithRenderer(new TextureRecorder())
            .WithLottie(useFileInterfaceForExternalImages: true).Build();
        RenderLottieImage(ui, "views/animation.rml", "raster.json");
        Assert.Equal([animation], files.Loaded);
    }

    [Fact]
    public void LottieExternalImagesIgnoreMalformedUtf8InProviderPaths()
    {
        const string animation = "views/raster.json";
        var source = LottieImage("image.png");
        var position = source.AsSpan().IndexOf("image.png"u8);
        Assert.True(position >= 0);
        source[position] = 0xc2;

        using var files = new Files(_ => null, name => name == animation ? (true, source) : default);
        using var ui = RmlUi.CreateBuilder().WithFileSystem(files).WithRenderer(new TextureRecorder())
            .WithLottie(useFileInterfaceForExternalImages: true).Build();
        RenderLottieImage(ui, "views/animation.rml", "raster.json");

        Assert.Equal([animation], files.Loaded);
    }

    [Fact]
    public void EmbeddedLottieImagesDoNotUseTheManagedFileProvider()
    {
        const string animation = "views/raster.json";
        var renderer = new TextureRecorder();
        using var files = new Files(_ => null, name => name == animation
            ? (true, LottieImage($"data:image/png;base64,{RedPng}", embedded: 1)) : default);
        using var ui = RmlUi.CreateBuilder().WithLottie(useFileInterfaceForExternalImages: true)
            .WithFileSystem(files).WithRenderer(renderer).Build();
        RenderLottieImage(ui, "views/animation.rml", "raster.json");

        Assert.Equal([animation], files.Loaded);
        Assert.Contains(renderer.DrawnRedChannels, value => value >= 250);
    }

    [Fact]
    public void LottieOptInRoutesImagesThroughTheProviderForOnlyThatSession()
    {
        var directory = Directory.CreateTempSubdirectory();
        var png = Path.Combine(directory.FullName, "raster.png");
        try
        {
            File.WriteAllBytes(png, Convert.FromBase64String(RedPng));
            var documentPath = Path.Combine(directory.FullName, "animation.rml").Replace('\\', '/');
            var animationPath = Path.ChangeExtension(documentPath, ".json");
            using var files = new Files(_ => null, name => name == animationPath ? (true, LottieImage("raster.png")) : default);
            var virtualRenderer = new TextureRecorder();
            using (var ui = RmlUi.CreateBuilder().WithLottie(useFileInterfaceForExternalImages: true)
                .WithFileSystem(files).WithRenderer(virtualRenderer).Build())
                RenderLottieImage(ui, documentPath, "animation.json");

            Assert.Equal([animationPath, png.Replace('\\', '/')], files.Loaded);
            Assert.Equal([(byte)0], virtualRenderer.DrawnRedChannels);

            var diskRenderer = new TextureRecorder();
            using (var ui = RmlUi.CreateBuilder().WithLottie().WithFileSystem(files).WithRenderer(diskRenderer).Build())
                RenderLottieImage(ui, documentPath, "animation.json");

            Assert.Equal([animationPath, png.Replace('\\', '/'), animationPath], files.Loaded);
            Assert.Contains(diskRenderer.DrawnRedChannels, value => value >= 250);
        }
        finally
        {
            File.Delete(png);
            directory.Delete();
        }
    }

    [Fact]
    public void LottieDiskImagesStayWithinTheResourceDirectory()
    {
        var root = Directory.CreateTempSubdirectory();
        var directory = root.CreateSubdirectory("views");
        var sibling = root.CreateSubdirectory("views-other");
        var png = Path.Combine(sibling.FullName, "raster.png");
        try
        {
            File.WriteAllBytes(png, Convert.FromBase64String(RedPng));
            var documentPath = Path.Combine(directory.FullName, "animation.rml").Replace('\\', '/');
            var animationPath = Path.ChangeExtension(documentPath, ".json");
            using var files = new Files(_ => null, name => name == animationPath
                ? (true, LottieImage("../views-other/raster.png")) : default);
            var renderer = new TextureRecorder();
            using var ui = RmlUi.CreateBuilder().WithLottie().WithFileSystem(files).WithRenderer(renderer).Build();
            RenderLottieImage(ui, documentPath, "animation.json");

            Assert.Equal([animationPath], files.Loaded);
            Assert.Equal([(byte)0], renderer.DrawnRedChannels);
        }
        finally
        {
            File.Delete(png);
            sibling.Delete();
            directory.Delete();
            root.Delete();
        }
    }

    private static byte[] LottieImage(string filename, string prefix = "", int embedded = 0) => Encoding.UTF8.GetBytes($$$$"""
        {"v":"5.7.4","fr":24,"ip":0,"op":24,"w":4,"h":4,
         "assets":[{"id":"image","w":4,"h":4,"u":{{{{JsonSerializer.Serialize(prefix)}}}},"p":{{{{JsonSerializer.Serialize(filename)}}}},"e":{{{{embedded}}}}}],
         "layers":[{"ty":2,"ind":1,"refId":"image","sr":1,"ip":0,"op":24,"st":0,
         "ks":{"o":{"a":0,"k":100},"r":{"a":0,"k":0},"p":{"a":0,"k":[0,0,0]},
         "a":{"a":0,"k":[0,0,0]},"s":{"a":0,"k":[100,100,100]}}}]}
        """);

    private static void RenderLottieImage(RmlUi ui, string documentPath, string animationPath)
    {
        using var context = ui.CreateContext("raster", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>Raster</title></head><body><lottie id="image" style="display:block;width:4px;height:4px"/></body></rml>
            """, documentPath).Show();
        document["image"].SetAttribute("src", animationPath).EnsureLottieSourceLoaded();
        context.Update().Render();
    }

    [Fact]
    public void InlineSvgEditsPreserveChildXmlAndSkipExternalSourcesWithoutFileAccess()
    {
        const string red = """<rect id="飛行機" width="12" height="8" fill="#ff0000"/>""";
        const string green = """<rect width="12" height="8" fill="#00ff00"/>""";
        using var files = new Files(_ => null, _ => (true, Encoding.UTF8.GetBytes(Svg)));
        var renderer = new TextureRecorder();
        using var ui = RmlUi.CreateBuilder().WithSvg().WithFileSystem(files).WithRenderer(renderer).Build();
        using var context = ui.CreateContext("inline-svg", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><svg id="icon" xmlns="http://www.w3.org/2000/svg" width="12" height="8"/></body></rml>
            """, "views/icon.rml").Show();
        var icon = document["icon"];
        Assert.True(icon.TryGetInlineSvg(out var empty));
        Assert.Equal(string.Empty, empty);
        Assert.True(icon.TrySetInlineSvg(red));
        Assert.True(icon.TryGetInlineSvg(out var original));
        Assert.Equal(red, original);
        context.Update().Render();
        Assert.Contains((byte)255, renderer.DrawnRedChannels);

        icon.SetAttribute("src", "external.svg");
        Assert.False(icon.TryGetInlineSvg(out var external));
        Assert.Null(external);
        Assert.False(icon.TrySetInlineSvg(green));
        Assert.Equal("external.svg", icon.GetAttribute("src"));
        Assert.Equal(string.Empty, icon.InnerRml);
        icon.SetInnerRml(green);
        Assert.Empty(files.Loaded);
        Assert.Empty(files.Opened);

        icon.SetAttribute("src", "");
        Assert.True(icon.TryGetInlineSvg(out var restored));
        Assert.Equal(red, restored);
        Assert.True(icon.TrySetInlineSvg(green));
        Assert.Equal(green, icon.InnerRml);
        Assert.Equal("12", icon.GetAttribute("width"));
        context.Update().Render();
        Assert.Contains((byte)255, renderer.DrawnGreenChannels);
        Assert.Equal(red, original);
    }

    [Fact]
    public void InlineSvgRejectsLuaClosedDocumentsBeforeTheNextContextUpdate()
    {
        using var ui = RmlUi.CreateBuilder().WithSvg().WithLua().Build();
        using var context = ui.CreateContext("svg-close", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div><svg id="icon" width="12" height="8"/></div></body></rml>
            """);
        var icon = document["icon"];
        const string original = """<rect width="12" height="8"/>""";
        Assert.True(icon.TrySetInlineSvg(original));
        Assert.True(icon.TryGetInlineSvg(out _));

        ui.ExecuteLua("rmlui.contexts['svg-close'].documents[1]:Close()");
        Assert.Equal(0, context.DocumentCount);
        Assert.False(icon.TryGetInlineSvg(out var markup));
        Assert.Null(markup);
        Assert.False(icon.TrySetInlineSvg("<g/>"));
        Assert.Equal(original, icon.InnerRml);
    }

    [Fact]
    public void InlineSvgAccessChecksNativeTypeAttachmentAndLifetime()
    {
        const string child = """<circle r="2"/>""";
        using var ui = RmlUi.CreateBuilder().WithSvg().Build();
        using var context = ui.CreateContext("inline-guards", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='other'>Keep</div></body></rml>");
        var other = document["other"];
        Assert.False(other.TryGetInlineSvg(out _));
        Assert.False(other.TrySetInlineSvg(child));
        Assert.Equal("Keep", other.TextContent);
        var icon = document.CreateElement("svg");
        Assert.False(icon.TryGetInlineSvg(out _));
        Assert.False(icon.TrySetInlineSvg(child));
        document.Root.AppendChild(icon);
        Assert.True(icon.TrySetInlineSvg(child));
        Assert.Throws<ArgumentException>(() => icon.TrySetInlineSvg("bad\0xml"));
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => icon.TryGetInlineSvg(out _));
        Assert.Throws<ObjectDisposedException>(() => icon.TrySetInlineSvg(child));
    }

    [Fact]
    public void EagerSourceLoadingRejectsLuaClosedDocumentsBeforeUpdateWithoutFileAccess()
    {
        using var files = new Files(_ => null, _ => default);
        using var ui = RmlUi.CreateBuilder().WithSvg().WithLottie().WithLua().WithFileSystem(files).Build();
        using var context = ui.CreateContext("asset-close", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div><svg id="icon"/><lottie id="animation"/></div></body></rml>
            """, "views/assets.rml");
        var icon = document["icon"].SetAttribute("src", "closed.svg");
        var animation = document["animation"].SetAttribute("src", "closed.json");

        ui.ExecuteLua("rmlui.contexts['asset-close'].documents[1]:Close()");
        Assert.Equal(0, context.DocumentCount);
        Assert.False(icon.TryEnsureSvgSourceLoaded());
        Assert.False(animation.TryEnsureLottieSourceLoaded());
        Assert.Throws<InvalidOperationException>(() => icon.EnsureSvgSourceLoaded());
        Assert.Throws<InvalidOperationException>(() => animation.EnsureLottieSourceLoaded());
        Assert.Empty(files.Loaded);
        Assert.Empty(files.Opened);
    }

    [Fact]
    public void EagerSourceLoadingUsesBothExtensionsBeforeLayoutAndDoesNotReloadCurrentSources()
    {
        using var files = new Files(_ => throw new InvalidOperationException("Unexpected stream open."), path => path switch
        {
            "views/eager.svg" => (true, Encoding.UTF8.GetBytes(Svg)),
            "views/eager.json" => (true, Encoding.UTF8.GetBytes(Lottie)),
            _ => default
        });
        using var ui = RmlUi.CreateBuilder().WithSvg().WithLottie().WithFileSystem(files).Build();
        using var context = ui.CreateContext("eager-assets", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>Eager assets</title></head><body>
                <svg id="icon"/><lottie id="animation"/>
            </body></rml>
            """, "views/eager.rml");
        var icon = document["icon"].SetAttribute("src", "eager.svg");
        var animation = document["animation"].SetAttribute("src", "eager.json");

        Assert.Empty(files.Loaded);
        Assert.False(icon.TryEnsureLottieSourceLoaded());
        Assert.False(animation.TryEnsureSvgSourceLoaded());
        Assert.Empty(files.Loaded);
        Assert.True(icon.TryEnsureSvgSourceLoaded());
        Assert.True(animation.TryEnsureLottieSourceLoaded());
        Assert.Same(icon, icon.EnsureSvgSourceLoaded().EnsureSvgSourceLoaded());
        Assert.Same(animation, animation.EnsureLottieSourceLoaded().EnsureLottieSourceLoaded());
        Assert.Equal(["views/eager.svg", "views/eager.json"], files.Loaded);
        Assert.True(icon.TryGetIntrinsicDimensions(out var svgDimensions, out _));
        Assert.Equal(new Vector2(13, 9), svgDimensions);
        Assert.True(animation.TryGetIntrinsicDimensions(out var animationDimensions, out _));
        Assert.Equal(new Vector2(16, 16), animationDimensions);
    }

    [Fact]
    public void ReassigningLottieSourceReloadsChangedBytesAtTheSamePath()
    {
        const string path = "views/reload-animation.json";
        var source = Lottie;
        using var files = new Files(_ => null, name => name == path ? (true, Encoding.UTF8.GetBytes(source)) : default);
        using var ui = RmlUi.CreateBuilder().WithLottie().WithFileSystem(files).Build();
        using var context = ui.CreateContext("reload-animation", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>Animation</title></head><body><lottie id="animation"/></body></rml>
            """, "views/animation.rml");
        var animation = document["animation"].SetAttribute("src", "reload-animation.json").EnsureLottieSourceLoaded();
        Assert.True(animation.TryGetIntrinsicDimensions(out var original, out _));
        Assert.Equal(new Vector2(16, 16), original);

        source = Lottie.Replace("\"w\":16", "\"w\":23", StringComparison.Ordinal);
        animation.EnsureLottieSourceLoaded();
        Assert.True(animation.TryGetIntrinsicDimensions(out var current, out _));
        Assert.Equal(original, current);
        Assert.Equal([path], files.Loaded);

        animation.SetAttribute("src", "reload-animation.json").EnsureLottieSourceLoaded();
        Assert.Equal([path, path], files.Loaded);
        Assert.True(animation.TryGetIntrinsicDimensions(out var reloaded, out _));
        Assert.Equal(new Vector2(23, 16), reloaded);
        animation.EnsureLottieSourceLoaded();
        Assert.Equal([path, path], files.Loaded);
    }

    [Fact]
    public void LottieLoadsFromDifferentFileSystemsAtTheSamePath()
    {
        const string path = "views/shared-animation.json";
        var other = Lottie.Replace("\"w\":16", "\"w\":23", StringComparison.Ordinal);
        Assert.Equal(new Vector2(16, 16), LoadDimensions(Lottie));
        Assert.Equal(new Vector2(23, 16), LoadDimensions(other));

        static Vector2 LoadDimensions(string source)
        {
            using var files = new Files(_ => null, name => name == path ? (true, Encoding.UTF8.GetBytes(source)) : default);
            using var ui = RmlUi.CreateBuilder().WithLottie().WithFileSystem(files).Build();
            using var context = ui.CreateContext("shared-animation", 100, 100);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><title>Animation</title></head><body><lottie id="animation"/></body></rml>
                """, "views/animation.rml");
            var animation = document["animation"].SetAttribute("src", "shared-animation.json").EnsureLottieSourceLoaded();
            Assert.True(animation.TryGetIntrinsicDimensions(out var dimensions, out _));
            animation.EnsureLottieSourceLoaded();
            Assert.Equal([path], files.Loaded);
            return dimensions;
        }
    }

    [Fact]
    public void EagerSourceLoadingRequiresTheRegisteredNativeTypeAndALiveDocument()
    {
        using var ui = RmlUi.CreateBuilder().WithSvg().WithLottie().Build();
        using var context = ui.CreateContext("wrong-native-type", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><svg id='svg'/><lottie id='lottie'/></body></rml>");
        var icon = document["svg"];
        var animation = document["lottie"];
        Assert.Throws<InvalidOperationException>(() => icon.EnsureLottieSourceLoaded());
        Assert.Throws<InvalidOperationException>(() => animation.EnsureSvgSourceLoaded());
        var detached = document.CreateElement("svg");
        Assert.False(detached.TryEnsureSvgSourceLoaded());
        Assert.Throws<InvalidOperationException>(() => detached.EnsureSvgSourceLoaded());
        document.Root.AppendChild(detached);
        Assert.True(detached.TryEnsureSvgSourceLoaded());
        Assert.Same(detached, detached.EnsureSvgSourceLoaded());
        document.Close();
        Assert.Throws<ObjectDisposedException>(() => icon.TryEnsureSvgSourceLoaded());
        Assert.Throws<ObjectDisposedException>(() => animation.TryEnsureLottieSourceLoaded());
        Assert.Throws<ObjectDisposedException>(() => icon.EnsureSvgSourceLoaded());
        Assert.Throws<ObjectDisposedException>(() => animation.EnsureLottieSourceLoaded());
    }

    [Fact]
    public void EagerSourceLoadingRejectsTheExtensionWhenItsPluginIsDisabled()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("extension-disabled", 100, 100);
        using var document = context.LoadDocumentFromMemory("<rml><body><svg id='svg'/><lottie id='lottie'/></body></rml>");
        Assert.False(document["svg"].TryEnsureSvgSourceLoaded());
        Assert.False(document["lottie"].TryEnsureLottieSourceLoaded());
        Assert.Contains("not enabled", Assert.Throws<InvalidOperationException>(() => document["svg"].EnsureSvgSourceLoaded()).Message);
        Assert.False(document["svg"].TryGetInlineSvg(out _));
        Assert.False(document["svg"].TrySetInlineSvg("<g/>"));
        Assert.Contains("not enabled", Assert.Throws<InvalidOperationException>(() => document["lottie"].EnsureLottieSourceLoaded()).Message);
    }

    [Fact]
    public void EagerSourceLoadingPreservesResolverExceptionsAndCanLoadANewSource()
    {
        var failure = new IOException("Virtual file read failed.");
        using var files = new Files(_ => null, path => path is "views/error.svg" or "views/retry.svg"
            ? throw failure : (true, Encoding.UTF8.GetBytes(Svg)));
        using var ui = RmlUi.CreateBuilder().WithSvg().WithFileSystem(files).Build();
        using var context = ui.CreateContext("recover-eager-assets", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>Eager assets</title></head><body><svg id="icon"/></body></rml>
            """, "views/eager.rml");
        var icon = document["icon"].SetAttribute("src", "error.svg");

        Assert.Same(failure, Assert.Throws<IOException>(() => icon.EnsureSvgSourceLoaded()));
        icon.SetAttribute("src", "retry.svg");
        Assert.Same(failure, Assert.Throws<IOException>(() => icon.TryEnsureSvgSourceLoaded()));
        icon.SetAttribute("src", "valid.svg").EnsureSvgSourceLoaded();
        Assert.Equal(["views/error.svg", "views/retry.svg", "views/valid.svg"], files.Loaded);
    }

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
