using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class VariantDecorationTests
{
    [Theory]
    [InlineData("rgb(2147483648, -2147483649, 12.75)", 255, 0, 12, 255)]
    [InlineData("rgb(999999999999999999999999, -999999999999999999999999, 255)", 255, 0, 255, 255)]
    [InlineData("rgba(1e1000%, -1e1000%, 50%, 50%)", 255, 0, 127, 127)]
    [InlineData("hsl(0, 100%, 50%)", 255, 0, 0, 255)]
    [InlineData("hsla(0, 0%, 50%, 1e1000)", 127, 127, 127, 255)]
    [InlineData("lab(0 0 0 / 1e1000)", 0, 0, 0, 255)]
    [InlineData("oklab(0 0 0 / -1e1000)", 0, 0, 0, 0)]
    public void RcssColorsClampBeforeByteConversion(string text, int red, int green, int blue, int alpha)
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParsePropertyDeclaration("color", text, out var properties));
        Assert.Equal(new RmlColor((byte)red, (byte)green, (byte)blue, (byte)alpha), Assert.Single(properties).Value);
    }

    [Theory]
    [InlineData("lab(50 1e1000 -1e1000)", "lab(50 160 -160)")]
    [InlineData("lch(50 1e1000 30)", "lch(50 230 30)")]
    [InlineData("oklab(0.5 1e1000 -1e1000)", "oklab(0.5 0.5 -0.5)")]
    [InlineData("oklch(0.5 1e1000 30)", "oklch(0.5 0.5 30)")]
    public void RcssPolarAndCartesianColorsUseTheNativeAxisLimits(string text, string boundedText)
    {
        using var ui = RmlUi.Create();
        Assert.True(ui.TryParsePropertyDeclaration("color", text, out var properties));
        Assert.True(ui.TryParsePropertyDeclaration("color", boundedText, out var bounded));
        Assert.Equal(Assert.Single(bounded).Value, Assert.Single(properties).Value);
    }

    [Theory]
    [InlineData("rgb(nan%, 0, 0)")]
    [InlineData("hsla(0, 0%, 50%, nan)")]
    [InlineData("lab(50 nan 0)")]
    [InlineData("lch(50 20 inf)")]
    [InlineData("oklab(0.5 nan 0)")]
    [InlineData("oklch(0.5 0.2 inf)")]
    public void RcssColorsRejectNaNByteChannels(string text)
    {
        using var ui = RmlUi.Create();
        Assert.False(ui.TryParsePropertyDeclaration("color", text, out var properties));
        Assert.Empty(properties);
    }

    [Fact]
    public void ColorStopsAndShadowsShareTheSafeColorParser()
    {
        using var ui = RmlUi.Create();
        ui.RegisterStyleProperty("guarded-color-stops", "red", "color_stop_list");
        Assert.True(ui.TryParsePropertyDeclaration("guarded-color-stops", "rgb(2147483648, 0, 0) 25%", out var stops));
        var stop = Assert.Single(Assert.IsType<RmlColorStopList>(Assert.Single(stops).Value));
        Assert.Equal(new RmlStyleColorStop(new(25, RmlUnit.Percent), new(255, 0, 0)), stop);

        Assert.True(ui.TryParsePropertyDeclaration("box-shadow", "1px 2px rgb(1e1000%, 0%, 0%)", out var shadows));
        var shadow = Assert.Single(Assert.IsType<RmlBoxShadowList>(Assert.Single(shadows).Value));
        Assert.Equal(new RmlBoxShadow(new(255, 0, 0), new(1, RmlUnit.Px), new(2, RmlUnit.Px), default, default), shadow);

        Assert.False(ui.TryParsePropertyDeclaration("guarded-color-stops", "rgb(nan%, 0, 0) 25%", out _));
        Assert.False(ui.TryParsePropertyDeclaration("box-shadow", "1px 2px rgb(nan%, 0, 0)", out _));
    }

    [Fact]
    public void EffectDeclarationSnapshotsKeepLocalArgumentsAndSurviveStyleAndSessionChanges()
    {
        IReadOnlyList<RmlDecoratorDeclaration> decorators;
        IReadOnlyList<RmlFilterDeclaration> filters;
        RmlColorStopList stops;
        using (var ui = RmlUi.Create())
        {
            var instantiations = 0;
            ui.RegisterFilterInstancer("inspect-nested", [new("nested", "none", "decorator")], _ =>
            {
                instantiations++;
                return null;
            });
            var stopId = Assert.IsType<byte>(ui.GetDecoratorSpecification("linear-gradient")!.GetPropertyId("color-stops"));
            var nestedId = Assert.IsType<byte>(ui.GetFilterSpecification("inspect-nested")!.GetPropertyId("nested"));
            var sigmaId = Assert.IsType<byte>(ui.GetFilterSpecification("blur")!.GetPropertyId("sigma"));
            using var context = ui.CreateContext("effect-declarations", 120, 80);
            using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
            var element = document["target"];
            element.SetStyle("decorator", "splash padding-box, linear-gradient(to right,#ff000080 25%,blue) content-box");
            element.SetStyle("filter", "blur(3px) inspect-nested(splash) brightness(50%)");

            decorators = Assert.IsAssignableFrom<IReadOnlyList<RmlDecoratorDeclaration>>(element.GetLocalStyleProperty("decorator")!.Value);
            filters = Assert.IsAssignableFrom<IReadOnlyList<RmlFilterDeclaration>>(element.GetLocalStyleProperty("filter")!.Value);
            Assert.Equal(new[] { "splash", "linear-gradient" }, decorators.Select(item => item.TypeOrName));
            Assert.True(decorators[0].IsNamedReference);
            Assert.Equal(RmlBoxArea.Padding, decorators[0].PaintArea);
            Assert.Empty(decorators[0].Arguments.Properties);
            Assert.False(decorators[1].IsNamedReference);
            Assert.Equal(RmlBoxArea.Content, decorators[1].PaintArea);
            stops = Assert.IsType<RmlColorStopList>(decorators[1].Arguments.Properties[stopId].Value);

            Assert.Equal(new[] { "blur", "inspect-nested", "brightness" }, filters.Select(item => item.Type));
            Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), filters[0].Arguments.Properties[sigmaId].NumericValue);
            var inner = Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<RmlDecoratorDeclaration>>(
                filters[1].Arguments.Properties[nestedId].Value));
            Assert.Equal("splash", inner.TypeOrName);
            Assert.True(inner.IsNamedReference);
            Assert.Null(inner.PaintArea);
            Assert.Equal(0, instantiations);

            element.SetStyle("decorator", "none").SetStyle("filter", "none");
            Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<RmlDecoratorDeclaration>>(element.GetLocalStyleProperty("decorator")!.Value));
            Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<RmlFilterDeclaration>>(element.GetLocalStyleProperty("filter")!.Value));
        }

        Assert.Equal("splash", decorators[0].TypeOrName);
        Assert.Equal("inspect-nested", filters[1].Type);
        Assert.Equal(new RmlStyleColorStop(new(25, RmlUnit.Percent), new(128, 0, 0, 128)), stops[0]);
    }

    [Fact]
    public void RcssSnapshotsPreserveListOrderUnitsAndPremultipliedColors()
    {
        RmlColorStopList stops;
        RmlBoxShadowList shadows;
        using (var ui = RmlUi.Create())
        {
            var stopsProperty = ui.RegisterStyleProperty("swatch-stops", "red", "color_stop_list");
            Assert.True(ui.TryParseProperty(stopsProperty, "#ff000080 25%, blue", out var parsedStops));
            using (parsedStops)
            {
                Assert.Equal(RmlUnit.ColorStopList, parsedStops.Value.Unit);
                stops = Assert.IsType<RmlColorStopList>(parsedStops.Value.Value);
            }

            Assert.True(ui.TryParseProperty(RmlPropertyId.BoxShadow, "1dp -2px 3em 4px #ff000080, inset 5px 6px blue", out var parsedShadows));
            using (parsedShadows)
            {
                Assert.Equal(RmlUnit.BoxShadowList, parsedShadows.Value.Unit);
                shadows = Assert.IsType<RmlBoxShadowList>(parsedShadows.Value.Value);
            }

            Assert.True(ui.TryParseProperty(RmlPropertyId.BoxShadow, "none", out var emptyShadows));
            using (emptyShadows)
                Assert.Empty(Assert.IsType<RmlBoxShadowList>(emptyShadows.Value.Value));
        }

        Assert.Equal(new[]
        {
            new RmlStyleColorStop(new(25, RmlUnit.Percent), new(128, 0, 0, 128)),
            new RmlStyleColorStop(default, new(0, 0, 255))
        }, stops);
        Assert.Equal(new[]
        {
            new RmlBoxShadow(new(128, 0, 0, 128), new(1, RmlUnit.Dp), new(-2, RmlUnit.Px), new(3, RmlUnit.Em), new(4, RmlUnit.Px)),
            new RmlBoxShadow(new(0, 0, 255), new(5, RmlUnit.Px), new(6, RmlUnit.Px), default, default, IsInset: true)
        }, shadows);
    }

    [Fact]
    public void DecorationListsRoundTripThroughNativeAttributesAndKeepDefaultFallbacks()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variant-attributes", 320, 200);
        using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
        var element = document["target"];
        var expected = new RmlStyleColorStop(new(8, RmlUnit.Px), new(0, 100, 0, 100));
        RmlStyleColorStop[] inputStops = [expected, new(new(40, RmlUnit.Percent), new(0, 0, 255))];
        var stops = new RmlColorStopList(inputStops);
        inputStops[0] = default;
        var emptyShadows = new RmlBoxShadowList([]);

        element.SetAttributes(new Dictionary<string, object?>
        {
            ["stops"] = stops,
            ["shadows"] = emptyShadows,
            ["scalar"] = 42
        });

        var all = element.GetAttributes();
        var readStops = Assert.IsType<RmlColorStopList>(all["stops"]);
        Assert.Equal(stops.ToArray(), readStops);
        Assert.Equal(expected, readStops[0]);
        Assert.Empty(Assert.IsType<RmlBoxShadowList>(all["shadows"]));
        Assert.Equal(42, all["scalar"]);
        Assert.Equal(stops.ToArray(), element.GetAttribute("stops", new RmlColorStopList([])));
        Assert.Equal(stops.ToArray(), element.GetAttribute("scalar", stops));
        Assert.Equal(stops.ToArray(), element.GetAttribute("missing", stops));
    }

    [Fact]
    public void TypedDecorationAttributesCopyNativeListsBeforeReplacementAndShutdown()
    {
        const string attribute = "decoration";
        var firstStop = new RmlStyleColorStop(new(25, RmlUnit.Percent), new(128, 0, 0, 128));
        var secondStop = new RmlStyleColorStop(new(12, RmlUnit.Dp), new(0, 0, 255));
        var expectedStops = new RmlColorStopList([firstStop, secondStop]);
        var fallbackStops = new RmlColorStopList([secondStop]);
        var expectedShadows = ExampleShadows();
        var fallbackShadows = new RmlBoxShadowList([expectedShadows[1]]);
        RmlColorStopList savedStops;
        RmlBoxShadowList savedShadows;

        using (var ui = RmlUi.Create())
        {
            using var context = ui.CreateContext("typed-decoration-copy", 120, 80);
            using var document = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
            var element = document["target"];
            element.SetAttributes(new Dictionary<string, object?> { [attribute] = expectedStops });
            savedStops = element.GetAttribute(attribute, fallbackStops);
            Assert.Equal(expectedStops.ToArray(), savedStops);
            Assert.Equal(fallbackShadows.ToArray(), element.GetAttribute(attribute, fallbackShadows));

            element.SetAttributes(new Dictionary<string, object?> { [attribute] = expectedShadows });
            savedShadows = element.GetAttribute(attribute, fallbackShadows);
            Assert.Equal(expectedShadows.ToArray(), savedShadows);
            Assert.Equal(fallbackStops.ToArray(), element.GetAttribute(attribute, fallbackStops));

            element.SetAttributes(new Dictionary<string, object?> { [attribute] = new RmlBoxShadowList([]) });
            Assert.Empty(element.GetAttribute(attribute, fallbackShadows));
        }

        Assert.Equal(expectedStops.ToArray(), savedStops);
        Assert.Equal(expectedShadows.ToArray(), savedShadows);
    }

    [Fact]
    public void NamedEventParametersKeepBothListsAndNeighboringValuesAfterDispatch()
    {
        var stops = new RmlColorStopList([new(new(.5f, RmlUnit.Rad), new(64, 0, 32, 128))]);
        var shadows = ExampleShadows();
        RmlEvent? received = null;
        using (var ui = RmlUi.Create())
        {
            ui.RegisterEventType("decorations", true, true);
            using var context = ui.CreateContext("variant-event", 320, 200);
            using var doc = context.LoadDocumentFromMemory("<rml><body><div id='target'/></body></rml>");
            var target = doc["target"];
            using var listener = target.Subscribe("decorations", value => received = value);
            Assert.True(target.DispatchEvent("decorations", new Dictionary<string, object?>
            {
                ["count"] = 7,
                ["stops"] = stops,
                ["shadows"] = shadows,
                ["value"] = "Gradient"
            }));
        }

        var snapshot = Assert.IsType<RmlEvent>(received);
        Assert.Equal("Gradient", snapshot.Value);
        Assert.Equal(7, snapshot.Parameters["count"]);
        Assert.Equal(stops.ToArray(), Assert.IsType<RmlColorStopList>(snapshot.Parameters["stops"]));
        Assert.Equal(shadows.ToArray(), Assert.IsType<RmlBoxShadowList>(snapshot.Parameters["shadows"]));
    }

    [Fact]
    public void ADataTransformCanReturnAListForTheNextNativeTransform()
    {
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("variant-transform", 320, 200);
        var shadows = ExampleShadows();
        RmlBoxShadowList? received = null;
        using var model = context.CreateDataModel("paint").Bind("seed", 7)
            .RegisterTransform("make_shadow", _ => shadows)
            .RegisterTransform("count_shadows", args =>
            {
                var list = Assert.IsType<RmlBoxShadowList>(Assert.Single(args.ToArray()));
                received = list;
                return list.Count;
            });
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body data-model="paint"><p id="count">{{seed | make_shadow | count_shadows}}</p></body></rml>
            """).Show();
        context.Update();

        Assert.Equal("2", doc["count"].TextContent);
        Assert.Equal(shadows.ToArray(), Assert.IsType<RmlBoxShadowList>(received));
    }

    [Fact]
    public void NamedFilterParametersDeliverOwnedTypedDecorationListsToTheRenderer()
    {
        var renderer = new DecorationFilterRenderer();
        var stops = new RmlColorStopList([new(new(.5f, RmlUnit.Rad), new(64, 0, 32, 128))]);
        var shadows = ExampleShadows();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            var plan = RmlCustomFilterPlan.FromParameters("list-probe", new Dictionary<string, object?>
            {
                ["stops"] = stops,
                ["shadows"] = shadows
            });
            ui.RegisterFilterInstancer("list-filter", [new("radius", "2px", "length")], _ => new DecorationFilter(plan));
            using var context = ui.CreateContext("variant-filter", 64, 64);
            using var doc = context.LoadDocumentFromMemory("""
                <rml><head><style>body{display:block;width:16px;height:12px;background-color:red;filter:list-filter(2px);}</style></head>
                <body></body></rml>
                """).Show();
            context.Update().Render();
        }

        var parameters = Assert.Single(renderer.Compiles);
        Assert.Equal(stops.ToArray(), Assert.IsType<RmlColorStopList>(parameters["stops"]));
        Assert.Equal(shadows.ToArray(), Assert.IsType<RmlBoxShadowList>(parameters["shadows"]));
    }

    private sealed class DecorationFilter(RmlCustomFilterPlan plan) : IRmlCustomFilter
    {
        public RmlCustomFilterPlan Compile(RmlFilterContext context) => plan;
    }

    private sealed class DecorationFilterRenderer : IRmlFilterParameterRenderer
    {
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters;
        public List<IReadOnlyDictionary<string, object?>> Compiles { get; } = [];
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
        public nuint PushLayer() => 1;

        public nuint CompileFilterWithParameters(string name, RmlFilterParameters standardParameters, IReadOnlyDictionary<string, object?> parameters)
        {
            Assert.Equal("list-probe", name);
            Compiles.Add(parameters);
            return 2;
        }
    }

    private static RmlBoxShadowList ExampleShadows() =>
        new([
            new(new(64, 0, 0, 128), new(2, RmlUnit.Px), new(-2, RmlUnit.Px), default, new(2, RmlUnit.Dp)),
            new(new(0, 0, 255), new(4, RmlUnit.Px), new(1, RmlUnit.Em), new(3, RmlUnit.Px), default, IsInset: true)
        ]);
}
