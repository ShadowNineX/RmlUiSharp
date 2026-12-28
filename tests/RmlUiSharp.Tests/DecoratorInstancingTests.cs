namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class DecoratorInstancingTests
{
    [Fact]
    public void NamedDecoratorsWarmTheNativeCacheWithoutPainting()
    {
        var created = new List<CountingDecorator>();
        using var ui = RmlUi.CreateBuilder().WithRenderer(new Renderer()).Build();
        ui.RegisterDecoratorInstancer("counted-quad", [new("tint", "red", "color")], properties =>
        {
            Assert.Equal(new RmlColor(0, 0, 255, 255), Assert.IsType<RmlColor>(properties["tint"].Value));
            var decorator = new CountingDecorator();
            created.Add(decorator);
            return decorator;
        });
        using var context = ui.CreateContext("decorator-warmup", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
            @decorator badge : counted-quad { tint: blue; }
            #box { width:20px; height:15px; }
            </style></head><body><div id="box"/></body></rml>
            """, "ui/warmup.rml").Show();
        context.Update();
        var box = document["box"];
        Assert.True(ui.TryParseProperty(RmlPropertyId.Decorator, "badge content-box", out var declaration));
        using (declaration)
        {
            Assert.Equal(1, box.InstanceDecorators(declaration));
            Assert.Equal(1, box.InstanceDecorators(declaration));
            var instance = Assert.Single(created);
            Assert.Equal(0, instance.GeometryCalls);

            box.SetStyle(declaration);
            context.Update().Render();
            Assert.Same(instance, Assert.Single(created));
            Assert.True(instance.GeometryCalls > 0);
        }
    }

    [Fact]
    public void EmptyAndUnresolvedListsReturnZeroAndUnrelatedPropertiesAreRejected()
    {
        using var ui = RmlUi.CreateBuilder().WithRenderer(new Renderer()).Build();
        using var context = ui.CreateContext("decorator-rejection", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>#box { width:20px; }</style></head><body><div id="box"/></body></rml>
            """).Show();
        context.Update();
        var box = document["box"];
        Assert.True(ui.TryParseProperty(RmlPropertyId.MaskImage, "none", out var empty));
        Assert.True(ui.TryParseProperty(RmlPropertyId.Decorator, "unknown-decorator-rule", out var missing));
        Assert.True(ui.TryParseProperty(RmlPropertyId.Width, "20px", out var width));
        using (empty)
        using (missing)
        using (width)
        {
            Assert.Equal(0, box.InstanceDecorators(empty));
            Assert.Equal(0, box.InstanceDecorators(missing));
            Assert.Throws<ArgumentException>(() => box.InstanceDecorators(width));
        }
        Assert.Throws<ObjectDisposedException>(() => box.InstanceDecorators(empty));
    }

    private sealed class CountingDecorator : IRmlCustomDecorator
    {
        public int GeometryCalls { get; private set; }

        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            GeometryCalls++;
            var color = new RmlColor(0, 0, 255, 255);
            context.AddMesh([new(new(0, 0), color), new(new(1, 0), color), new(new(0, 1), color)], [0, 1, 2]);
        }
    }

    private sealed class Renderer : IRmlRenderer
    {
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
            System.Numerics.Vector2 translation, nuint texture) { }
    }
}
