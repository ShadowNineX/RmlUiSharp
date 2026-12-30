using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ExplicitLayerCompositeTests
{
    [Fact]
    public void CompositesThroughThreeActiveLayersWithoutChangingTheStack()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("paint", 120, 80);
        using var foreign = ui.CreateContext("foreign", 120, 80, new Recorder());
        var manager = context.GetRenderManager();
        using var first = Assert.IsType<RmlCompiledFilter>(manager.CompileFilter("custom"));
        using var second = Assert.IsType<RmlCompiledFilter>(manager.CompileFilter("custom"));
        using var wrong = Assert.IsType<RmlCompiledFilter>(foreign.GetRenderManager().CompileFilter("custom"));
        var current = RmlElementLayerTarget.Current;
        var parent = RmlElementLayerTarget.Parent;
        var grandparent = RmlElementLayerTarget.AtDepth(2);
        var root = RmlElementLayerTarget.Base;
        Assert.Throws<ArgumentOutOfRangeException>(() => RmlElementLayerTarget.AtDepth(-1));

        ui.RegisterElementInstancer("composite-layer", _ => new Behavior(draw =>
        {
            var before = draw.State;
            Assert.False(draw.TryCompositeLayers(parent, root));
            Assert.True(draw.TryDrawOffscreenLayer(outer =>
            {
                Assert.True(outer.TryDrawOffscreenLayer(middle =>
                {
                    Assert.True(middle.TryDrawOffscreenLayer(inner =>
                    {
                        var active = inner.State;
                        Assert.True(active.TopLayer.Matches(3));
                        Assert.True(active.NextLayer.Matches(2));
                        Assert.True(inner.TryCompositeLayers(current, grandparent, [second, first], RmlBlendMode.Replace));
                        Assert.True(inner.TryCompositeLayers(grandparent, current));
                        Assert.True(inner.TryCompositeLayers(parent, root));
                        Assert.True(inner.TryCompositeLayers(current, current, [first], RmlBlendMode.Replace));
                        Assert.True(inner.TryCompositeLayers(root, parent));
                        try
                        {
                            inner.TryCompositeLayers(current, root, [wrong]);
                            Assert.Fail("A filter from a different render manager was accepted.");
                        }
                        catch (RmlException) { }
                        Assert.Equal(active, inner.State);
                    }));
                    Assert.False(middle.TryCompositeLayers(RmlElementLayerTarget.AtDepth(3), root));
                    // This renderer recycles handle 3 after each pop. The selector resolves the new stack.
                    Assert.True(middle.TryDrawOffscreenLayer(replacement =>
                        Assert.True(replacement.TryCompositeLayers(current, grandparent))));
                }));
            }));
            Assert.Equal(before, draw.State);
        }));

        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal([(3u, 1u), (1u, 3u), (2u, 0u), (3u, 3u), (0u, 2u), (3u, 1u)],
            renderer.Composites.Select(call => ((uint)call.Source, (uint)call.Destination)));
        Assert.Equal([(nuint)2, 1], renderer.Composites[0].Filters);
        Assert.Equal(RmlBlendMode.Replace, renderer.Composites[0].Blend);
        Assert.Equal(RmlBlendMode.Blend, renderer.Composites[1].Blend);
        Assert.All(renderer.Composites, call => Assert.Equal(new RmlClip(0, 0, 120, 80), call.Scissor));
        Assert.Empty(renderer.Layers);
        Assert.Null(renderer.Scissor);
    }

    [Fact]
    public void RejectsPixelsOutsideTheLayerClearAndFiltersThatCanSampleThem()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("clipped", 120, 80);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("custom"));
        var current = RmlElementLayerTarget.Current;
        var root = RmlElementLayerTarget.Base;
        ui.RegisterElementInstancer("composite-layer", _ => new Behavior(draw =>
        {
            draw.SetScissor(new(8, 9, 20, 20));
            Assert.True(draw.TryDrawOffscreenLayer(layer =>
            {
                layer.IntersectScissor(new(9, 10, 4, 4));
                Assert.True(layer.TryCompositeLayers(current, root));
                Assert.False(layer.TryCompositeLayers(current, root, [filter]));
                layer.SetScissor(null);
                Assert.False(layer.TryCompositeLayers(current, root));
                Assert.False(layer.TryCompositeLayers(root, current));
                layer.SetScissor(new(8, 9, 0, 0));
                Assert.False(layer.TryCompositeLayers(current, root));
            }));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal(new RmlClip(9, 10, 4, 4), Assert.Single(renderer.Composites).Scissor);
        Assert.Empty(renderer.Layers);
    }

    [Fact]
    public void SelectsTheTwoInheritedNativeDestinations()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("inherited", 120, 80);
        var current = RmlElementLayerTarget.Current;
        ui.RegisterElementInstancer("composite-layer", _ => new Behavior(draw =>
        {
            Assert.True(draw.State.TopLayer.Matches(3));
            Assert.True(draw.State.NextLayer.Matches(2));
            Assert.True(draw.TryDrawOffscreenLayer(layer =>
            {
                Assert.True(layer.TryCompositeLayers(current, RmlElementLayerTarget.Parent, blendMode: RmlBlendMode.Replace));
                Assert.True(layer.TryCompositeLayers(current, RmlElementLayerTarget.AtDepth(2), blendMode: RmlBlendMode.Replace));
                Assert.False(layer.TryCompositeLayers(current, RmlElementLayerTarget.AtDepth(3)));
                Assert.False(layer.TryCompositeLayers(RmlElementLayerTarget.Parent, current));
                Assert.False(layer.TryCompositeLayers(RmlElementLayerTarget.AtDepth(2), current));
            }));
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body>
                <div style="width:60px;height:60px;filter:opacity(0.7)">
                    <div style="width:50px;height:50px;filter:opacity(0.7)">
                        <div style="width:40px;height:40px;filter:opacity(0.7)">
                            <composite-layer style="display:block;width:20px;height:20px;clip:none"/>
                        </div>
                    </div>
                </div>
            </body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal([(4u, 3u), (4u, 2u)], renderer.Composites.Where(call => call.Blend == RmlBlendMode.Replace)
            .Select(call => ((uint)call.Source, (uint)call.Destination)));
        Assert.Empty(renderer.Layers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RestoresTheScissorAndPopsTheLayerAfterCallbackFailure(bool failWhileSettingScissor)
    {
        var expected = new InvalidOperationException("backend rejected the composite");
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var fail = true;
        ui.RegisterElementInstancer("composite-layer", _ => new Behavior(draw =>
        {
            bool completed = draw.TryDrawOffscreenLayer(layer =>
            {
                if (fail)
                {
                    if (failWhileSettingScissor) renderer.ScissorFailure = expected;
                    else renderer.CompositeFailure = expected;
                }
                Assert.Equal(!fail, layer.TryCompositeLayers(RmlElementLayerTarget.Current, RmlElementLayerTarget.Base));
                Assert.Null(layer.State.Scissor);
            });
            Assert.Equal(!fail, completed);
        }));

        using var context = ui.CreateContext("failure", 120, 80);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Empty(renderer.Composites);
        Assert.Empty(renderer.Layers);
        Assert.Null(renderer.Scissor);
        fail = false;
        context.Render();
        Assert.Single(renderer.Composites);
        Assert.Empty(renderer.Layers);
        Assert.Null(renderer.Scissor);
    }

    private const string Markup = """
        <rml><body><composite-layer style="display:block;width:20px;height:20px;clip:none"/></body></rml>
        """;

    private sealed class Behavior(RmlElementLayerDraw draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlRenderer
    {
        private nuint _nextFilter;
        public List<nuint> Layers { get; } = [];
        public RmlClip? Scissor { get; private set; }
        public Exception? ScissorFailure { get; set; }
        public Exception? CompositeFailure { get; set; }
        public List<(nuint Source, nuint Destination, RmlBlendMode Blend, nuint[] Filters, RmlClip? Scissor)> Composites { get; } = [];

        public nuint PushLayer()
        {
            var handle = (nuint)(Layers.Count + 1);
            Layers.Add(handle);
            return handle;
        }

        public void PopLayer() => Layers.RemoveAt(Layers.Count - 1);

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }

        public nuint CompileFilter(string name, RmlFilterParameters parameters) =>
            name is "custom" or "opacity" ? ++_nextFilter : 0;

        public void SetScissor(RmlClip? region)
        {
            if (region is not null && ScissorFailure is { } failure)
            {
                ScissorFailure = null;
                throw failure;
            }
            Scissor = region;
        }

        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters)
        {
            if (CompositeFailure is { } failure)
            {
                CompositeFailure = null;
                throw failure;
            }
            Assert.True(source == 0 || Layers.Contains(source));
            Assert.True(destination == 0 || Layers.Contains(destination));
            Composites.Add((source, destination, blendMode, filters.ToArray(), Scissor));
        }
    }
}
