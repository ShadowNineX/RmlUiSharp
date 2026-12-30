using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RenderManagerTests
{
    [Fact]
    public void ViewportTracksTheLastContextToResizeOrRenderOnTheSharedManager()
    {
        var renderer = new TextureRenderer(41, 16);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var first = ui.CreateContext("viewport-first", 80, 60);
        var firstManager = first.GetRenderManager();
        Assert.Equal((80, 60), firstManager.GetViewport());

        using var sibling = ui.CreateContext("viewport-sibling", 120, 90, renderer);
        using var alternate = ui.CreateContext("viewport-alternate", 200, 150, new TextureRenderer(42, 32));
        var siblingManager = sibling.GetRenderManager();
        var alternateManager = alternate.GetRenderManager();
        Assert.Equal((120, 90), firstManager.GetViewport());
        Assert.Equal((120, 90), siblingManager.GetViewport());
        Assert.Equal((80, 60), first.Dimensions);
        Assert.Equal((200, 150), alternateManager.GetViewport());

        first.Resize(80, 60).Update();
        Assert.Equal((120, 90), firstManager.GetViewport());
        first.Render();
        Assert.Equal((80, 60), siblingManager.GetViewport());

        sibling.Resize(140, 110);
        Assert.Equal((140, 110), firstManager.GetViewport());
        alternate.Resize(300, 180).Update().Render();
        Assert.Equal((300, 180), alternateManager.GetViewport());
        Assert.Equal((140, 110), siblingManager.GetViewport());

        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => firstManager.GetViewport());
        Assert.Equal((140, 110), siblingManager.GetViewport());
    }

    [Fact]
    public void ContextsWithTheSameRendererShareAFileCache()
    {
        var renderer = new TextureRenderer(41, 16);
        var alternateRenderer = new TextureRenderer(42, 32);
        var paths = new Paths();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(paths).Build();
        using var first = ui.CreateContext("first-manager", 80, 60);
        using var sibling = ui.CreateContext("sibling-manager", 80, 60, renderer);
        using var alternate = ui.CreateContext("alternate-manager", 80, 60, alternateRenderer);
        var firstManager = first.GetRenderManager();
        var siblingManager = sibling.GetRenderManager();
        var alternateManager = alternate.GetRenderManager();
        var source = new RmlTextureSource("atlas.tga", "views/theme.rcss");

        Assert.Same(renderer, firstManager.Renderer);
        Assert.Same(alternateRenderer, alternateManager.Renderer);
        Assert.True(firstManager.SharesResourcesWith(siblingManager));
        Assert.False(firstManager.SharesResourcesWith(alternateManager));
        Assert.False(firstManager.SharesResourcesWith(null));

        var firstView = source.GetTexture(firstManager);
        var siblingView = siblingManager.GetTexture(source);
        Assert.Same(firstManager, firstView.Manager);
        Assert.Same(source, firstView.Source);
        Assert.Empty(renderer.Loads);
        Assert.Equal(("views/theme.rcss", "atlas.tga"), Assert.Single(paths.Requests));

        Assert.Equal((16, 8), firstView.GetDimensions());
        Assert.Equal((16, 8), siblingView.GetDimensions());
        Assert.Equal((32, 8), source.GetTexture(alternateManager).GetDimensions());
        Assert.Equal("theme-cache/atlas.tga", Assert.Single(renderer.Loads));
        Assert.Equal("theme-cache/atlas.tga", Assert.Single(alternateRenderer.Loads));
        Assert.Equal(2, paths.Requests.Count);

        Assert.True(ui.ReleaseTexture("theme-cache/atlas.tga", renderer));
        Assert.Equal((nuint)41, Assert.Single(renderer.Releases));
        Assert.Empty(alternateRenderer.Releases);
        first.Dispose();
        Assert.True(firstManager.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => firstView.GetDimensions());
        ui.ReleaseRenderManagers();
        Assert.Equal((16, 8), siblingView.GetDimensions());
        Assert.Equal(2, renderer.Loads.Count);
        Assert.Equal(2, paths.Requests.Count);
    }

    [Fact]
    public void FileTextureViewsCompareNativeCacheEntriesWithoutUploading()
    {
        var renderer = new TextureRenderer(41, 16);
        var alternateRenderer = new TextureRenderer(41, 32);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(new TextureAliases()).Build();
        using var first = ui.CreateContext("texture-first", 80, 60);
        using var sibling = ui.CreateContext("texture-sibling", 80, 60, renderer);
        using var alternate = ui.CreateContext("texture-alternate", 80, 60, alternateRenderer);
        var source = new RmlTextureSource("atlas.tga", "themes/panel.rcss");
        var firstView = source.GetTexture(first.GetRenderManager());
        var siblingManager = sibling.GetRenderManager();
        var alias = siblingManager.GetTexture(new("../themes/atlas.tga", "views/main.rml"));
        var otherRelative = siblingManager.GetTexture(new("atlas.tga", "other/panel.rcss"));
        var otherRenderer = source.GetTexture(alternate.GetRenderManager());

        Assert.True(firstView.SharesTextureWith(alias));
        Assert.True(alias.SharesTextureWith(firstView));
        Assert.False(firstView.SharesTextureWith(otherRelative));
        Assert.False(firstView.SharesTextureWith(otherRenderer));
        Assert.Empty(renderer.Loads);
        Assert.Empty(alternateRenderer.Loads);

        const string resolvedPath = "themes/atlas.tga";
        Assert.Equal((16, 8), firstView.GetDimensions());
        Assert.Equal(resolvedPath, Assert.Single(renderer.Loads));
        Assert.True(ui.ReleaseTexture(resolvedPath, renderer));
        Assert.True(firstView.SharesTextureWith(alias));
        Assert.Single(renderer.Loads);
        Assert.Equal((16, 8), alias.GetDimensions());
        Assert.Equal([resolvedPath, resolvedPath], renderer.Loads);
        ui.ReleaseTextures(renderer);
        Assert.True(alias.SharesTextureWith(firstView));

        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => firstView.SharesTextureWith(alias));
        Assert.Throws<ObjectDisposedException>(() => alias.SharesTextureWith(firstView));
        Assert.False(alias.SharesTextureWith(otherRelative));
    }

    [Fact]
    public void ThrowingPathResolverLeavesTextureUnresolvedUntilRetry()
    {
        var renderer = new TextureRenderer(41, 16);
        var error = new InvalidOperationException("path resolver failed");
        var paths = new Paths(error);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(paths).Build();
        using var context = ui.CreateContext("retry-manager", 80, 60);
        var manager = context.GetRenderManager();
        var source = new RmlTextureSource("atlas.tga", "views/theme.rcss");

        Assert.Same(error, Assert.Throws<InvalidOperationException>(() => source.GetTexture(manager)));
        Assert.Empty(ui.GetTextureSourceList());
        Assert.Empty(renderer.Loads);

        Assert.Equal((16, 8), source.GetTexture(manager).GetDimensions());
        Assert.Equal((16, 8), source.GetTexture(manager).GetDimensions());
        Assert.Equal("theme-cache/atlas.tga", Assert.Single(renderer.Loads));
        Assert.Equal(2, paths.Requests.Count);
    }

    [Fact]
    public void ElementManagerFollowsNativeAttachment()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("element-manager", 80, 60);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='parent'/></body></rml>").Show();
        var manager = context.GetRenderManager();
        var parent = document["parent"];
        var detached = document.CreateElement("span");
        Assert.True(manager.SharesResourcesWith(parent.GetRenderManager()));
        Assert.Null(detached.GetRenderManager());

        var attached = parent.AppendChild(detached);
        Assert.True(manager.SharesResourcesWith(attached.GetRenderManager()));
        Assert.Null(parent.RemoveChild(attached).GetRenderManager());
    }

    [Fact]
    public void RetiredManagerNeverAliasesARecreatedContextOrSession()
    {
        var renderer = new TextureRenderer(41, 16);
        var source = new RmlTextureSource("?direct");
        RmlRenderManager oldManager;
        RmlRenderManager replacement;
        RmlTextureView replacementTexture;
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            var context = ui.CreateContext("reused-manager", 80, 60);
            oldManager = context.GetRenderManager();
            Assert.Equal((16, 8), oldManager.GetTexture(source).GetDimensions());
            context.Dispose();
            ui.ReleaseRenderManagers();
            Assert.Equal((nuint)41, Assert.Single(renderer.Releases));

            var nextContext = ui.CreateContext("reused-manager", 80, 60);
            replacement = nextContext.GetRenderManager();
            Assert.False(oldManager.SharesResourcesWith(replacement));
            Assert.Throws<ObjectDisposedException>(() => oldManager.GetTexture(source));
            replacementTexture = replacement.GetTexture(source);
            Assert.Equal((16, 8), replacementTexture.GetDimensions());
            Assert.Equal(["?direct", "?direct"], renderer.Loads);
        }
        Assert.True(replacement.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => replacementTexture.GetDimensions());

        using var next = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var third = next.CreateContext("reused-manager", 80, 60);
        Assert.False(oldManager.SharesResourcesWith(third.GetRenderManager()));
        Assert.Equal((16, 8), source.GetTexture(third.GetRenderManager()).GetDimensions());
    }

    private sealed class TextureRenderer(nuint handle, int width) : IRmlRenderer
    {
        public List<string> Loads { get; } = [];
        public List<nuint> Releases { get; } = [];

        public RmlTexture LoadTexture(string source)
        {
            Loads.Add(source);
            return new(handle, width, 8);
        }

        public void ReleaseTexture(nuint texture) => Releases.Add(texture);
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }

    private sealed class TextureAliases : IRmlSystemInterface
    {
        public string? JoinPath(string documentPath, string path) => (documentPath, path) switch
        {
            ("themes/panel.rcss", "atlas.tga") or ("views/main.rml", "../themes/atlas.tga") => "themes/atlas.tga",
            ("other/panel.rcss", "atlas.tga") => "other/atlas.tga",
            _ => null
        };
    }

    private sealed class Paths(Exception? firstFailure = null) : IRmlSystemInterface
    {
        public List<(string Document, string Source)> Requests { get; } = [];
        public string? JoinPath(string documentPath, string path)
        {
            if (path != "atlas.tga") return null;
            Requests.Add((documentPath, path));
            if (Requests.Count == 1 && firstFailure is not null) throw firstFailure;
            return "theme-cache/atlas.tga";
        }
    }
}
