using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class RetainedClipMaskListTests
{
    private const string Markup = """
        <rml><body style="margin:0"><retained-mask-list style="display:block;width:20px;height:20px;clip:none"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(16, 0), new(255, 0, 0)), new(new(0, 16), new(255, 0, 0))];
    private static readonly int[] Indices = [0, 1, 2];

    [Fact]
    public void UpdatesTheWholeListOnceAndRestoresRetainedTransformsAfterAnInnerLayer()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        var manager = context.GetRenderManager();
        using var first = manager.MakeGeometry(new(Triangle, Indices));
        using var intersection = manager.MakeGeometry(new(Triangle, Indices));
        var transform = Matrix4x4.CreateScale(2);
        var layerTransform = Matrix4x4.CreateTranslation(7, 9, 0);
        var drawTransform = Matrix4x4.CreateTranslation(3, 5, 0);
        ui.RegisterElementInstancer("retained-mask-list", _ => new Behavior(draw =>
        {
            draw.SetScissor(new(0, 0, 20, 20));
            draw.SetTransform(drawTransform);
            draw.SetClipMasks([new(first, RmlClipMaskOperation.Set),
                new(intersection, RmlClipMaskOperation.Intersect, new(2.4f, 1.4f), transform)]);
            Assert.Equal(2, renderer.Masks.Count);
            Assert.Equal(drawTransform, renderer.Transform);
            Assert.True(draw.TryDrawOffscreenLayer(layer =>
                layer.SetClipMasks([new(intersection, RmlClipMaskOperation.SetInverse, Transform: layerTransform)])));
            Assert.True(draw.State.HasClipMask);
            Assert.Equal(drawTransform, renderer.Transform);
            draw.SetClipMasks([]);
            Assert.False(draw.State.HasClipMask);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render();

        Assert.Equal(2, renderer.Compiles);
        var baseMask = new MaskDraw(RmlClipMaskOperation.Set, 1, Vector2.Zero, Matrix4x4.Identity);
        var narrowMask = new MaskDraw(RmlClipMaskOperation.Intersect, 2, new(2, 1), transform);
        Assert.Equal(new[] { baseMask, narrowMask,
            new MaskDraw(RmlClipMaskOperation.SetInverse, 2, Vector2.Zero, layerTransform), baseMask, narrowMask }, renderer.Masks);
        Assert.False(renderer.MaskEnabled);
        Assert.Equal(0, renderer.LayerDepth);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
        first.Dispose();
        intersection.Dispose();
        Assert.Equal(new nuint[] { 1, 2 }, renderer.Released);
    }

    [Fact]
    public void SavedDrawingStateReusesCompiledMasksAtTheirAbsoluteOffsets()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var first = context.GetRenderManager().MakeGeometry(new(Triangle, Indices));
        using var second = context.GetRenderManager().MakeGeometry(new(Triangle, Indices));
        var maskTransform = Matrix4x4.CreateScale(2);
        var drawTransform = Matrix4x4.CreateTranslation(3, 5, 0);
        ui.RegisterElementInstancer("retained-mask-list", _ => new Behavior(draw =>
        {
            var empty = draw.CaptureDrawingState();
            var initial = draw.State;
            draw.SetScissor(new(0, 0, 30, 20));
            draw.SetTransform(drawTransform);
            draw.SetClipMasks([new(first, RmlClipMaskOperation.SetInverse),
                new(second, RmlClipMaskOperation.Intersect, new(2.4f, 1.4f), maskTransform)]);
            var clipped = draw.State;
            var saved = draw.CaptureDrawingState();
            Assert.True(draw.TryApplyDrawingState(saved));
            Assert.Equal(2, renderer.Masks.Count);

            draw.IntersectScissor(new(4, 5, 6, 7));
            Assert.True(draw.TryApplyDrawingState(saved));
            Assert.Equal(4, renderer.Masks.Count);
            Assert.Equal(clipped, draw.State);
            Assert.True(draw.TryApplyDrawingState(empty));
            Assert.Equal(initial, draw.State);
            Assert.Empty(draw.GetActiveClipMasks());
            draw.WithDrawingState(scope =>
            {
                Assert.True(scope.TryApplyDrawingState(saved));
                Assert.Equal(clipped, scope.State);
                Assert.Equal(drawTransform, renderer.Transform);
                scope.Draw(first);
                scope.RestoreDrawingState();
                Assert.Equal(initial, scope.State);
            });
            Assert.Equal(initial, draw.State);
        }));
        using var document = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0">
              <retained-mask-list style="display:block;position:absolute;left:4px;top:5px;width:20px;height:20px;clip:none"/>
            </body></rml>
            """).Show();
        context.Update().Render();
        var outer = new MaskDraw(RmlClipMaskOperation.SetInverse, 1, new(4, 5), Matrix4x4.Identity);
        var inner = new MaskDraw(RmlClipMaskOperation.Intersect, 2, new(6, 6), maskTransform);
        Assert.Equal(new[] { outer, inner, outer, inner, outer, inner }, renderer.Masks);
        Assert.Equal(2, renderer.Compiles);
        Assert.Equal((nuint)1, Assert.Single(renderer.Draws));
        Assert.Empty(renderer.Released);
        Assert.False(renderer.MaskEnabled);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void FailedDrawingStateReplayRestoresThePreviousMaskBeforeDiscardingTheLayer(bool rejectMask, bool rejectScissor)
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var first = context.GetRenderManager().MakeGeometry(new(Triangle, Indices));
        using var second = context.GetRenderManager().MakeGeometry(new(Triangle, Indices));
        var failing = new MaskDraw(RmlClipMaskOperation.Intersect, 2, Vector2.Zero, Matrix4x4.Identity);
        bool retry = false;
        bool rolledBack = false;
        ui.RegisterElementInstancer("retained-mask-list", _ => new Behavior(draw =>
        {
            draw.TryDrawLayer(layer =>
            {
                layer.SetClipMasks([new(first, RmlClipMaskOperation.Set), new(second, RmlClipMaskOperation.Intersect)]);
                var saved = layer.CaptureDrawingState();
                layer.SetScissor(new(1, 2, 8, 9));
                layer.SetTransform(Matrix4x4.CreateScale(3));
                layer.SetClipMask(first, inverse: true);
                var previous = layer.State;
                var previousMask = renderer.Masks[^1];
                if (!retry)
                {
                    renderer.FailingMask = failing;
                    if (rejectMask) renderer.RejectedRollbackMask = previousMask;
                    if (rejectScissor) renderer.RejectedRollbackScissor = previous.Scissor;
                }
                try { Assert.True(layer.TryApplyDrawingState(saved)); }
                catch (RmlException)
                {
                    rolledBack = previous == layer.State && renderer.Transform == previous.Transform && renderer.Scissor == previous.Scissor &&
                        renderer.MaskEnabled && renderer.Masks[^1] == previousMask;
                    throw;
                }
            });
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(renderer.MaskError, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.True(rolledBack);
        Assert.Null(renderer.RejectedRollbackMask);
        Assert.Null(renderer.RejectedRollbackScissor);
        Assert.Equal(0, renderer.LayerDepth);
        Assert.Equal(0, renderer.Composites);
        Assert.False(renderer.MaskEnabled);
        retry = true;
        renderer.FailingMask = null;
        context.Render();
        Assert.Equal(1, renderer.Composites);
        Assert.Equal(2, renderer.Compiles);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(int.MaxValue, false)]
    public void RejectedTransformAfterMaskReplayRetriesRejectedRollbackOnce(int identityFailures, bool rejectMaskDisable)
    {
        var renderer = new Recorder();
        var unrelated = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(unrelated).Build();
        using var context = ui.CreateContext("canvas", 40, 30, renderer);
        using var geometry = context.GetRenderManager().MakeGeometry(new(Triangle, Indices));
        RmlException? reported = null;
        ui.RegisterElementInstancer("retained-mask-list", _ => new Behavior(draw =>
        {
            draw.SetClipMasks([new(geometry, RmlClipMaskOperation.Set, Transform: Matrix4x4.CreateScale(2))]);
            var masked = draw.CaptureDrawingState();
            draw.DisableClipMask();
            renderer.IdentityFailuresRemaining = identityFailures;
            renderer.RejectNextMaskDisable = rejectMaskDisable;
            try { draw.TryApplyDrawingState(masked); }
            catch (RmlException ex) { reported = ex; }
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(renderer.TransformError, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.NotNull(reported);
        Assert.Equal(Math.Min(3, identityFailures), renderer.RejectedIdentities);
        Assert.False(renderer.RejectNextMaskDisable);
        Assert.False(renderer.MaskEnabled);
        Assert.Equal(2, renderer.Masks.Count);
        Assert.Equal(0, unrelated.TransformCalls);
        if (identityFailures <= 2) Assert.Equal(Matrix4x4.Identity, renderer.Transform);
        else Assert.Contains("inconsistent", reported.Message);
    }

    [Fact]
    public void RejectsAnInvalidTailBeforeReplacingTheActiveMask()
    {
        var renderer = new Recorder();
        var other = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("mask-local", 40, 30);
        using var foreignContext = ui.CreateContext("mask-foreign", 40, 30, other);
        var manager = context.GetRenderManager();
        using var current = manager.MakeGeometry(new(Triangle, Indices));
        using var replacement = manager.MakeGeometry(new(Triangle, Indices));
        using var foreign = foreignContext.GetRenderManager().MakeGeometry(new(Triangle, Indices));
        ui.RegisterElementInstancer("retained-mask-list", _ => new Behavior(draw =>
        {
            draw.SetClipMask(current);
            try
            {
                draw.SetClipMasks([new(replacement, RmlClipMaskOperation.Set, Transform: Matrix4x4.CreateScale(4)),
                    new(foreign, RmlClipMaskOperation.Intersect)]);
                throw new InvalidOperationException("The foreign mask was accepted.");
            }
            catch (RmlException) { }
            try
            {
                draw.SetClipMasks([new(replacement, RmlClipMaskOperation.Intersect)]);
                throw new InvalidOperationException("The leading intersection was accepted.");
            }
            catch (ArgumentException) { }
            Assert.True(draw.State.HasClipMask);
            draw.Draw(current);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render();

        Assert.Equal(1, renderer.Compiles);
        Assert.Equal(0, other.Compiles);
        Assert.Equal((nuint)1, Assert.Single(renderer.Masks).Geometry);
        Assert.Equal((nuint)1, Assert.Single(renderer.Draws));
        Assert.False(renderer.MaskEnabled);
    }

    [Fact]
    public void FailingSecondIntersectionRestoresParentAndDiscardsLayerBeforeRetry()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        var manager = context.GetRenderManager();
        using var parent = manager.MakeGeometry(new(Triangle, Indices));
        using var firstIntersection = manager.MakeGeometry(new(Triangle, Indices));
        using var secondIntersection = manager.MakeGeometry(new(Triangle, Indices));
        var scissor = new RmlClip(1, 1, 16, 16);
        var drawTransform = Matrix4x4.CreateTranslation(3, 5, 0);
        var parentMask = new MaskDraw(RmlClipMaskOperation.Set, 1, Vector2.Zero, Matrix4x4.CreateScale(4));
        var layerMask = new MaskDraw(RmlClipMaskOperation.SetInverse, 1, Vector2.Zero, Matrix4x4.Identity);
        var firstMask = new MaskDraw(RmlClipMaskOperation.Intersect, 2, Vector2.Zero, Matrix4x4.CreateScale(2));
        var secondMask = new MaskDraw(RmlClipMaskOperation.Intersect, 3, new(2, 1), Matrix4x4.CreateScale(3));
        renderer.FailingMask = secondMask;
        bool restoredAfterFailure = false;
        ui.RegisterElementInstancer("retained-mask-list", _ => new Behavior(draw =>
        {
            draw.SetScissor(scissor);
            draw.SetTransform(drawTransform);
            draw.SetClipMasks([new(parent, RmlClipMaskOperation.Set, Transform: parentMask.Transform)]);
            try
            {
                Assert.True(draw.TryDrawLayer(layer =>
                {
                    layer.SetScissor(new(2, 2, 10, 10));
                    layer.SetTransform(Matrix4x4.CreateTranslation(9, 8, 0));
                    layer.SetClipMasks([new(parent, RmlClipMaskOperation.SetInverse),
                        new(firstIntersection, RmlClipMaskOperation.Intersect, Transform: firstMask.Transform),
                        new(secondIntersection, RmlClipMaskOperation.Intersect, new(2.4f, 1.4f), secondMask.Transform)]);
                }));
            }
            catch (RmlException) when (renderer.FailingMask.HasValue && renderer.Masks.Contains(secondMask))
            {
                AssertParentState(draw);
                restoredAfterFailure = true;
                return;
            }
            AssertParentState(draw);
            draw.Draw(parent);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();

        Assert.Same(renderer.MaskError, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.True(restoredAfterFailure);
        Assert.Equal(new[] { parentMask, layerMask, firstMask, secondMask, parentMask }, renderer.Masks);
        Assert.Equal(1, renderer.LayerPops);
        Assert.Equal(0, renderer.Composites);
        Assert.Empty(renderer.Draws);
        Assert.False(renderer.MaskEnabled);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);

        renderer.FailingMask = null;
        renderer.Masks.Clear();
        context.Render();
        Assert.Equal(new[] { parentMask, layerMask, firstMask, secondMask, parentMask }, renderer.Masks);
        Assert.Equal(3, renderer.Compiles);
        Assert.Equal((nuint)1, Assert.Single(renderer.Draws));
        Assert.Equal(2, renderer.LayerPops);
        Assert.Equal(1, renderer.Composites);
        Assert.Equal(0, renderer.LayerDepth);
        Assert.False(renderer.MaskEnabled);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);

        void AssertParentState(RmlElementRenderContext draw)
        {
            Assert.True(draw.State.HasClipMask);
            Assert.Equal(scissor, draw.State.Scissor);
            Assert.Equal(drawTransform, renderer.Transform);
            Assert.Equal(parentMask, renderer.Masks[^1]);
            Assert.Equal(0, renderer.LayerDepth);
        }
    }

    private delegate void DrawCallback(RmlElementRenderContext draw);
    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private readonly record struct MaskDraw(RmlClipMaskOperation Operation, nuint Geometry, Vector2 Translation, Matrix4x4 Transform);

    private sealed class Recorder : IRmlCompiledClipMaskRenderer
    {
        private readonly HashSet<nuint> _active = [];
        public int Compiles { get; private set; }
        public int LayerDepth { get; private set; }
        public int LayerPops { get; private set; }
        public int Composites { get; private set; }
        public MaskDraw? FailingMask { get; set; }
        public MaskDraw? RejectedRollbackMask { get; set; }
        public RmlClip? RejectedRollbackScissor { get; set; }
        public RmlClip? Scissor { get; private set; }
        public int IdentityFailuresRemaining { get; set; }
        public int RejectedIdentities { get; private set; }
        public int TransformCalls { get; private set; }
        public bool RejectNextMaskDisable { get; set; }
        public InvalidOperationException TransformError { get; } = new("The renderer rejected the identity transform.");
        public InvalidOperationException MaskError { get; } = new("The second mask intersection could not draw.");
        public bool MaskEnabled { get; private set; }
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public List<MaskDraw> Masks { get; } = [];
        public List<nuint> Draws { get; } = [];
        public List<nuint> Released { get; } = [];

        public void SetScissor(RmlClip? region)
        {
            if (region.HasValue && region == RejectedRollbackScissor)
            {
                RejectedRollbackScissor = null;
                throw new InvalidOperationException("The renderer rejected the previous scissor.");
            }
            Scissor = region;
        }

        public void EnableClipMask(bool enable)
        {
            if (!enable && RejectNextMaskDisable)
            {
                RejectNextMaskDisable = false;
                throw new InvalidOperationException("The renderer rejected the mask disable.");
            }
            MaskEnabled = enable;
        }
        public void SetTransform(Matrix4x4 transform)
        {
            TransformCalls++;
            if (IdentityFailuresRemaining > 0 && transform == Matrix4x4.Identity)
            {
                IdentityFailuresRemaining--;
                if (++RejectedIdentities == 1) throw TransformError;
                throw new InvalidOperationException("The renderer rejected the rollback transform.");
            }
            Transform = transform;
        }
        public nuint PushLayer() => (nuint)(++LayerDepth);
        public void PopLayer()
        {
            LayerPops++;
            LayerDepth--;
        }

        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode mode, ReadOnlySpan<nuint> filters) => Composites++;

        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            var handle = (nuint)(++Compiles);
            Assert.True(_active.Add(handle));
            return handle;
        }

        public void RenderCompiledToClipMask(RmlClipMaskOperation operation, nuint geometry, Vector2 translation)
        {
            Assert.True(MaskEnabled);
            Assert.Contains(geometry, _active);
            var draw = new MaskDraw(operation, geometry, translation, Transform);
            if (RejectedRollbackMask == draw)
            {
                RejectedRollbackMask = null;
                throw new InvalidOperationException("The renderer rejected the previous mask.");
            }
            Masks.Add(draw);
            if (LayerDepth == 1 && FailingMask == draw) throw MaskError;
        }

        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
        {
            Assert.True(MaskEnabled);
            Assert.Contains(geometry, _active);
            Draws.Add(geometry);
        }

        public void ReleaseGeometry(nuint geometry)
        {
            Assert.True(_active.Remove(geometry));
            Released.Add(geometry);
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
