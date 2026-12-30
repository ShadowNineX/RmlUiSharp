using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CustomFilterTests
{
    private sealed class Filter(RmlNumericValue length) : IRmlCustomFilter
    {
        public int Compiles { get; private set; }
        public int Extends { get; private set; }
        public int Releases { get; private set; }
        public Vector2 Size { get; private set; }
        public RmlCustomFilterPlan Compile(RmlFilterContext context)
        {
            Compiles++;
            Size = context.Size;
            return new("blur", new(1, context.ResolveLength(length), default, default));
        }
        public RmlFilterInsets ExtendInkOverflow(RmlFilterContext context)
        {
            Extends++;
            var pixels = context.ResolveLength(length) * 3;
            return new(pixels, pixels, pixels, pixels);
        }
        public void OnRelease() => Releases++;
    }

    [Fact]
    public void RegistrationIsAtomicAndSessionScoped()
    {
        using (var ui = RmlUi.Create())
        {
            Assert.Throws<RmlException>(() => ui.RegisterFilterInstancer("custom-blur", [new("radius", "nope", "length")], _ => null));
            Assert.Null(ui.GetFilterSpecification("custom-blur"));
            ui.RegisterFilterInstancer("custom-blur", [new("radius", "2px", "length")], _ => null);
            var spec = Assert.IsType<RmlEffectSpecification>(ui.GetFilterSpecification("custom-blur"));
            Assert.Equal(new RmlNumericValue(2, RmlUnit.Px), spec.GetDefaultValue("radius")!.NumericValue);
            Assert.True(spec.TryParsePropertyDeclaration("filter", "4dp", out var parsed));
            Assert.Equal(new RmlNumericValue(4, RmlUnit.Dp), parsed[spec.GetPropertyId("radius")!.Value].NumericValue);
            Assert.Throws<RmlException>(() => ui.RegisterFilterInstancer("custom-blur", [new("radius", "2px", "length")], _ => null));
            Assert.Throws<RmlException>(() => ui.RegisterFilterInstancer("blur", [new("radius", "2px", "length")], _ => null));
            Assert.Throws<ArgumentException>(() => ui.RegisterFilterInstancer("bad", [new("filter", "2px", "length")], _ => null));
            Assert.Throws<RmlException>(() => ui.ReplaceFilterInstancer("blur", _ => null));
            Assert.Throws<RmlException>(() => ui.ReplaceFilterInstancer("missing-filter", _ => null));
            Assert.Throws<ArgumentNullException>(() => ui.ReplaceFilterInstancer("custom-blur", null!));
            Assert.Same(ui, ui.ReplaceFilterInstancer("custom-blur", _ => null));
        }
        using var next = RmlUi.Create();
        Assert.Null(next.GetFilterSpecification("custom-blur"));
        Assert.Throws<RmlException>(() => next.ReplaceFilterInstancer("custom-blur", _ => null));
    }

    [Theory]
    [InlineData("filter")]
    [InlineData("backdrop-filter")]
    public void ReplacingFactoryPreservesActiveCompiledFiltersAndReusesParsedDeclarations(string property)
    {
        var renderer = new FilterRenderer();
        var otherRenderer = new FilterRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var first = ui.CreateContext("original-filter-manager", 80, 80);
        using var second = ui.CreateContext("other-filter-manager", 80, 80, otherRenderer);
        RmlEffectProperty[] schema = [new("radius", "2px", "length")];
        List<Filter> originals = [];
        List<Filter> replacements = [];
        ui.RegisterFilterInstancer("reload-filter", schema, values =>
        {
            var filter = new Filter(values["radius"].NumericValue);
            originals.Add(filter);
            return filter;
        });
        var markup = $$"""
            <rml><head><style>
                body { margin: 0; }
                .panel { display: block; position: absolute; left: 10px; top: 10px; width: 16px; height: 12px;
                         background-color: red; {{property}}: reload-filter(3px); }
            </style></head><body><div class="panel"/></body></rml>
            """;
        using var document = first.LoadDocumentFromMemory(markup, "old/filter.rml").Show();
        first.Update().Render();
        var original = Assert.Single(originals);
        var originalHandle = Assert.Single(renderer.Handles);
        Assert.Equal(3f, Assert.Single(renderer.Compiles).Parameters.Sigma);
        Assert.Contains(originalHandle, renderer.Composites);

        Assert.Same(ui, ui.ReplaceFilterInstancer("reload-filter", values =>
        {
            Assert.Equal(new RmlNumericValue(3, RmlUnit.Px), values["radius"].NumericValue);
            var filter = new Filter(new(6, RmlUnit.Px));
            replacements.Add(filter);
            return filter;
        }));
        Assert.Throws<RmlException>(() => ui.RegisterFilterInstancer("reload-filter", schema, _ => null));
        renderer.Composites.Clear();
        first.Update().Render();
        Assert.Empty(replacements);
        Assert.Equal(0, original.Releases);
        Assert.Empty(renderer.Released);
        Assert.Single(renderer.Compiles);
        Assert.Contains(originalHandle, renderer.Composites);

        // This element shares the original document's already-parsed selector and declaration.
        document.Root.Append("div").SetClass("panel").SetStyle("left", "35px");
        first.Update().Render();
        var sameSheetReplacement = Assert.Single(replacements);
        Assert.Single(originals);
        Assert.Equal(6f, renderer.Compiles[1].Parameters.Sigma);
        Assert.Equal(0, original.Releases);

        using var freshDocument = second.LoadDocumentFromMemory(markup, "new/filter.rml").Show();
        second.Update().Render();
        Assert.Equal(2, replacements.Count);
        Assert.Equal(6f, Assert.Single(otherRenderer.Compiles).Parameters.Sigma);
        var freshReplacement = replacements[1];
        Assert.Equal(0, original.Releases);

        document.Close();
        first.Update();
        Assert.Equal(1, original.Releases);
        Assert.Equal(1, sameSheetReplacement.Releases);
        Assert.Equal(renderer.Handles.Order(), renderer.Released.Order());
        Assert.Equal(0, freshReplacement.Releases);
        freshDocument.Close();
        second.Update();
        Assert.Equal(1, freshReplacement.Releases);
        Assert.Equal(Assert.Single(otherRenderer.Handles), Assert.Single(otherRenderer.Released));
    }

    [Fact]
    public void NativeFilterCompilesResolvesLengthExtendsOverflowAndReleasesResources()
    {
        var renderer = new FilterRenderer();
        var filters = new List<Filter>();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            ui.RegisterFilterInstancer("custom-blur", [new("radius", "2px", "length")], values =>
            {
                var filter = new Filter(values["radius"].NumericValue);
                filters.Add(filter);
                return filter;
            });
            using var context = ui.CreateContext("custom-filter", 80, 80);
            using var doc = context.LoadDocumentFromMemory("""
                <rml><head><style>body{margin:0;} #box {display:block; position:absolute; left:20px; top:20px;
                width:16px;height:12px;background-color:red; font-size:4px;filter:custom-blur(2em);}</style></head>
                <body><div id="box"></div></body></rml>
                """).Show();
            context.Update().Render();
            var filter = Assert.Single(filters);
            Assert.True(filter.Compiles > 0);
            Assert.True(filter.Extends > 0);
            Assert.Equal(new Vector2(16, 12), filter.Size);
            Assert.Contains(renderer.Compiles, p => p.Name == "blur" && MathF.Abs(p.Parameters.Sigma - 8f) < 1e-6f);
            Assert.NotEmpty(renderer.Composites);
        }
        Assert.All(filters, f => Assert.Equal(1, f.Releases));
        Assert.NotEmpty(renderer.Released);
        Assert.Equal(renderer.Handles.Order(), renderer.Released.Order());
    }

    [Theory]
    [InlineData("25%", RmlUnit.Percent, 4f, 3f)]
    [InlineData("0.5", RmlUnit.Number, 8f, 6f)]
    public void FilterCallbacksResolveTypedRelativeValuesAgainstElementDimensions(string declaration, RmlUnit unit,
        float expectedSigma, float expectedOverflow)
    {
        var renderer = new FilterRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RelativeFilter? filter = null;
        ui.RegisterFilterInstancer("relative-blur", [new("radius", "2px", "number_length_percent")], values =>
        {
            var radius = values["radius"].NumericValue;
            Assert.Equal(unit, radius.Unit);
            filter = new RelativeFilter(radius);
            return filter;
        });
        using var context = ui.CreateContext("relative-filter", 80, 80);
        using var document = context.LoadDocumentFromMemory($$"""
            <rml><head><style>body{margin:0;} #box {display:block; position:absolute; left:20px; top:20px;
            width:16px;height:12px;background-color:red;filter:relative-blur({{declaration}});}</style></head>
            <body><div id="box"></div></body></rml>
            """).Show();
        context.Update().Render();

        Assert.Equal<float?>(expectedOverflow, Assert.IsType<RelativeFilter>(filter).Overflow);
        Assert.Contains(renderer.Compiles, p => p.Name == "blur" && MathF.Abs(p.Parameters.Sigma - expectedSigma) < 0.00001f);
        Assert.NotEmpty(renderer.Composites);
    }

    private sealed class RelativeFilter(RmlNumericValue radius) : IRmlCustomFilter
    {
        public float? Overflow { get; private set; }

        public RmlCustomFilterPlan Compile(RmlFilterContext context) =>
            new("blur", new(1, context.ResolveNumericValue(radius, context.Size.X), default, default));

        public RmlFilterInsets ExtendInkOverflow(RmlFilterContext context)
        {
            float pixels = context.ResolveNumericValue(radius, context.Size.Y);
            Overflow = pixels;
            return new(pixels, pixels, pixels, pixels);
        }
    }

    private sealed class InvalidFilter : IRmlCustomFilter
    {
        public int Releases { get; private set; }
        public RmlCustomFilterPlan Compile(RmlFilterContext context) => new("blur", new(1, float.NaN, default, default));
        public void OnRelease() => Releases++;
    }

    [Fact]
    public void InvalidCompilationCannotEscapeCallbackOrReachRenderer()
    {
        var renderer = new FilterRenderer();
        var invalid = new InvalidFilter();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            ui.RegisterFilterInstancer("invalid-filter", [new("radius", "2px", "length")], _ => invalid);
            using var context = ui.CreateContext("invalid-filter", 80, 80);
            using var doc = context.LoadDocumentFromMemory("""
                <rml><head><style>body {display:block;width:16px;height:12px;background-color:red;filter:invalid-filter(2px);}</style></head>
                <body></body></rml>
                """).Show();
            Assert.Throws<ArgumentOutOfRangeException>(() => context.Update().Render());
            Assert.Empty(renderer.Compiles);
        }
        Assert.Equal(1, invalid.Releases);
    }

    [Fact]
    public void NamedFilterParametersRoundTripThroughNativeAndOutliveTheSession()
    {
        var renderer = new NamedFilterRenderer();
        var input = new Dictionary<string, object?>
        {
            ["value"] = .375f,
            ["empty"] = null,
            ["enabled"] = true,
            ["channel"] = (byte)127,
            ["pass"] = (sbyte)-2,
            ["iterations"] = -17,
            ["seed"] = long.MinValue,
            ["id"] = uint.MaxValue,
            ["flags"] = ulong.MaxValue,
            ["threshold"] = .2d,
            ["label-ø"] = "複合フィルタ",
            ["offset"] = new Vector2(3, -4),
            ["basis"] = new Vector3(1, 2, 3),
            ["window"] = new Vector4(-1, -2, 3, 4),
            ["color"] = new RmlColor(9, 8, 7, 6),
            ["tint"] = new RmlColorF(.2f, .4f, .7f, .8f)
        };
        var expected = new Dictionary<string, object?>(input, StringComparer.Ordinal);
        var plan = RmlCustomFilterPlan.FromParameters("render-probe", input);
        input.Clear();

        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            RegisterNamedFilter(ui, plan);
            using var context = ui.CreateContext("named-filter", 80, 80);
            using var document = LoadNamedFilterDocument(context, "named-filter(2px) opacity(0.5)");
            context.Update().Render();
            Assert.Empty(renderer.Compiles);
            Assert.All(renderer.Handles, handle => Assert.Contains(handle, renderer.Composites));
        }

        var probe = Assert.Single(renderer.NamedCompiles, p => p.Name == "render-probe");
        Assert.Equal(expected.Count, probe.Parameters.Count);
        foreach (var (name, value) in expected)
            Assert.Equal(value, probe.Parameters[name]);
        Assert.Equal(new RmlFilterParameters(.375f, 0, new(9, 8, 7, 6), new(3, -4)), probe.Standard);
        var opacity = Assert.Single(renderer.NamedCompiles, p => p.Name == "opacity");
        Assert.Equal(.5f, opacity.Standard.Value);
        Assert.Equal(.5f, Assert.IsType<float>(opacity.Parameters["value"]));
        Assert.Equal(renderer.Handles.Order(), renderer.Released.Order());
    }

    [Fact]
    public void NamedFilterPlanStillProvidesStandardParametersToLegacyRenderer()
    {
        var renderer = new FilterRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RegisterNamedFilter(ui, RmlCustomFilterPlan.FromParameters("drop-shadow", new Dictionary<string, object?>
        {
            ["value"] = .375f,
            ["sigma"] = "2.5",
            ["offset"] = "3,4",
            ["color"] = new RmlColor(9, 8, 7, 6),
            ["label"] = "custom parameter"
        }));
        using var context = ui.CreateContext("legacy-filter", 80, 80);
        using var document = LoadNamedFilterDocument(context, "named-filter(2px)");
        context.Update().Render();
        var compiled = Assert.Single(renderer.Compiles, p => p.Name == "drop-shadow");
        Assert.Equal(.375f, compiled.Parameters.Value, tolerance: 1e-6f);
        Assert.Equal(2.5f, compiled.Parameters.Sigma, tolerance: 1e-6f);
        Assert.Equal(new Vector2(3, 4), compiled.Parameters.Offset);
        Assert.Equal(new RmlColor(9, 8, 7, 6), compiled.Parameters.Color);
    }

    [Fact]
    public void EmptyNamedPlanDoesNotInjectDefaultValuesIntoDictionary()
    {
        var renderer = new NamedFilterRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RegisterNamedFilter(ui, RmlCustomFilterPlan.FromParameters("render-probe", new Dictionary<string, object?>()));
        using var context = ui.CreateContext("empty-named-filter", 80, 80);
        using var document = LoadNamedFilterDocument(context, "named-filter(2px)");
        context.Update().Render();
        var compiled = Assert.Single(renderer.NamedCompiles, p => p.Name == "render-probe");
        Assert.Empty(compiled.Parameters);
        Assert.Equal(1, compiled.Standard.Value);
    }

    [Fact]
    public void UnsupportedNamedValueDoesNotCompilePartialDictionary()
    {
        var renderer = new NamedFilterRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RegisterNamedFilter(ui, RmlCustomFilterPlan.FromParameters("render-probe", new Dictionary<string, object?>
        {
            ["value"] = .375f,
            ["unsupported"] = new object()
        }));
        using var context = ui.CreateContext("invalid-named-filter", 80, 80);
        using var document = LoadNamedFilterDocument(context, "named-filter(2px)");
        Assert.Throws<NotSupportedException>(() => context.Update().Render());
        Assert.Empty(renderer.NamedCompiles);
        Assert.Empty(renderer.Handles);
    }

    [Theory]
    [InlineData("blur", "sigma", double.PositiveInfinity)]
    [InlineData("blur", "sigma", double.MaxValue)]
    [InlineData("blur", "sigma", "1e400")]
    [InlineData("blur", "sigma", 4e9f)]
    [InlineData("blur", "sigma", -1)]
    [InlineData("drop-shadow", "offset", "1e100,0")]
    [InlineData("drop-shadow", "color", "rgb(1e100%,0,0)")]
    [InlineData("opacity", "value", float.PositiveInfinity)]
    public void NamedBuiltInRejectsUnsafeConversions(string name, string key, object value)
    {
        var renderer = new NamedFilterRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RegisterNamedFilter(ui, RmlCustomFilterPlan.FromParameters(name, new Dictionary<string, object?> { [key] = value }));
        using var context = ui.CreateContext("invalid-named-filter", 80, 80);
        using var document = LoadNamedFilterDocument(context, "named-filter(2px)");
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Update().Render());
        Assert.Empty(renderer.NamedCompiles);
    }

    [Fact]
    public void LegacyBuiltInRejectsSigmaOutsideNativeIntegerRange()
    {
        var renderer = new FilterRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RegisterNamedFilter(ui, new("blur", new(1, 4e9f, default, default)));
        using var context = ui.CreateContext("invalid-legacy-filter", 80, 80);
        using var document = LoadNamedFilterDocument(context, "named-filter(2px)");
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Update().Render());
        Assert.Empty(renderer.Compiles);
    }

    [Fact]
    public void ArbitraryNamedValuesRemainIntactWithoutNarrowingTheStandardProjection()
    {
        var renderer = new NamedFilterRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RegisterNamedFilter(ui, RmlCustomFilterPlan.FromParameters("render-probe", new Dictionary<string, object?>
        {
            ["value"] = double.MaxValue,
            ["sigma"] = double.PositiveInfinity,
            ["offset"] = "1e100,0"
        }));
        using var context = ui.CreateContext("non-projectable-values", 80, 80);
        using var document = LoadNamedFilterDocument(context, "named-filter(2px)");
        context.Update().Render();
        var compiled = Assert.Single(renderer.NamedCompiles);
        Assert.Equal(1, compiled.Standard.Value);
        Assert.Equal(0, compiled.Standard.Sigma);
        Assert.Equal(Vector2.Zero, compiled.Standard.Offset);
        Assert.Equal(double.MaxValue, Assert.IsType<double>(compiled.Parameters["value"]));
        Assert.True(double.IsPositiveInfinity(Assert.IsType<double>(compiled.Parameters["sigma"])));
        Assert.Equal("1e100,0", Assert.IsType<string>(compiled.Parameters["offset"]));
    }

    private static void RegisterNamedFilter(RmlUi ui, RmlCustomFilterPlan plan) =>
        ui.RegisterFilterInstancer("named-filter", [new("radius", "2px", "length")], _ => new NamedFilter(plan));

    private static RmlDocument LoadNamedFilterDocument(RmlContext context, string filters) => context.LoadDocumentFromMemory($$"""
        <rml><head><style>body{display:block;width:16px;height:12px;background-color:red;filter:{{filters}};}</style></head>
        <body></body></rml>
        """).Show();

    private sealed class NamedFilter(RmlCustomFilterPlan plan) : IRmlCustomFilter
    {
        public RmlCustomFilterPlan Compile(RmlFilterContext context) => plan;
    }

    private sealed class NamedFilterRenderer : FilterRenderer, IRmlFilterParameterRenderer
    {
        public List<(string Name, RmlFilterParameters Standard, IReadOnlyDictionary<string, object?> Parameters)> NamedCompiles { get; } = [];

        public nuint CompileFilterWithParameters(string name, RmlFilterParameters standardParameters, IReadOnlyDictionary<string, object?> parameters)
        {
            NamedCompiles.Add((name, standardParameters, parameters));
            return AllocateFilter();
        }
    }

    private class FilterRenderer : IRmlRenderer
    {
        private nuint _next = 100;
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Filters | RmlRendererCapabilities.Layers | RmlRendererCapabilities.Scissor;
        public List<(string Name, RmlFilterParameters Parameters)> Compiles { get; } = [];
        public List<nuint> Handles { get; } = [];
        public List<nuint> Released { get; } = [];
        public List<nuint> Composites { get; } = [];
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
        public nuint PushLayer() => ++_next;
        public nuint CompileFilter(string name, RmlFilterParameters parameters)
        {
            Compiles.Add((name, parameters));
            return AllocateFilter();
        }
        protected nuint AllocateFilter()
        {
            Handles.Add(++_next);
            return _next;
        }
        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode mode, ReadOnlySpan<nuint> filters) => Composites.AddRange(filters.ToArray());
        public void ReleaseFilter(nuint filter) => Released.Add(filter);
    }
}
