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
        }
        using var next = RmlUi.Create();
        Assert.Null(next.GetFilterSpecification("custom-blur"));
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
    private sealed class FilterRenderer : IRmlRenderer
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
            Handles.Add(++_next);
            return _next;
        }
        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode mode, ReadOnlySpan<nuint> filters) => Composites.AddRange(filters.ToArray());
        public void ReleaseFilter(nuint filter) => Released.Add(filter);
    }
}
