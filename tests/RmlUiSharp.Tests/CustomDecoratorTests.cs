namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CustomDecoratorTests
{
    private sealed class Quad(RmlColor color) : IRmlCustomDecorator
    {
        public int Generates { get; private set; }
        public int Releases { get; private set; }
        public RmlBoxArea Area { get; private set; }
        public void GenerateGeometry(RmlDecoratorGeometryContext context)
        {
            Generates++;
            Area = context.Area;
            context.AddMesh([new(new(0, 0), color), new(new(context.Size.X, 0), color),
                new(context.Size, color), new(new(0, context.Size.Y), color)], [0, 1, 2, 0, 2, 3]);
        }
        public void OnRelease() => Releases++;
    }

    [Fact]
    public void RegistrationIsAtomicAndSessionScoped()
    {
        using (var ui = RmlUi.Create())
        {
            Assert.Throws<RmlException>(() => ui.RegisterDecoratorInstancer("custom-quad", [new("tint", "notacolor", "color")], _ => new Quad(default)));
            Assert.Null(ui.GetDecoratorSpecification("custom-quad"));
            ui.RegisterDecoratorInstancer("custom-quad", [new("tint", "red", "color"), new("amount", "2", "number")], _ => new Quad(default));
            var spec = Assert.IsType<RmlEffectSpecification>(ui.GetDecoratorSpecification("custom-quad"));
            Assert.Equal(RmlUnit.Color, spec.GetDefaultValue("tint")!.Unit);
            Assert.True(spec.TryParsePropertyDeclaration("decorator", "blue 5", out var parsed));
            Assert.Equal(new RmlColor(0, 0, 255), parsed[spec.GetPropertyId("tint")!.Value].Value);
            Assert.Equal(5f, parsed[spec.GetPropertyId("amount")!.Value].NumericValue.Number);
            Assert.Throws<RmlException>(() => ui.RegisterDecoratorInstancer("custom-quad", [new("tint", "red", "color")], _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterDecoratorInstancer("ninepatch", [new("tint", "red", "color")], _ => null));
            Assert.Throws<RmlException>(() => ui.ReplaceDecoratorInstancer("ninepatch", _ => null));
            Assert.Throws<RmlException>(() => ui.ReplaceDecoratorInstancerWithResources("custom-quad", _ => null));
            Assert.Throws<RmlException>(() => ui.ReplaceDecoratorInstancer("unknown-decorator", _ => null));
            Assert.Throws<ArgumentNullException>(() => ui.ReplaceDecoratorInstancer("custom-quad", null!));
            Assert.Same(ui, ui.ReplaceDecoratorInstancer("custom-quad", _ => new Quad(default)));
        }
        using var next = RmlUi.Create();
        Assert.Null(next.GetDecoratorSpecification("custom-quad"));
        Assert.Throws<RmlException>(() => next.ReplaceDecoratorInstancer("custom-quad", _ => null));
    }

    [Fact]
    public void DecoratorFactoryGetsParsedPropertiesAndNativeLifetime()
    {
        var quads = new List<Quad>();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(new TestRenderer()).Build())
        {
            ui.RegisterDecoratorInstancer("custom-quad", [new("tint", "red", "color")], values =>
            {
                var quad = new Quad(Assert.IsType<RmlColor>(values["tint"].Value));
                quads.Add(quad);
                return quad;
            });
            using var context = ui.CreateContext("custom-decorator", 64, 64);
            using var doc = context.LoadDocumentFromMemory("""
                <rml><head><style>body { margin: 0; } #box { width: 10px; height: 8px; padding: 2px;
                decorator: custom-quad(blue) content-box; }</style></head><body><div id="box"/></body></rml>
                """).Show();
            context.Update().Render();
            var quad = Assert.Single(quads);
            Assert.True(quad.Generates > 0);
            Assert.Equal(RmlBoxArea.Content, quad.Area);
            var prior = quad.Generates;
            context.Render();
            Assert.Equal(prior, quad.Generates);
        }
        Assert.All(quads, quad => Assert.Equal(1, quad.Releases));
    }

    private sealed class TestRenderer : IRmlRenderer
    {
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, System.Numerics.Vector2 translation, nuint texture) { }
    }
}
