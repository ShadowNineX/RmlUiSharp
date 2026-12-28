using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RenderEffectTests
{
    private const string Markup = """
        <rml><head><style>
          body { margin: 0; }
          #first { display: block; width: 90px; height: 60px; border-radius: 12px; overflow: hidden;
                   filter: brightness(0.5) blur(4px); mask-image: radial-gradient(circle, black, transparent);
                   decorator: linear-gradient(to right, #f008, #00ff); }
          #child { display: block; width: 120px; height: 50px; background-color: #fff; }
          #second { display: block; width: 80px; height: 40px; background-color: #fff;
                    box-shadow: #000a 2px 3px 8px; filter: drop-shadow(#f008 3px 4px 6px); }
        </style></head><body><div id="first"><div id="child"/></div><div id="second"/></body></rml>
        """;

    [Fact]
    public void RcssEffectsReachManagedRendererWithResolvedParametersAndReleaseResources()
    {
        var renderer = new EffectsRenderer();
        var log = new LogServices();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(log).Build())
        using (var context = ui.CreateContext("effect-callbacks", 320, 240))
        using (var document = context.LoadDocumentFromMemory(Markup).Show())
        {
            context.Update().Render();
            Assert.True(renderer.Filters.Any(f => f.Name == "brightness" && Math.Abs(f.Parameters.Value - 0.5f) < 0.001f),
                $"First bounds {document["first"].Bounds}, visible {document["first"].IsVisible}, filter {document["first"].GetStyle("filter")}, decorator {document["first"].GetStyle("decorator")}, mask {document["first"].GetStyle("mask-image")}, layers {renderer.LayerPushes}, shaders {string.Join(',', renderer.Shaders.Select(s => s.Name))}, log {string.Join('|', log.Messages)}");
            Assert.Contains(renderer.Filters, f => f.Name == "blur" && Math.Abs(f.Parameters.Sigma - 4f) < 0.001f);
            var shadow = Assert.Single(renderer.Filters, f => f.Name == "drop-shadow");
            Assert.Equal(new Vector2(3, 4), shadow.Parameters.Offset);
            Assert.Equal(6, shadow.Parameters.Sigma);
            Assert.Equal(new RmlColor(255, 0, 0, 136), shadow.Parameters.Color);
            var gradient = Assert.Single(renderer.Shaders, s => s.Name == "linear-gradient");
            Assert.True(gradient.Parameters.ColorStops.Count >= 2);
            Assert.Equal(new RmlColor(136, 0, 0, 136), gradient.Parameters.ColorStops[0].Color);
            Assert.True(renderer.ShaderDraws > 0);
            Assert.True(renderer.ClipDraws > 0);
            Assert.Contains(true, renderer.ClipEnables);
            Assert.Contains(RmlClipMaskOperation.SetInverse, renderer.ClipOperations);
            Assert.True(renderer.LayerPushes > 0);
            Assert.Equal(renderer.LayerPushes, renderer.LayerPops);
            Assert.NotEmpty(renderer.Composites);
            Assert.Contains(renderer.Composites, c => c.Filters.Length > 0);
            Assert.All(renderer.Composites, c => Assert.True(Enum.IsDefined(c.Mode)));
            Assert.True(renderer.MaskSaves > 0);
            Assert.True(renderer.TextureSaves > 0);
        }
        Assert.NotEmpty(renderer.ReleasedFilters);
        Assert.NotEmpty(renderer.ReleasedShaders);
        Assert.NotEmpty(renderer.ReleasedTextures);
        Assert.All(renderer.CreatedFilters, handle => Assert.Contains(handle, renderer.ReleasedFilters));
        Assert.All(renderer.CreatedShaders, handle => Assert.Contains(handle, renderer.ReleasedShaders));
        Assert.All(renderer.SavedTextures, handle => Assert.Contains(handle, renderer.ReleasedTextures));
    }

    [Fact]
    public void RepeatingGradientsAndNamedShadersCarryTheirOwnParameters()
    {
        var renderer = new EffectsRenderer();
        var clock = new LogServices { Time = 7.25 };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("shader-parameters", 240, 160);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #gradient { display:block; width:80px; height:40px; decorator:repeating-conic-gradient(from 90deg, red, blue 180deg); }
              #custom { display:block; width:60px; height:30px; decorator:shader("creation"); }
            </style></head><body><div id="gradient"/><div id="custom"/></body></rml>
            """).Show();
        context.Update().Render();
        var gradient = Assert.Single(renderer.Shaders, s => s.Name == "conic-gradient");
        Assert.True(gradient.Parameters.Repeating);
        Assert.True(gradient.Parameters.ColorStops.Count >= 2);
        Assert.True(float.IsFinite(gradient.Parameters.Angle));
        var custom = Assert.Single(renderer.Shaders, s => s.Name == "shader");
        Assert.Equal("creation", custom.Parameters.Value);
        Assert.Equal(new Vector2(60, 30), custom.Parameters.Dimensions);
        Assert.Empty(custom.Parameters.ColorStops);
        Assert.NotEmpty(renderer.DrawTimes);
        Assert.All(renderer.DrawTimes, time => Assert.Equal(7.25, time));
        renderer.DrawTimes.Clear();
        clock.Time = 9.5;
        context.Render();
        Assert.NotEmpty(renderer.DrawTimes);
        Assert.All(renderer.DrawTimes, time => Assert.Equal(9.5, time));
    }

    [Fact]
    public void ShaderCallbackExceptionsAreRethrownAfterNativeDispatch()
    {
        var renderer = new EffectsRenderer { FailShader = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("effect-error", 160, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><head><style>#effect { display: block; width: 50px; height: 40px; decorator: linear-gradient(to right, red, blue); }</style></head><body><div id='effect'/></body></rml>").Show();
        var error = Assert.Throws<InvalidOperationException>(() => context.Update().Render());
        Assert.Same(renderer.Error, error);
        renderer.FailShader = false;
        Assert.Equal("6.3", ui.Version);
    }

    [Fact]
    public void NamedShadersPreserveNativeFieldsAndOwnedStopsAfterRelease()
    {
        var renderer = new NamedShaderRenderer();
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        using (var context = ui.CreateContext("named-shader-parameters", 240, 160))
        using (var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #gradient { display:block; width:80px; height:40px; decorator:repeating-linear-gradient(to right, #f008, blue 50%, #0f0); }
              #custom { display:block; width:60px; height:30px; decorator:shader("creation"); }
            </style></head><body><div id="gradient"/><div id="custom"/></body></rml>
            """).Show())
        {
            context.Update().Render();
            Assert.Empty(renderer.Shaders);
            Assert.True(renderer.ShaderDraws > 0);
        }

        var gradient = Assert.Single(renderer.NamedShaders, shader => shader.Name == "linear-gradient");
        Assert.True(gradient.Standard.Repeating);
        Assert.True(Assert.IsType<bool>(gradient.Parameters["repeating"]));
        Assert.Equal(80f, Assert.IsType<float>(gradient.Parameters["length"]), tolerance: .01f);
        Assert.Equal(gradient.Standard.P0, Assert.IsType<Vector2>(gradient.Parameters["p0"]));
        Assert.Equal(gradient.Standard.P1, Assert.IsType<Vector2>(gradient.Parameters["p1"]));
        var stops = Assert.IsType<RmlColorStopList>(gradient.Parameters["color_stop_list"]);
        Assert.Equal(3, stops.Count);
        Assert.Equal(new RmlStyleColorStop(new(.5f, RmlUnit.Number), new(0, 0, 255)), stops[1]);
        Assert.Equal(new RmlColor(136, 0, 0, 136), stops[0].PremultipliedColor);
        Assert.Equal(gradient.Standard.ColorStops, stops.Select(s => new RmlColorStop(s.Position.Number, s.PremultipliedColor)));

        var custom = Assert.Single(renderer.NamedShaders, shader => shader.Name == "shader");
        Assert.Equal("creation", Assert.IsType<string>(custom.Parameters["value"]));
        Assert.Equal(new Vector2(60, 30), Assert.IsType<Vector2>(custom.Parameters["dimensions"]));
        Assert.False(custom.Parameters.ContainsKey("color_stop_list"));
        Assert.NotEmpty(renderer.CreatedShaders);
        Assert.Equal(renderer.CreatedShaders.Order(), renderer.ReleasedShaders.Order());
    }

    [Fact]
    public void NonFiniteConicAngleDoesNotReachManagedShaderCompilation()
    {
        var renderer = new NamedShaderRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("nonfinite-shader-angle", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              div { display:block; width:60px; height:30px; }
              #valid { decorator:conic-gradient(from 90deg, red, blue); }
              #invalid { decorator:conic-gradient(from 1e40rad, red, blue); }
            </style></head><body><div id="valid"/><div id="invalid"/></body></rml>
            """).Show();
        context.Update().Render();
        var valid = Assert.Single(renderer.NamedShaders, shader => shader.Name == "conic-gradient");
        Assert.Equal(MathF.PI / 2, valid.Standard.Angle, tolerance: 1e-6f);
    }

    [Fact]
    public void NamedShaderErrorsReachTheInitiatingManagedCall()
    {
        var renderer = new NamedShaderRenderer { FailShader = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("named-shader-error", 160, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>
              #shader { display:block; width:60px; height:30px; decorator:shader("creation"); }
            </style></head><body><div id="shader"/></body></rml>
            """).Show();
        Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => context.Update().Render()));
        Assert.Empty(renderer.CreatedShaders);
    }

    [Fact]
    public void InlineStylesAlsoCreateFiltersAndShaders()
    {
        var renderer = new EffectsRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("inline-effects", 160, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><head><style>body { color: white; }</style></head><body><div style='display:block;width:50px;height:40px;filter:brightness(0.5);decorator:linear-gradient(to right,red,blue)'/></body></rml>").Show();
        context.Update().Render();
        Assert.Contains(renderer.Filters, f => f.Name == "brightness");
        Assert.Contains(renderer.Shaders, s => s.Name == "linear-gradient");
    }

    [Fact]
    public void UpstreamSkipsInlineDecoratorAndFilterWhenDocumentHasNoStylesheet()
    {
        var renderer = new EffectsRenderer();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("no-stylesheet-effects", 160, 100);
        using var doc = context.LoadDocumentFromMemory("<rml><body><div style='display:block;width:50px;height:40px;filter:brightness(0.5);decorator:linear-gradient(to right,red,blue)'/></body></rml>").Show();
        context.Update().Render();
        Assert.Empty(renderer.Filters);
        Assert.Empty(renderer.Shaders);
    }

    private class EffectsRenderer : IRmlRenderer
    {
        private nuint _next = 100;
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
            RmlRendererCapabilities.Transform | RmlRendererCapabilities.ClipMask | RmlRendererCapabilities.Layers |
            RmlRendererCapabilities.Filters | RmlRendererCapabilities.Shaders;
        public List<(string Name, RmlFilterParameters Parameters)> Filters { get; } = [];
        public List<(string Name, RmlShaderParameters Parameters)> Shaders { get; } = [];
        public List<(nuint Source, nuint Destination, RmlBlendMode Mode, nuint[] Filters)> Composites { get; } = [];
        public List<bool> ClipEnables { get; } = [];
        public List<nuint> ReleasedFilters { get; } = [];
        public List<nuint> ReleasedShaders { get; } = [];
        public List<nuint> ReleasedTextures { get; } = [];
        public List<nuint> CreatedFilters { get; } = [];
        public List<nuint> CreatedShaders { get; } = [];
        public List<nuint> SavedTextures { get; } = [];
        public List<RmlClipMaskOperation> ClipOperations { get; } = [];
        public int ClipDraws { get; private set; }
        public int ShaderDraws { get; private set; }
        public int LayerPushes { get; private set; }
        public int LayerPops { get; private set; }
        public int MaskSaves { get; private set; }
        public int TextureSaves { get; private set; }
        public bool FailShader { get; set; }
        public InvalidOperationException Error { get; } = new("shader callback failed");
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
        public void ReleaseTexture(nuint texture) => ReleasedTextures.Add(texture);
        public void EnableClipMask(bool enable) => ClipEnables.Add(enable);
        public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation)
        {
            Assert.NotEmpty(vertices.ToArray());
            Assert.NotEmpty(indices.ToArray());
            ClipOperations.Add(operation);
            ClipDraws++;
        }
        public nuint PushLayer() { LayerPushes++; return ++_next; }
        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters) =>
            Composites.Add((source, destination, blendMode, filters.ToArray()));
        public void PopLayer() => LayerPops++;
        public nuint SaveLayerAsTexture() { TextureSaves++; var handle = ++_next; SavedTextures.Add(handle); return handle; }
        public nuint SaveLayerAsMaskImage() { MaskSaves++; var handle = ++_next; CreatedFilters.Add(handle); return handle; }
        public nuint CompileFilter(string name, RmlFilterParameters parameters) { Filters.Add((name, parameters)); var handle = ++_next; CreatedFilters.Add(handle); return handle; }
        public void ReleaseFilter(nuint filter) => ReleasedFilters.Add(filter);
        public nuint CompileShader(string name, RmlShaderParameters parameters)
        {
            if (FailShader) throw Error;
            Shaders.Add((name, parameters));
            return AllocateShader();
        }
        protected nuint AllocateShader()
        {
            var handle = ++_next; CreatedShaders.Add(handle); return handle;
        }
        public List<double> DrawTimes { get; } = [];
        public void RenderShader(nuint shader, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture, double elapsedTime = 0)
        {
            DrawTimes.Add(elapsedTime);
            Assert.NotEmpty(vertices.ToArray());
            Assert.NotEmpty(indices.ToArray());
            ShaderDraws++;
        }
        public void ReleaseShader(nuint shader) => ReleasedShaders.Add(shader);
    }

    private sealed class NamedShaderRenderer : EffectsRenderer, IRmlShaderParameterRenderer
    {
        public List<(string Name, RmlShaderParameters Standard, IReadOnlyDictionary<string, object?> Parameters)> NamedShaders { get; } = [];

        public nuint CompileShaderWithParameters(string name, RmlShaderParameters standardParameters, IReadOnlyDictionary<string, object?> parameters)
        {
            if (FailShader) throw Error;
            NamedShaders.Add((name, standardParameters, parameters));
            return AllocateShader();
        }
    }

    private sealed class LogServices : IRmlSystemInterface
    {
        public double? Time { get; set; }
        public double? GetElapsedTime() => Time;
        public List<string> Messages { get; } = [];
        public bool? LogMessage(RmlLogType type, string message) { Messages.Add(message); return true; }
    }
}
