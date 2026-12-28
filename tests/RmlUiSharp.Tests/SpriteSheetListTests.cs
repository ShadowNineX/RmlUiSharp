using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class SpriteSheetListTests
{
    [Fact]
    public void ListOwnsItsDefinitionsAndMergeOverwritesOnlyMatchingNames()
    {
        var source = new[] { new RmlSpriteDefinition("Pilot", new(1, 2, 12, 8)) };
        var list = new RmlSpriteSheetList().Reserve(4, 8)
            .AddSpriteSheet("base", "atlas.tga", "views/base.rcss", 12, 1, source);
        source[0] = new("Changed", new(0, 0, 1, 1));
        var captured = Assert.IsType<RmlSprite>(list.GetSprite("Pilot"));
        Assert.Null(list.GetSprite("pilot"));
        Assert.Null(list.GetSprite("Changed"));

        var overlay = new RmlSpriteSheetList().AddSpriteSheet("overlay", "second.tga", "views/overlay.rcss", 3, 0.5f,
            [new("Pilot", new(3, 4, 8, 8)), new("pilot", new(0, 0, 4, 6))]);
        Assert.Same(list, list.Merge(overlay));
        Assert.Equal(2, list.SpriteSheetCount);
        Assert.Equal(2, list.SpriteCount);
        Assert.Equal("overlay", list.GetSprite("Pilot")!.SheetName);
        Assert.Equal("overlay", list.GetSprite("pilot")!.SheetName);
        Assert.Equal("base", captured.SheetName);
        Assert.Equal(new RmlBounds(1, 2, 12, 8), captured.Rectangle);

        overlay.AddSpriteSheet("late", "later.tga", "views/later.rcss", 4, 1, [new("Pilot", new(0, 0, 2, 2))]);
        list.Merge(list);
        Assert.Equal(2, list.SpriteSheetCount);
        Assert.Equal("overlay", list.GetSprite("Pilot")!.SheetName);
        Assert.Equal("late", overlay.GetSprite("Pilot")!.SheetName);
    }

    [Fact]
    public void AuthoredSheetsResolveTheWinningAtlasRelativeToItsDeclarationOnEachRenderer()
    {
        var list = new RmlSpriteSheetList()
            .AddSpriteSheet("original", "old.tga", "themes/first/base.rcss", 14, 1,
                [new("pilot", new(0, 0, 4, 4)), new("only-first", new(0, 0, 4, 4))])
            .Merge(new RmlSpriteSheetList()
                .AddSpriteSheet("updated", "atlas strip.tga", "themes/second/overlay.rcss", 31, 0.5f,
                    [new("pilot", new(8, 4, 16, 8))]));
        var firstRenderer = new AtlasRenderer(21);
        var secondRenderer = new AtlasRenderer(52);
        var lookedUp = new List<RmlDecoratorSprite>();

        using (var ui = RmlUi.CreateBuilder().WithRenderer(firstRenderer).Build())
        {
            ui.RegisterDecoratorInstancerWithResources("sprite-probe", [new("sprite", "pilot", "string")], context =>
            {
                var name = Assert.IsType<string>(context.Properties["sprite"].Value);
                var sprite = Assert.IsType<RmlDecoratorSprite>(context.GetSprite(name));
                lookedUp.Add(sprite);
                return new ProbeDecorator(sprite.Texture);
            });
            using var spriteSheet = list.BuildStyleSheet(ui);
            using var rules = ui.LoadStyleSheetFromMemory("#box { width: 16px; height: 8px; decorator: sprite-probe(pilot); }", "styles/rules.rcss");
            using var combined = rules.Combine(spriteSheet);
            using var primary = ui.CreateContext("native-atlas", 64, 64);
            using var alternate = ui.CreateContext("alternate-atlas", 64, 64, secondRenderer);
            using var first = primary.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>", "views/first.rml")
                .SetStyleSheetContainer(combined).Show();
            using var second = alternate.LoadDocumentFromMemory("<rml><body><div id='box'/></body></rml>", "views/second.rml")
                .SetStyleSheetContainer(combined).Show();
            combined.Dispose();
            spriteSheet.Dispose();
            primary.Update().Render();
            alternate.Update().Render();
            primary.Render();

            var compiled = Assert.IsAssignableFrom<RmlStyleSheet>(first.GetStyleSheet());
            Assert.Equal(list.GetSprite("pilot"), compiled.GetSprite("pilot"));
            Assert.Equal(list.GetSprite("only-first"), compiled.GetSprite("only-first"));
            Assert.Equal(2, lookedUp.Count);
            Assert.All(lookedUp, match => Assert.Equal(list.GetSprite("pilot"), match.Sprite));
            Assert.Equal("themes/second/atlas strip.tga", Assert.Single(firstRenderer.Sources));
            Assert.Equal("themes/second/atlas strip.tga", Assert.Single(secondRenderer.Sources));
            Assert.Equal(new nuint[] { 21, 21 }, firstRenderer.Draws);
            Assert.Equal((nuint)52, Assert.Single(secondRenderer.Draws));
        }

        Assert.Equal((nuint)21, Assert.Single(firstRenderer.Releases));
        Assert.Equal((nuint)52, Assert.Single(secondRenderer.Releases));
        Assert.Equal("updated", lookedUp[0].Sprite.SheetName);
    }

    [Fact]
    public void InvalidDefinitionsLeaveTheManagedListUnchanged()
    {
        var list = new RmlSpriteSheetList();
        using var ui = RmlUi.Create();
        Assert.Throws<InvalidOperationException>(() => list.BuildStyleSheet(ui));
        Assert.Throws<ArgumentException>(() => list.AddSpriteSheet("open{", "atlas.tga", "sheet.rcss", 1, 1, []));
        Assert.Throws<ArgumentException>(() => list.AddSpriteSheet("sheet", "atlas/*hidden.tga", "sheet.rcss", 1, 1, []));
        Assert.Throws<ArgumentException>(() => list.AddSpriteSheet("sheet", "atlas.tga", "sheet.rcss", 1, 1, []));
        Assert.Throws<ArgumentException>(() => list.AddSpriteSheet("sheet", "atlas.tga", "sheet.rcss", 1, 1,
            [new("valid", new(0, 0, 1, 1)), new("src", new(0, 0, 1, 1))]));
        Assert.Throws<ArgumentException>(() => list.AddSpriteSheet("sheet", "atlas.tga", "sheet.rcss", 1, 1,
            [new("invalid", new(float.MaxValue, 0, float.MaxValue, 1))]));
        Assert.Throws<ArgumentOutOfRangeException>(() => list.AddSpriteSheet("sheet", "atlas.tga", "sheet.rcss", 1, 0.01f, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => list.AddSpriteSheet("sheet", "atlas.tga", "sheet.rcss", 1, float.MaxValue,
            [new("valid", new(0, 0, 1, 1))]));
        Assert.Equal(0, list.SpriteSheetCount);
        Assert.Equal(0, list.SpriteCount);
    }

    private sealed class ProbeDecorator(RmlDecoratorTexture texture) : IRmlCustomDecorator
    {
        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            var mesh = RmlMeshUtilities.GenerateQuad(Vector2.Zero, context.Size, new(255, 255, 255));
            context.AddMeshWithTexture(mesh.Vertices, mesh.Indices, texture);
        }
    }

    private sealed class AtlasRenderer(nuint texture) : IRmlRenderer
    {
        internal List<string> Sources { get; } = [];
        internal List<nuint> Draws { get; } = [];
        internal List<nuint> Releases { get; } = [];

        public RmlTexture LoadTexture(string source)
        {
            Sources.Add(source);
            return new(texture, 32, 16);
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
            Draws.Add(texture);

        public void ReleaseTexture(nuint handle) => Releases.Add(handle);
    }
}
