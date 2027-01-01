using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DecoratorResourceTests
{
    private const string DocumentMarkup = "<rml><body><div id='box'/></body></rml>";
    private const string DecoratorRule = "#box { width: 16px; height: 8px; decorator: custom-image(cover.tga); }";
    private const string DecoratorSource = "themes/panel/controls.rcss";
    private const string CoverSource = "themes/panel/cover.tga";
    private const string AtlasSource = "themes/icons/atlas.tga";

    [Fact]
    public void TexturesAndSpritesLoadFromTheirDeclaringStylesheetsAndRenderAsRetainedMeshes()
    {
        var renderer = new ResourceRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RmlDecoratorSprite? captured = null;
        Quad? decorator = null;
        ui.RegisterDecoratorInstancerWithResources("custom-image", [new("source", "cover.tga", "string")], context =>
        {
            var cover = Assert.IsType<RmlDecoratorTexture>(context.GetTexture(Assert.IsType<string>(context.Properties["source"].Value)));
            Assert.Equal(16, cover.Width);
            Assert.Equal(16, cover.Height);
            Assert.Null(context.GetSprite("absent"));
            captured = Assert.IsType<RmlDecoratorSprite>(context.GetSprite("pilot"));
            decorator = new(cover, captured);
            return decorator;
        });
        using var rules = ui.LoadStyleSheetFromMemory(DecoratorRule, DecoratorSource);
        using var sprites = ui.LoadStyleSheetFromMemory("""
            @spritesheet inventory {
                src: atlas.tga;
                pilot: 8px 4px 16px 8px;
                resolution: 2x;
            }
            """, "themes/icons/sprites.rcss");
        using var sheet = rules.Combine(sprites);
        using var context = ui.CreateContext("resources", 64, 64);
        using var document = context.LoadDocumentFromMemory(DocumentMarkup, "views/game.rml").SetStyleSheetContainer(sheet).Show();
        context.Update().Render();

        Assert.Equal(new[] { CoverSource, AtlasSource }, renderer.Loaded);
        var sprite = Assert.IsType<RmlDecoratorSprite>(captured);
        Assert.Equal("inventory", sprite.Sprite.SheetName);
        Assert.Equal("atlas.tga", sprite.Sprite.ImageSource);
        Assert.Equal("themes/icons/sprites.rcss", sprite.Sprite.DefinitionSource);
        Assert.Equal(new RmlBounds(8, 4, 16, 8), sprite.Sprite.Rectangle);
        Assert.Equal(.5f, sprite.Sprite.DisplayScale, 5);
        Assert.Equal(32, sprite.Texture.Width);
        Assert.Equal(16, sprite.Texture.Height);
        Assert.Equal((nuint)51, renderer.Draws[0].Texture);
        Assert.Equal((nuint)52, renderer.Draws[1].Texture);
        Assert.Equal(new Vector2(.25f, .25f), renderer.Draws[1].FirstUv);
        Assert.Equal(new Vector2(.75f, .75f), renderer.Draws[1].LastUv);
        var quad = Assert.IsType<Quad>(decorator);
        Assert.Equal(1, quad.Generates);

        renderer.Draws.Clear();
        context.Render();
        Assert.Equal(new nuint[] { 51, 52 }, renderer.Draws.Select(draw => draw.Texture));
        Assert.Equal(2, renderer.Loaded.Count);
        Assert.Equal(1, quad.Generates);
    }

    [Fact]
    public void SpriteMetadataIsOwnedAndAvailableWhenItsAtlasCannotLoad()
    {
        var renderer = new ResourceRenderer();
        RmlSprite? metadata = null;
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            ui.RegisterDecoratorInstancerWithResources("custom-image", [new("source", "cover.tga", "string")], resources =>
            {
                var previousLoads = renderer.Loaded.Count;
                Assert.Null(resources.GetSpriteMetadata("absent"));
                metadata = Assert.IsType<RmlSprite>(resources.GetSpriteMetadata("pilot"));
                Assert.Equal(previousLoads, renderer.Loaded.Count);
                Assert.Null(resources.GetSprite("pilot"));
                Assert.Equal(metadata, resources.GetSpriteMetadata("pilot"));
                return new Quad(Assert.IsType<RmlDecoratorTexture>(resources.GetTexture("cover.tga")));
            });
            using var rules = ui.LoadStyleSheetFromMemory(DecoratorRule, DecoratorSource);
            using var sprites = ui.LoadStyleSheetFromMemory("""
                @spritesheet inventory {
                    src: unavailable.tga;
                    pilot: 8px 4px 16px 8px;
                    resolution: 2x;
                }
                """, "themes/icons/sprites.rcss");
            using var sheet = rules.Combine(sprites);
            using var context = ui.CreateContext("sprite-metadata", 64, 64);
            using var document = context.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(sheet).Show();
            context.Update().Render();

            Assert.Equal(new[] { "themes/icons/unavailable.tga", CoverSource }, renderer.Loaded);
            Assert.Equal((nuint)51, Assert.Single(renderer.Draws).Texture);
        }

        var sprite = Assert.IsType<RmlSprite>(metadata);
        Assert.Equal("inventory", sprite.SheetName);
        Assert.Equal("unavailable.tga", sprite.ImageSource);
        Assert.Equal("themes/icons/sprites.rcss", sprite.DefinitionSource);
        Assert.True(sprite.DefinitionLineNumber > 0);
        Assert.Equal(.5f, sprite.DisplayScale);
        Assert.Equal(new RmlBounds(8, 4, 16, 8), sprite.Rectangle);
    }

    [Fact]
    public void FactoryManagerMatchesItsContextAndSharesTheNativeFileCache()
    {
        var renderer = new ResourceRenderer();
        var alternateRenderer = new ResourceRenderer(90, 32);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var first = ui.CreateContext("factory-manager-first", 64, 64);
        using var second = ui.CreateContext("factory-manager-second", 64, 64, alternateRenderer);
        var firstManager = first.GetRenderManager();
        var secondManager = second.GetRenderManager();
        var source = new RmlTextureSource("cover.tga", DecoratorSource);
        var observed = new List<(RmlRenderManagerIdentity Identity, int Width, int Height)>();

        Assert.Equal((16, 16), source.GetTexture(firstManager).GetDimensions());
        ui.RegisterDecoratorInstancerWithResources("custom-image", [new("source", "cover.tga", "string")], context =>
        {
            var manager = context.GetRenderManager();
            var (width, height) = manager.GetTextureDimensions(source);
            observed.Add((manager.Identity, width, height));
            return new Quad(Assert.IsType<RmlDecoratorTexture>(context.GetTexture("cover.tga")));
        });

        using var firstSheet = ui.LoadStyleSheetFromMemory(DecoratorRule, DecoratorSource);
        using var secondSheet = ui.LoadStyleSheetFromMemory(DecoratorRule, DecoratorSource);
        using var firstDocument = first.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(firstSheet).Show();
        using var secondDocument = second.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(secondSheet).Show();
        first.Update().Render();
        second.Update().Render();

        Assert.Equal([(firstManager.Identity, 16, 16), (secondManager.Identity, 32, 16)], observed);
        Assert.NotEqual(firstManager.Identity, secondManager.Identity);
        Assert.Equal(CoverSource, Assert.Single(renderer.Loaded));
        Assert.Equal(CoverSource, Assert.Single(alternateRenderer.Loaded));
        Assert.Equal((32, 16), source.GetTexture(secondManager).GetDimensions());
        Assert.Single(alternateRenderer.Loaded);
    }

    [Fact]
    public void TextureCannotBeSubmittedByADifferentFactoryInvocation()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new ResourceRenderer()).Build();
        RmlDecoratorTexture? first = null;
        ui.RegisterDecoratorInstancerWithResources("custom-image", [new("source", "cover.tga", "string")], context =>
        {
            first ??= Assert.IsType<RmlDecoratorTexture>(context.GetTexture("cover.tga"));
            return new Quad(first);
        });
        using var context = ui.CreateContext("instances", 64, 64);
        using var firstSheet = ui.LoadStyleSheetFromMemory(DecoratorRule, DecoratorSource);
        using var firstDocument = context.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(firstSheet).Show();
        context.Update().Render();

        using var secondSheet = ui.LoadStyleSheetFromMemory(DecoratorRule, "themes/second.rcss");
        using var secondDocument = context.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(secondSheet).Show();
        var error = Assert.Throws<ArgumentException>(() => context.Update().Render());
        Assert.Equal("texture", error.ParamName);
    }

    [Fact]
    public void DirectRendererTextureSourcesBypassStylesheetPathJoining()
    {
        var renderer = new ResourceRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterDecoratorInstancerWithResources("custom-image", [new("source", "cover.tga", "string")],
            context => new Quad(Assert.IsType<RmlDecoratorTexture>(context.GetTexture("?direct"))));
        using var sheet = ui.LoadStyleSheetFromMemory(DecoratorRule, DecoratorSource);
        using var context = ui.CreateContext("direct-resource", 64, 64);
        using var document = context.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(sheet).Show();
        context.Update().Render();
        Assert.Equal("?direct", Assert.Single(renderer.Loaded));
        Assert.Equal((nuint)53, Assert.Single(renderer.Draws).Texture);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CachedDecoratorResolvesTexturesAndDimensionsForEachRenderManager(bool releaseFirstManager)
    {
        var firstRenderer = new ResourceRenderer();
        var otherRenderer = new ResourceRenderer(90, 32);
        var sizes = new List<Vector2>();
        var paths = new ResourcePaths();
        using var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).WithSystemInterface(paths).Build();
        ui.RegisterDecoratorInstancerWithResources("custom-image", [new("source", "cover.tga", "string")],
            context => new Quad(Assert.IsType<RmlDecoratorTexture>(context.GetTexture("cover.tga")), onTextureSize: sizes.Add));
        using var sheet = ui.LoadStyleSheetFromMemory(DecoratorRule, DecoratorSource);
        using var primary = ui.CreateContext("primary", 64, 64);
        using var primaryDocument = primary.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(sheet).Show();
        primary.Update().Render();
        Assert.Single(firstRenderer.Draws);

        if (releaseFirstManager)
        {
            primaryDocument.Dispose();
            primary.Dispose();
            ui.ReleaseRenderManagers();
            Assert.Equal((nuint)51, Assert.Single(firstRenderer.Released));
        }

        using var alternate = ui.CreateContext("alternate", 64, 64, otherRenderer);
        using var alternateDocument = alternate.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(sheet).Show();
        alternate.Update().Render();
        Assert.Equal(CoverSource, Assert.Single(otherRenderer.Loaded));
        Assert.Equal((nuint)141, Assert.Single(otherRenderer.Draws).Texture);
        Assert.Equal(new[] { new Vector2(16, 16), new Vector2(32, 16) }, sizes);
        Assert.All(paths.TextureBases, source => Assert.Equal(DecoratorSource, source));
        Assert.NotEmpty(paths.TextureBases);
    }

    [Fact]
    public void BuiltInImageDecoratorUsesEachRendererWhenSharingAStyleSheet()
    {
        var firstRenderer = new ResourceRenderer();
        var secondRenderer = new ResourceRenderer(90, 32);
        using var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).Build();
        using var sheet = ui.LoadStyleSheetFromMemory(
            "#box { display: block; width: 16px; height: 8px; decorator: image(cover.tga); }", DecoratorSource);
        using var first = ui.CreateContext("first-image", 64, 64);
        using var second = ui.CreateContext("second-image", 64, 64, secondRenderer);
        using var firstDocument = first.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(sheet).Show();
        using var secondDocument = second.LoadDocumentFromMemory(DocumentMarkup).SetStyleSheetContainer(sheet).Show();

        first.Update().Render();
        second.Update().Render();
        first.Render();
        Assert.Equal(CoverSource, Assert.Single(firstRenderer.Loaded));
        Assert.Equal(CoverSource, Assert.Single(secondRenderer.Loaded));
        Assert.Equal(new nuint[] { 51, 51 }, firstRenderer.Draws.Select(draw => draw.Texture));
        Assert.Equal((nuint)141, Assert.Single(secondRenderer.Draws).Texture);
    }

    private sealed class Quad(RmlDecoratorTexture texture, RmlDecoratorSprite? sprite = null, Action<Vector2>? onTextureSize = null) : IRmlCustomDecorator
    {
        public int Generates { get; private set; }

        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            Generates++;
            if (onTextureSize is not null) onTextureSize(context.GetTextureSize(texture));
            AddQuad(context, texture, Vector2.Zero, Vector2.One);
            if (sprite is null) return;
            var rect = sprite.Sprite.Rectangle;
            var atlas = sprite.Texture;
            var dimensions = context.GetTextureSize(atlas);
            AddQuad(context, atlas, new Vector2(rect.X, rect.Y) / dimensions,
                new Vector2(rect.X + rect.Width, rect.Y + rect.Height) / dimensions);
        }

        private static void AddQuad(RmlDecoratorGeometryContext context, RmlDecoratorTexture image, Vector2 min, Vector2 max)
        {
            var white = new RmlColor(255, 255, 255);
            context.AddMeshWithTexture([new(Vector2.Zero, white, min), new(new(context.Size.X, 0), white, new(max.X, min.Y)),
                new(context.Size, white, max), new(new(0, context.Size.Y), white, new(min.X, max.Y))], [0, 1, 2, 0, 2, 3], image);
        }
    }

    private sealed class ResourcePaths : IRmlSystemInterface
    {
        public List<string> TextureBases { get; } = [];

        public string? JoinPath(string documentPath, string path)
        {
            if (path == "cover.tga") TextureBases.Add(documentPath);
            return null;
        }
    }

    private sealed class ResourceRenderer(nuint handleOffset = 0, int coverWidth = 16) : IRmlRenderer
    {
        public List<string> Loaded { get; } = [];
        public List<nuint> Released { get; } = [];
        public List<(nuint Texture, Vector2 FirstUv, Vector2 LastUv)> Draws { get; } = [];
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures;

        public RmlTexture LoadTexture(string source)
        {
            Loaded.Add(source);
            return source switch
            {
                CoverSource => new(handleOffset + 51, coverWidth, 16),
                AtlasSource => new(handleOffset + 52, 32, 16),
                "?direct" => new(handleOffset + 53, 8, 8),
                _ => default
            };
        }

        public void ReleaseTexture(nuint handle) => Released.Add(handle);

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (texture != 0) Draws.Add((texture, vertices[0].TexCoord, vertices[2].TexCoord));
        }
    }
}
