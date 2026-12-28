using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CompiledFilterLayerTests
{
    [Fact]
    public void CompiledFiltersAreAppliedInOrderOnTheirOwnerManager()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("paint", 120, 80);
        using var shared = ui.CreateContext("shared", 120, 80, renderer);
        using var foreign = ui.CreateContext("foreign", 120, 80, new Recorder());
        var manager = context.GetRenderManager();
        using var first = Assert.IsType<RmlCompiledFilter>(manager.CompileFilter("custom",
            new Dictionary<string, object?> { ["enabled"] = true, ["amount"] = 2.5f }));
        using var second = Assert.IsType<RmlCompiledFilter>(shared.GetRenderManager().CompileFilter("custom"));
        using var wrong = Assert.IsType<RmlCompiledFilter>(foreign.GetRenderManager().CompileFilter("custom"));
        Assert.Null(manager.CompileFilter("unsupported"));
        Assert.Throws<RmlException>(() => manager.CompileFilter("blur",
            new Dictionary<string, object?> { ["sigma"] = -1f }));
        Assert.True(Assert.IsType<bool>(renderer.Parameters[0]["enabled"]));
        Assert.Equal(2.5f, Assert.IsType<float>(renderer.Parameters[0]["amount"]));
        ui.RegisterElementInstancer("filter-layer", _ => new Behavior(draw =>
        {
            try
            {
                draw.TryDrawLayer(_ => throw new InvalidOperationException("The foreign filter was accepted."), [wrong]);
                throw new InvalidOperationException("The foreign filter was accepted.");
            }
            catch (RmlException) { }
            var before = draw.State;
            Assert.Null(before.Scissor);
            Assert.True(draw.TryDrawLayer(layer =>
            {
                Assert.False(layer.State.TopLayer.IsBaseLayer);
                var scissor = new RmlClip(0, 0, 15, 15);
                layer.IntersectScissor(scissor);
                var transform = Matrix4x4.CreateTranslation(2, 4, 0);
                layer.SetTransform(transform);
                try
                {
                    layer.TryDrawLayer(nested =>
                    {
                        nested.IntersectScissor(new(0, 0, 5, 5));
                        nested.SetTransform(Matrix4x4.Identity);
                        nested.RestoreDrawingState();
                        Assert.Equal(scissor, nested.State.Scissor);
                        Assert.Equal(transform, nested.State.Transform);
                        throw new OperationCanceledException("discard test layer");
                    });
                }
                catch (OperationCanceledException) { }
                Assert.Equal(scissor, layer.State.Scissor);
                Assert.Equal(transform, layer.State.Transform);
                layer.IntersectScissor(new(0, 0, 10, 10));
                layer.SetTransform(Matrix4x4.CreateTranslation(3, 5, 0));
                layer.Draw([new(new(0, 0), new(255, 0, 0)), new(new(1, 0), new(255, 0, 0)),
                    new(new(0, 1), new(255, 0, 0))], [0, 1, 2]);
            }, [second, first], RmlBlendMode.Replace));
            Assert.Equal(before, draw.State);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        var composite = Assert.Single(renderer.Composites);
        Assert.NotEqual((nuint)0, composite.Source);
        Assert.Equal((nuint)0, composite.Destination);
        Assert.Equal(RmlBlendMode.Replace, composite.Blend);
        Assert.Equal(new RmlClip(0, 0, 120, 80), renderer.CompositeScissor);
        Assert.Equal([(nuint)2, 1], composite.Filters);
        Assert.Equal(1, renderer.DrawCount);
        Assert.Empty(renderer.Layers);
        first.Dispose();
        first.Dispose();
        Assert.Equal((nuint)1, Assert.Single(renderer.Released));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedNestedLayerPushKeepsTheEnclosingLayerIntact(bool throwFromBackend)
    {
        var renderer = new Recorder { FailNestedPush = true, ThrowOnPushFailure = throwFromBackend };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("filter-layer", _ => new Behavior(draw =>
        {
            bool composed = draw.TryDrawLayer(layer =>
            {
                Assert.False(layer.TryDrawLayer(_ => throw new InvalidOperationException("A rejected layer drew.")));
                Assert.True(layer.State.TopLayer.Matches(Assert.Single(renderer.Layers)));
            });
            Assert.Equal(!throwFromBackend, composed);
        }));
        using var context = ui.CreateContext("paint-failure", 120, 80);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        if (throwFromBackend)
            Assert.Equal("layer allocation failed", Assert.Throws<InvalidOperationException>(() => context.Render()).Message);
        else
            context.Render();
        Assert.Empty(renderer.Layers);
        Assert.Equal(throwFromBackend ? 0 : 1, renderer.Composites.Count);
    }

    [Fact]
    public void ThrowingDrawDiscardsLayerAndRejectsReleaseDuringItsScope()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("paint-throws", 120, 80);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("custom"));
        var fail = true;
        var expected = new InvalidOperationException("drawing stopped");
        ui.RegisterElementInstancer("filter-layer", _ => new Behavior(draw =>
        {
            draw.TryDrawLayer(_ =>
            {
                Assert.Throws<InvalidOperationException>(filter.Dispose);
                if (fail) throw expected;
            }, [filter]);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Empty(renderer.Layers);
        Assert.Empty(renderer.Composites);
        Assert.Empty(renderer.Released);
        fail = false;
        context.Render();
        Assert.Empty(renderer.Layers);
        Assert.Single(renderer.Composites);
    }

    [Fact]
    public void ScissorRestoreFailureDiscardsTheLayerBeforeCompositing()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("filter-layer", _ => new Behavior(draw =>
        {
            draw.IntersectScissor(new(0, 0, 20, 20));
            var inherited = draw.State.Scissor;
            Assert.NotNull(inherited);
            Assert.False(draw.TryDrawLayer(layer =>
            {
                layer.IntersectScissor(new(0, 0, 10, 10));
                renderer.FailNextRestore = inherited;
            }));
        }));
        using var context = ui.CreateContext("paint-restore-failure", 120, 80);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Equal("scissor restore failed", Assert.Throws<InvalidOperationException>(() => context.Render()).Message);
        Assert.Empty(renderer.Composites);
        Assert.Empty(renderer.Layers);
    }

    private const string Markup = """
        <rml><body><filter-layer style="display:block;width:20px;height:20px;clip:none"/></body></rml>
        """;

    private sealed class Behavior(RmlElementLayerDraw draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlFilterParameterRenderer
    {
        private nuint _nextLayer = 100;
        public List<nuint> Layers { get; } = [];
        public List<nuint> Released { get; } = [];
        public List<IReadOnlyDictionary<string, object?>> Parameters { get; } = [];
        public List<(nuint Source, nuint Destination, RmlBlendMode Blend, nuint[] Filters)> Composites { get; } = [];
        public int DrawCount { get; private set; }
        public bool FailNestedPush { get; init; }
        public bool ThrowOnPushFailure { get; init; }
        public RmlClip? FailNextRestore { get; set; }
        public RmlClip? CompositeScissor { get; private set; }
        private RmlClip? _scissor;

        public nuint PushLayer()
        {
            if (FailNestedPush && Layers.Count > 0)
            {
                if (ThrowOnPushFailure) throw new InvalidOperationException("layer allocation failed");
                return 0;
            }
            var handle = ++_nextLayer;
            Layers.Add(handle);
            return handle;
        }

        public void PopLayer() => Layers.RemoveAt(Layers.Count - 1);
        public void SetScissor(RmlClip? region)
        {
            if (FailNextRestore is { } restore && region == restore)
            {
                FailNextRestore = null;
                throw new InvalidOperationException("scissor restore failed");
            }
            _scissor = region;
        }
        public nuint CompileFilterWithParameters(string name, RmlFilterParameters standardParameters,
            IReadOnlyDictionary<string, object?> parameters)
        {
            if (name != "custom") return 0;
            Parameters.Add(parameters);
            return (nuint)Parameters.Count;
        }

        public void ReleaseFilter(nuint filter) => Released.Add(filter);
        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters)
        {
            CompositeScissor = _scissor;
            Composites.Add((source, destination, blendMode, filters.ToArray()));
        }
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) => DrawCount++;
    }
}
