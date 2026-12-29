using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementMaskDrawingTests
{
    [Fact]
    public void ReplacingAndDisablingScissorClampsToTheViewportAndRestoresTheCallbackState()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
        {
            var inherited = draw.State.Scissor;
            Assert.Null(inherited);
            draw.SetScissor(new(2, -4, int.MaxValue, int.MaxValue));
            Assert.Equal(new RmlClip(2, 0, 38, 30), draw.State.Scissor);
            var clipped = draw.State.Scissor;
            draw.IntersectScissor(new(3, 5, 6, 8));
            Assert.Equal(new RmlClip(3, 5, 6, 8), draw.State.Scissor);
            draw.SetScissor(clipped);
            Assert.Equal(clipped, draw.State.Scissor);
            draw.SetScissor(null);
            Assert.Null(draw.State.Scissor);
            draw.SetScissor(new(2, 3, 4, 5));
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Null(renderer.Scissor);
    }

    [Fact]
    public void MaskReplacementIntersectionAndNestedRestorationReplayNativeGeometry()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var transform = Matrix4x4.CreateTranslation(3, 4, 0);
        var offset = new Vector2(2.4f, 1.4f);
        ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
        {
            Assert.False(draw.State.HasClipMask);
            draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2], offset, transform);
            Assert.True(draw.State.HasClipMask);
            Assert.True(draw.TryDrawLayer(layer =>
            {
                layer.ApplyClipMask(RmlClipMaskOperation.Intersect, Triangle, [0, 1, 2]);
                Assert.True(layer.State.HasClipMask);
                layer.ApplyClipMask(RmlClipMaskOperation.SetInverse, Triangle, [0, 1, 2]);
                layer.RestoreDrawingState();
                Assert.True(layer.State.HasClipMask);
            }));
            Assert.True(draw.State.HasClipMask);
            draw.DisableClipMask();
            Assert.False(draw.State.HasClipMask);
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal([RmlClipMaskOperation.Set, RmlClipMaskOperation.Set, RmlClipMaskOperation.Intersect,
            RmlClipMaskOperation.SetInverse, RmlClipMaskOperation.Set], renderer.Masks.Select(call => call.Operation));
        Assert.All(renderer.Masks, call =>
        {
            Assert.Equal(Triangle, call.Vertices);
            Assert.Equal([0, 1, 2], call.Indices);
        });
        Assert.Equal(transform, renderer.Masks[0].Transform);
        Assert.Equal(new Vector2(2, 1), renderer.Masks[0].Translation);
        Assert.Equal(Matrix4x4.Identity, renderer.Masks[2].Transform);
        Assert.Equal(transform, renderer.Masks[^1].Transform);
        Assert.False(renderer.MaskEnabled);
        Assert.False(renderer.LayerActive);
    }

    [Fact]
    public void ScissorExpansionAndWiderLayerRestorationReplayTheExistingMask()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
        {
            var narrow = new RmlClip(1, 1, 10, 10);
            draw.SetScissor(narrow);
            draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2]);
            draw.SetScissor(narrow);
            Assert.Single(renderer.Masks);
            draw.SetScissor(new(0, 0, 20, 20));
            Assert.Equal(2, renderer.Masks.Count);
            draw.SetScissor(null);
            Assert.Equal(3, renderer.Masks.Count);
            Assert.True(draw.TryDrawLayer(layer => layer.SetScissor(narrow)));
            Assert.Equal(4, renderer.Masks.Count);
            Assert.True(draw.State.HasClipMask);
            Assert.Null(draw.State.Scissor);
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.All(renderer.Masks, call => Assert.Equal(RmlClipMaskOperation.Set, call.Operation));
        Assert.False(renderer.MaskEnabled);
    }

    [Fact]
    public void MaskReplayFailureDuringLayerRestoreSkipsCompositeAndCleansUp()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
        {
            draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2]);
            Assert.False(draw.TryDrawLayer(layer =>
            {
                layer.ApplyClipMask(RmlClipMaskOperation.SetInverse, Triangle, [0, 1, 2]);
                renderer.FailOnMask = true;
            }));
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(renderer.ExpectedFailure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Equal(0, renderer.Composites);
        Assert.False(renderer.LayerActive);
        Assert.False(renderer.MaskEnabled);
    }

    [Fact]
    public void InvalidIntersectionAndMaskCallbackFailureLeaveTheCanvasRecoverable()
    {
        var renderer = new Recorder { FailOnMask = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
        {
            // A ref-struct context cannot be captured in an Assert.Throws delegate.
            try
            {
                draw.ApplyClipMask(RmlClipMaskOperation.Intersect, Triangle, [0, 1, 2]);
                throw new InvalidOperationException("The empty intersection was accepted.");
            }
            catch (RmlException) { }
            draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2]);
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(renderer.ExpectedFailure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.False(renderer.MaskEnabled);
        renderer.FailOnMask = false;
        context.Render();
        Assert.Equal(RmlClipMaskOperation.Set, Assert.Single(renderer.Masks).Operation);
        Assert.False(renderer.MaskEnabled);
    }

    [Fact]
    public void NestedDrawingStateRestoresRetainedClippingAndTransformWithoutPushingALayer()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var wide = new RmlClip(0, 0, 20, 20);
        var narrow = new RmlClip(1, 1, 10, 10);
        var drawTransform = Matrix4x4.CreateTranslation(3, 5, 0);
        var outerMaskTransform = Matrix4x4.CreateScale(2);
        var innerMaskTransform = Matrix4x4.CreateScale(3);
        var error = new InvalidOperationException("The nested drawing failed.");
        ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
        {
            draw.SetScissor(wide);
            draw.SetTransform(drawTransform);
            draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2], transform: outerMaskTransform);
            var parent = draw.State;
            draw.WithDrawingState(scope =>
            {
                scope.SetScissor(narrow);
                scope.SetTransform(Matrix4x4.CreateTranslation(7, 9, 0));
                scope.ApplyClipMask(RmlClipMaskOperation.SetInverse, Triangle, [0, 1, 2], transform: innerMaskTransform);
                var checkpoint = scope.State;
                try
                {
                    scope.WithDrawingState(inner =>
                    {
                        inner.DisableClipMask();
                        inner.SetScissor(null);
                        inner.SetTransform(Matrix4x4.Identity);
                        throw error;
                    });
                    throw new InvalidOperationException("The nested draw exception was swallowed.");
                }
                catch (InvalidOperationException thrown) { Assert.Same(error, thrown); }
                Assert.Equal(checkpoint, scope.State);

                scope.RestoreDrawingState();
                Assert.Equal(parent, scope.State);
                scope.SetScissor(narrow);
            });
            Assert.Equal(parent, draw.State);
            draw.Draw(Triangle, [0, 1, 2]);
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();

        Assert.Equal(0, renderer.LayerPushes);
        Assert.Equal([RmlClipMaskOperation.Set, RmlClipMaskOperation.SetInverse, RmlClipMaskOperation.SetInverse,
            RmlClipMaskOperation.Set, RmlClipMaskOperation.Set], renderer.Masks.Select(call => call.Operation));
        Assert.Equal([outerMaskTransform, innerMaskTransform, innerMaskTransform, outerMaskTransform, outerMaskTransform],
            renderer.Masks.Select(call => call.Transform));
        Assert.False(renderer.MaskEnabled);
        Assert.Null(renderer.Scissor);
    }

    private const string Markup = """
        <rml><body style="margin:0"><mask-draw style="display:block;width:20px;height:20px;clip:none"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(1, 0), new(255, 0, 0)), new(new(0, 1), new(255, 0, 0))];

    private delegate void DrawCallback(RmlElementRenderContext context);
    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlRenderer
    {
        private Matrix4x4 _transform = Matrix4x4.Identity;
        public RmlClip? Scissor { get; private set; }
        public bool MaskEnabled { get; private set; }
        public bool LayerActive { get; private set; }
        public int Composites { get; private set; }
        public int LayerPushes { get; private set; }
        public bool FailOnMask { get; set; }
        public InvalidOperationException ExpectedFailure { get; } = new("The mask upload failed.");
        public List<(RmlClipMaskOperation Operation, RmlVertex[] Vertices, int[] Indices,
            Vector2 Translation, Matrix4x4 Transform)> Masks { get; } = [];

        public void SetScissor(RmlClip? region) => Scissor = region;
        public void SetTransform(Matrix4x4 transform) => _transform = transform;
        public void EnableClipMask(bool enable) => MaskEnabled = enable;
        public nuint PushLayer()
        {
            LayerActive = true;
            LayerPushes++;
            return 7;
        }
        public void PopLayer() => LayerActive = false;
        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters) => Composites++;

        public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices,
            Vector2 translation)
        {
            Assert.True(MaskEnabled);
            if (FailOnMask) throw ExpectedFailure;
            Masks.Add((operation, vertices.ToArray(), indices.ToArray(), translation, _transform));
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
