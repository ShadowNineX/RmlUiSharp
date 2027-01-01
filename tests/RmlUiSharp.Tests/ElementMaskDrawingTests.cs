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
                        inner.ResetDrawingState();
                        Assert.Equal(new RmlElementRenderState(new(40, 30), null, Matrix4x4.Identity, false), inner.State);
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

    [Fact]
    public void ResetDrawingStateKeepsTheLayerAndCheckpointWithoutReplayingTheMask()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
        {
            var inherited = draw.State;
            Assert.True(draw.TryDrawLayer(layer =>
            {
                layer.SetScissor(new(1, 2, 8, 9));
                layer.SetTransform(Matrix4x4.CreateTranslation(3, 5, 0));
                layer.ApplyClipMask(RmlClipMaskOperation.SetInverse, Triangle, [0, 1, 2]);
                var checkpoint = layer.State;
                Assert.False(checkpoint.TopLayer.IsBaseLayer);
                layer.WithDrawingState(scope =>
                {
                    scope.ResetDrawingState();
                    Assert.Equal(checkpoint with { Scissor = null, HasClipMask = false, Transform = Matrix4x4.Identity }, scope.State);
                    Assert.Empty(scope.GetActiveClipMasks());
                    Assert.False(renderer.MaskEnabled);
                    Assert.Null(renderer.Scissor);
                    Assert.Equal(Matrix4x4.Identity, renderer.Transform);
                    Assert.Single(renderer.Masks);
                    var calls = renderer.StateCalls;
                    scope.ResetDrawingState();
                    Assert.Equal(calls, renderer.StateCalls);

                    scope.RestoreDrawingState();
                    Assert.Equal(checkpoint, scope.State);
                    Assert.Equal(RmlClipMaskOperation.SetInverse, Assert.Single(scope.GetActiveClipMasks()).Operation);
                });
                Assert.Equal(checkpoint, layer.State);
            }));
            Assert.Equal(inherited, draw.State);
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal(1, renderer.LayerPushes);
        Assert.Equal(1, renderer.Composites);
        Assert.Equal(2, renderer.Masks.Count);
        Assert.False(renderer.LayerActive);
    }

    [Theory]
    [InlineData("mask")]
    [InlineData("scissor")]
    [InlineData("transform")]
    public void ResetDrawingStateFailureDiscardsTheLayerAndRestoresItsParent(string stage)
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        bool completed = false;
        bool restored = false;
        string? failure = stage;
        ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
        {
            draw.SetScissor(new(1, 2, 8, 9));
            draw.SetTransform(Matrix4x4.CreateTranslation(3, 5, 0));
            draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2]);
            var parent = draw.State;
            try
            {
                draw.TryDrawLayer(layer =>
                {
                    renderer.FailNextChange = failure;
                    layer.ResetDrawingState();
                    completed = true;
                });
            }
            finally
            {
                restored = draw.State == parent && renderer.MaskEnabled &&
                    renderer.Scissor == parent.Scissor && renderer.Transform == parent.Transform;
            }
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(renderer.ExpectedFailure, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.False(completed);
        Assert.True(restored);
        Assert.False(renderer.LayerActive);
        Assert.Equal(0, renderer.Composites);
        failure = null;
        context.Render();
        Assert.True(completed);
        Assert.True(restored);
        Assert.Equal(1, renderer.Composites);
        Assert.False(renderer.LayerActive);
    }

    [Fact]
    public void SavedDrawingStateRejectsExpiredCallbacksAndReusedLayerHandlesWithoutMutating()
    {
        RmlElementDrawingState expired = default;
        int callbacks = 0;
        for (int session = 0; session < 2; session++)
        {
            var renderer = new Recorder();
            using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
            ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
            {
                var parent = draw.CaptureDrawingState();
                if (callbacks++ == 0) expired = parent;
                draw.SetScissor(new(0, 0, 10, 10));
                int calls = renderer.StateCalls;
                Assert.False(draw.TryApplyDrawingState(default));
                if (callbacks > 1) Assert.False(draw.TryApplyDrawingState(expired));
                Assert.Equal(calls, renderer.StateCalls);

                RmlElementDrawingState child = default;
                Assert.True(draw.TryDrawOffscreenLayer(layer =>
                {
                    child = layer.CaptureDrawingState();
                    Assert.False(layer.TryApplyDrawingState(parent));
                    layer.SetScissor(null);
                    var outsideClear = layer.CaptureDrawingState();
                    Assert.True(layer.TryApplyDrawingState(child));
                    int before = renderer.StateCalls;
                    Assert.False(layer.TryApplyDrawingState(outsideClear));
                    Assert.Equal(before, renderer.StateCalls);
                }));
                Assert.False(draw.TryApplyDrawingState(child));
                Assert.True(draw.TryDrawOffscreenLayer(replacement =>
                {
                    var current = replacement.CaptureDrawingState();
                    Assert.False(replacement.TryApplyDrawingState(child));
                    Assert.True(replacement.TryApplyDrawingState(current));
                }));
                Assert.True(draw.TryApplyDrawingState(parent));
                Assert.Null(draw.State.Scissor);
            }));
            using var context = ui.CreateContext("canvas", 40, 30);
            using var document = context.LoadDocumentFromMemory(Markup).Show();
            context.Update().Render();
            context.Render();
            Assert.False(renderer.LayerActive);
        }
        Assert.Equal(4, callbacks);
    }

    [Fact]
    public void ActiveClipMaskSnapshotCopiesInheritedAndCustomMasksWithoutRendererCalls()
    {
        var renderer = new Recorder();
        IReadOnlyList<RmlElementClipMaskSnapshot> snapshots = [];
        var maskTransform = Matrix4x4.CreateTranslation(3, 5, 0);
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            ui.RegisterElementInstancer("mask-draw", _ => new Behavior(draw =>
            {
                Assert.True(draw.State.HasClipMask);
                var inherited = Assert.Single(draw.GetActiveClipMasks());
                Assert.Equal(RmlClipMaskOperation.Set, inherited.Operation);
                Assert.Null(inherited.Transform);
                Assert.False(inherited.Mesh.IsEmpty);
                draw.ApplyClipMask(RmlClipMaskOperation.Intersect, Triangle, [0, 1, 2], new(2.4f, 1.4f), maskTransform);

                var state = draw.State;
                var maskCalls = renderer.Masks.Count;
                var stateCalls = renderer.StateCalls;
                var saved = draw.CaptureDrawingState();
                snapshots = draw.GetActiveClipMasks();
                Assert.Equal(state, draw.State);
                Assert.Equal(maskCalls, renderer.Masks.Count);
                Assert.Equal(stateCalls, renderer.StateCalls);
                Assert.Equal(0, renderer.LayerPushes);
                Assert.Collection(snapshots,
                    clip =>
                    {
                        Assert.Equal(inherited.Operation, clip.Operation);
                        Assert.Equal(inherited.Translation, clip.Translation);
                        Assert.Equal(inherited.Transform, clip.Transform);
                        Assert.Equal(inherited.Mesh.Vertices.ToArray(), clip.Mesh.Vertices.ToArray());
                        Assert.Equal(inherited.Mesh.Indices.ToArray(), clip.Mesh.Indices.ToArray());
                    },
                    clip =>
                    {
                        Assert.Equal(RmlClipMaskOperation.Intersect, clip.Operation);
                        Assert.Equal(new Vector2(2, 1), clip.Translation);
                        Assert.Equal<Matrix4x4?>(maskTransform, clip.Transform);
                    });
                draw.DisableClipMask();
                Assert.Empty(draw.GetActiveClipMasks());
                Assert.True(draw.TryApplyDrawingState(saved));
                Assert.Equal(state, draw.State);
                Assert.Equal(snapshots.Select(mask => mask.Translation), draw.GetActiveClipMasks().Select(mask => mask.Translation));
            }));
            using var context = ui.CreateContext("canvas", 40, 30);
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                body {margin:0;}
                #clip {display:block;width:12px;height:12px;border-radius:4px;overflow:hidden;}
                mask-draw {display:block;width:24px;height:12px;}
                </style></head><body><div id="clip"><mask-draw/></div></body></rml>
                """).Show();
            context.Update().Render();
        }

        Assert.Equal(2, snapshots.Count);
        Assert.Equal(Triangle, snapshots[1].Mesh.Vertices.ToArray());
        Assert.Equal([0, 1, 2], snapshots[1].Mesh.Indices.ToArray());
    }

    [Fact]
    public void QueryingATransformedClipCopiesMaskWithoutChangingDrawingState()
    {
        var renderer = new Recorder();
        RmlElement target = null!, plain = null!, foreign = null!;
        RmlElementClippingSnapshot? savedClipping = null;
        int beforeTarget = 0, afterTarget = 0;
        using (var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build())
        {
            ui.RegisterElementInstancer("before-clip", _ => new Behavior(draw =>
            {
                beforeTarget++;
                Assert.Null(draw.GetElementClipping(target, forceClipSelf: true));
            }));
            ui.RegisterElementInstancer("after-clip", _ => new Behavior(draw =>
            {
                afterTarget++;
                draw.SetScissor(new RmlClip(1, 1, 20, 15));
                draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2]);
                var previousState = draw.State;
                var stateCalls = renderer.StateCalls;
                var maskCalls = renderer.Masks.Count;

                Assert.Null(draw.GetElementClipping(foreign, forceClipSelf: true));
                var unclipped = Assert.IsType<RmlElementClippingSnapshot>(draw.GetElementClipping(plain));
                Assert.Null(unclipped.Scissor);
                Assert.Empty(unclipped.Masks);
                var rectangle = Assert.IsType<RmlElementClippingSnapshot>(draw.GetElementClipping(plain, forceClipSelf: true));
                Assert.Equal(new RmlClip(12, 6, 8, 8), rectangle.Scissor);
                Assert.Empty(rectangle.Masks);
                savedClipping = Assert.IsType<RmlElementClippingSnapshot>(draw.GetElementClipping(target, forceClipSelf: true));
                Assert.Null(savedClipping.Scissor);
                var mask = Assert.Single(savedClipping.Masks);
                Assert.Equal(RmlClipMaskOperation.Set, mask.Operation);
                Assert.Equal(Matrix4x4.CreateTranslation(8, 4, 0), mask.Transform);
                Assert.False(mask.Mesh.IsEmpty);

                Assert.Equal(previousState, draw.State);
                Assert.Equal(stateCalls, renderer.StateCalls);
                Assert.Equal(maskCalls, renderer.Masks.Count);
                Assert.Equal(Triangle, Assert.Single(draw.GetActiveClipMasks()).Mesh.Vertices.ToArray());

                Assert.True(draw.TryApplyElementClipping(target, forceClipSelf: true));
                Assert.Equal(savedClipping.Scissor, draw.State.Scissor);
                var applied = Assert.Single(draw.GetActiveClipMasks());
                Assert.Equal(mask.Operation, applied.Operation);
                Assert.Equal(mask.Translation, applied.Translation);
                Assert.Equal(mask.Transform, applied.Transform);
                Assert.Equal(mask.Mesh.Vertices.ToArray(), applied.Mesh.Vertices.ToArray());
                Assert.Equal(mask.Mesh.Indices.ToArray(), applied.Mesh.Indices.ToArray());
                Assert.True(renderer.Masks.Count > maskCalls);
            }));

            using var context = ui.CreateContext("clip-query", 40, 30);
            using var foreignContext = ui.CreateContext("foreign-clip-query", 40, 30);
            using var foreignDocument = foreignContext.LoadDocumentFromMemory("<rml><body><div id='foreign'/></body></rml>").Show();
            foreign = foreignDocument["foreign"];
            foreignContext.Update().Render();
            using var document = context.LoadDocumentFromMemory("""
                <rml><head><style>
                    body { margin: 0; }
                    before-clip, after-clip { position: absolute; width: 40px; height: 30px; clip: none; }
                    before-clip { z-index: 0; }
                    after-clip { z-index: 2; }
                    #target, #plain { position: absolute; width: 8px; height: 8px; z-index: 1; }
                    #target { left: 0; top: 0; transform: translate(8px, 4px); border-radius: 4px; }
                    #plain { left: 12px; top: 6px; }
                </style></head><body><before-clip/><div id="target"/><div id="plain"/><after-clip/></body></rml>
                """).Show();
            target = document["target"];
            plain = document["plain"];
            context.Update().Render();
        }

        Assert.Equal(1, beforeTarget);
        Assert.Equal(1, afterTarget);
        Assert.False(Assert.Single(Assert.IsType<RmlElementClippingSnapshot>(savedClipping).Masks).Mesh.IsEmpty);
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
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public string? FailNextChange { get; set; }
        public RmlClip? Scissor { get; private set; }
        public bool MaskEnabled { get; private set; }
        public bool LayerActive { get; private set; }
        public int Composites { get; private set; }
        public int LayerPushes { get; private set; }
        public int StateCalls { get; private set; }
        public bool FailOnMask { get; set; }
        public InvalidOperationException ExpectedFailure { get; } = new("The renderer rejected a state update.");
        public List<(RmlClipMaskOperation Operation, RmlVertex[] Vertices, int[] Indices,
            Vector2 Translation, Matrix4x4 Transform)> Masks { get; } = [];

        private void RecordChange(string stage)
        {
            StateCalls++;
            if (FailNextChange != stage) return;
            FailNextChange = null;
            throw ExpectedFailure;
        }

        public void SetScissor(RmlClip? region)
        {
            RecordChange("scissor");
            Scissor = region;
        }

        public void SetTransform(Matrix4x4 transform)
        {
            RecordChange("transform");
            Transform = transform;
        }

        public void EnableClipMask(bool enable)
        {
            RecordChange("mask");
            MaskEnabled = enable;
        }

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
            Masks.Add((operation, vertices.ToArray(), indices.ToArray(), translation, Transform));
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
