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
    public void SelectsInheritedNativeLayersBeyondTheTopAndNextHandles()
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
                Assert.True(layer.TryCompositeLayers(current, RmlElementLayerTarget.AtDepth(3), blendMode: RmlBlendMode.Replace));
                Assert.True(layer.TryCompositeLayers(RmlElementLayerTarget.Parent, current, blendMode: RmlBlendMode.Replace));
                Assert.True(layer.TryCompositeLayers(RmlElementLayerTarget.AtDepth(3), current, blendMode: RmlBlendMode.Replace));
                Assert.False(layer.TryCompositeLayers(current, RmlElementLayerTarget.AtDepth(5)));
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
        Assert.Equal([(4u, 3u), (4u, 2u), (4u, 1u), (3u, 4u), (1u, 4u)],
            renderer.Composites.Where(call => call.Blend == RmlBlendMode.Replace)
            .Select(call => ((uint)call.Source, (uint)call.Destination)));
        Assert.Empty(renderer.Layers);
    }

    [Fact]
    public void NativeLayerUsesItsPushTimeScissorAfterTheCallbackExpandsItsOwnScissor()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("native-clip", 120, 80);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("custom"));
        var current = RmlElementLayerTarget.Current;
        var parent = RmlElementLayerTarget.Parent;
        var clearBounds = new RmlClip(0, 0, 20, 20);
        // The clipped sibling renders before the filter enters and pushes its native layer.
        ui.RegisterElementInstancer("clip-seed", _ => new Behavior(draw => Assert.Equal(clearBounds, draw.State.Scissor)));
        ui.RegisterElementInstancer("composite-layer", _ => new Behavior(draw =>
        {
            Assert.Equal(clearBounds, Assert.Single(renderer.PushScissors));
            draw.SetScissor(null);
            Assert.True(draw.TryDrawOffscreenLayer(layer =>
            {
                Assert.False(layer.TryCompositeLayers(current, parent));
                Assert.False(layer.TryCompositeLayers(parent, current));
                layer.SetScissor(new(2, 2, 10, 10));
                Assert.True(layer.TryCompositeLayers(current, parent, [filter]));
                Assert.True(layer.TryCompositeLayers(parent, current));
                Assert.False(layer.TryCompositeLayers(parent, current, [filter]));
            }));
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
                <div style="position:absolute;left:0;top:0;z-index:0;width:20px;height:20px;overflow:hidden;clip:always">
                    <clip-seed style="display:block;width:60px;height:10px;"/>
                    <div style="width:40px;height:40px;filter:opacity(0.7)">
                        <composite-layer style="display:block;width:20px;height:20px;clip:none"/>
                    </div>
                </div>
            </body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal([(2u, 1u), (1u, 2u), (1u, 0u)],
            renderer.Composites.Select(call => ((uint)call.Source, (uint)call.Destination)));
        Assert.Empty(renderer.Layers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BaseSelfCompositeNeedsALayerCapabilityOrAnActiveLayer(bool declaresLayers)
    {
        var renderer = new Recorder { DeclaresLayers = declaresLayers };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("base", 120, 80);
        var root = RmlElementLayerTarget.Base;
        ui.RegisterElementInstancer("composite-layer", _ => new Behavior(draw =>
        {
            Assert.Equal(declaresLayers, draw.TryCompositeLayers(root, root));
            Assert.True(draw.TryDrawOffscreenLayer(layer => Assert.True(layer.TryCompositeLayers(root, root))));
            Assert.Equal(declaresLayers, draw.TryCompositeLayers(root, root));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal(declaresLayers ? 3 : 1, renderer.Composites.Count);
    }

    [Fact]
    public void RejectsOverlappingHandlesAndRecoversAfterTheDeeperLayerPops()
    {
        var renderer = new Recorder { OverlapLayers = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("duplicate", 120, 80);
        var current = RmlElementLayerTarget.Current;
        var parent = RmlElementLayerTarget.Parent;
        var root = RmlElementLayerTarget.Base;
        ui.RegisterElementInstancer("composite-layer", _ => new Behavior(draw =>
        {
            Assert.True(draw.TryDrawOffscreenLayer(outer =>
            {
                Assert.True(outer.TryDrawOffscreenLayer(inner =>
                {
                    Assert.False(inner.TryCompositeLayers(current, root));
                    Assert.False(inner.TryCompositeLayers(root, parent));
                    Assert.False(inner.TryApplyDrawingState(inner.CaptureDrawingState()));
                }));
                Assert.True(outer.TryCompositeLayers(current, root));
            }));
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal((1u, 0u), renderer.Composites.Select(call => ((uint)call.Source, (uint)call.Destination)).Single());
        Assert.Empty(renderer.Layers);
    }

    [Fact]
    public void AZeroNativePushIsUnavailableAndDoesNotAliasTheBaseLayer()
    {
        var renderer = new Recorder { FailFirstNativePush = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("zero-layer", 120, 80);
        var current = RmlElementLayerTarget.Current;
        var parent = RmlElementLayerTarget.Parent;
        var root = RmlElementLayerTarget.Base;
        ui.RegisterElementInstancer("composite-layer", _ => new Behavior(draw =>
        {
            Assert.False(draw.TryCompositeLayers(current, root));
            Assert.False(draw.TryApplyDrawingState(draw.CaptureDrawingState()));
            Assert.True(draw.TryDrawOffscreenLayer(layer =>
            {
                Assert.False(layer.TryCompositeLayers(current, parent, blendMode: RmlBlendMode.Replace));
                Assert.True(layer.TryCompositeLayers(current, root, blendMode: RmlBlendMode.Replace));
            }));
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body><div style="width:60px;height:60px;filter:opacity(0.7)">
                <composite-layer style="display:block;width:20px;height:20px;clip:none"/>
            </div></body></rml>
            """).Show();
        context.Update().Render();
        var explicitComposite = Assert.Single(renderer.Composites, call => call.Blend == RmlBlendMode.Replace);
        Assert.Equal((2u, 0u), ((uint)explicitComposite.Source, (uint)explicitComposite.Destination));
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
        public List<RmlClip?> PushScissors { get; } = [];
        public bool DeclaresLayers { get; init; }
        public bool OverlapLayers { get; init; }
        public bool FailFirstNativePush { get; init; }
        public RmlRendererCapabilities Capabilities => DeclaresLayers ? RmlRendererCapabilities.Layers : RmlRendererCapabilities.None;
        public RmlClip? Scissor { get; private set; }
        public Exception? ScissorFailure { get; set; }
        public Exception? CompositeFailure { get; set; }
        public List<(nuint Source, nuint Destination, RmlBlendMode Blend, nuint[] Filters, RmlClip? Scissor)> Composites { get; } = [];

        public nuint PushLayer()
        {
            PushScissors.Add(Scissor);
            nuint handle = (nuint)(Layers.Count + 1);
            if (OverlapLayers) handle = 1;
            if (FailFirstNativePush && PushScissors.Count == 1) handle = 0;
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
