using System.Numerics;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class ExtensionTests
{
    [Fact]
    public void FactoryLookupsKeepSvgAndSameNameManagedEffectsInSeparateSlots()
    {
        const string name = "svg";
        RmlEffectSpecification svg;
        RmlStyleProperty svgSource;
        using (var ui = RmlUi.CreateBuilder().WithSvg().Build())
        {
            Assert.True(ui.HasElementInstancer(name));
            Assert.Null(ui.GetFilterSpecification(name));
            Assert.Null(ui.GetFontEffectSpecification(name));
            svg = Assert.IsType<RmlEffectSpecification>(ui.GetDecoratorSpecification(name));
            byte sourceId = Assert.IsType<byte>(svg.GetPropertyId("source"));

            Assert.Throws<RmlException>(() => ui.ReplaceElementInstancer(name, _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterDecoratorInstancer(name, [new("tint", "red", "color")], _ => null));
            Assert.Throws<RmlException>(() => ui.ReplaceDecoratorInstancer(name, _ => null));
            ui.RegisterFilterInstancer(name, [new("radius", "2px", "length")], _ => null);
            ui.RegisterFontEffectInstancer(name, [new("offset", "5px", "length")], _ => null);

            var filter = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification(name));
            var font = Assert.IsType<RmlEffectSpecification>(ui.GetFontEffectSpecification(name));
            Assert.Equal(new RmlNumericValue(2, RmlUnit.Px), filter.GetDefaultValue("radius")?.NumericValue);
            Assert.Equal(new RmlNumericValue(5, RmlUnit.Px), font.GetDefaultValue("offset")?.NumericValue);
            Assert.Null(filter.GetPropertyId("offset"));
            Assert.Null(font.GetPropertyId("radius"));
            Assert.Null(svg.GetPropertyId("radius"));
            Assert.Null(svg.GetPropertyId("offset"));
            Assert.True(svg.TryParsePropertyDeclaration("source", "assets/icon.svg", out var declaration));
            svgSource = declaration[sourceId];
        }

        Assert.Equal("assets/icon.svg", svgSource.Value);
        using var fresh = RmlUi.Create();
        Assert.False(fresh.HasElementInstancer(name));
        Assert.Null(fresh.GetDecoratorSpecification(name));
        Assert.Null(fresh.GetFilterSpecification(name));
        Assert.Null(fresh.GetFontEffectSpecification(name));
        fresh.RegisterDecoratorInstancer(name, [new("tint", "red", "color")], _ => null);
        var managed = Assert.IsType<RmlEffectSpecification>(fresh.GetDecoratorSpecification(name));
        Assert.Equal(new RmlColor(255, 0, 0), managed.GetDefaultValue("tint")?.Value);
        Assert.Null(managed.GetPropertyId("source"));
        Assert.Throws<ObjectDisposedException>(() => svg.GetPropertyId("source"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LuaEventCodeRunsOnlyWhenRegistered(bool enable)
    {
        var builder = RmlUi.CreateBuilder();
        if (enable) builder.WithLua().WithLua();
        using var ui = builder.Build();
        using var context = ui.CreateContext("example", 200, 200);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><title>unmodified</title></head>
            <body><button id="run" onclick="document.title = 'updated'"/></body></rml>
            """).Show();
        document["run"].Click();
        Assert.Equal(enable ? "updated" : "unmodified", document.Title);
    }

    [Fact]
    public void AllPluginsCanCoexistAndInlineSvgProducesRedPixels()
    {
        var renderer = new Pixels();
        using var ui = RmlUi.CreateBuilder().WithSvg().WithLottie().WithLua().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("svg", 200, 200);
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><svg xmlns="http://www.w3.org/2000/svg" width="32" height="32">
              <rect x="0" y="0" width="32" height="32" fill="#ff0000" />
            </svg></body></rml>
            """).Show();
        context.Update().Render();
        Assert.True(renderer.Red, renderer.Sample);
        Assert.True(renderer.Drawn);
    }

    [Fact]
    public void LottieGeneratesAnAtlasForAnAnimationFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                {"v":"5.7.4","fr":24,"ip":0,"op":24,"w":32,"h":32,"layers":[
                 {"ty":1,"ind":1,"ip":0,"op":24,"st":0,"sw":32,"sh":32,"sc":"#ff0000",
                  "ks":{"o":{"a":0,"k":100},"r":{"a":0,"k":0},"p":{"a":0,"k":[0,0,0]},
                  "a":{"a":0,"k":[0,0,0]},"s":{"a":0,"k":[100,100,100]}}}]}
                """);
            var renderer = new Pixels();
            using var ui = RmlUi.CreateBuilder().WithLottie().WithRenderer(renderer).WithSystemInterface(renderer).Build();
            using var context = ui.CreateContext("lottie", 100, 100);
            using var document = context.LoadDocumentFromMemory($"""
                <rml><head><title>Animation</title></head><body><lottie src="{Path.GetFileName(path)}" style="display:block;width:32px;height:32px"/></body></rml>
                """, Path.ChangeExtension(path, "rml").Replace('\\', '/')).Show();
            context.Update().Render();
            Assert.True(renderer.Drawn, string.Join("\n", renderer.Diagnostics));
            Assert.True(renderer.Red, renderer.Sample);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class Pixels : IRmlRenderer, IRmlSystemInterface
    {
        public List<string> Diagnostics { get; } = [];
        public bool? LogMessage(RmlLogType type, string message) { Diagnostics.Add(message); return true; }
        public string? Sample { get; private set; }
        public bool Red { get; private set; }
        public bool Drawn { get; private set; }
        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            Sample = $"{width}x{height}, first RGBA {Convert.ToHexString(pixels[..4])}, center {Convert.ToHexString(pixels.Slice(4 * (width * (height / 2) + width / 2), 4))}";
            Red |= pixels.IndexOf([(byte)255, (byte)0, (byte)0, (byte)255]) >= 0;
            return 7;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
            Drawn |= texture == 7 && !vertices.IsEmpty && !indices.IsEmpty;
    }
}
