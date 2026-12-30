using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class ElementRenderStateTests
{
    [Fact]
    public void ReportsBaseAndNestedLayerTargetsWithoutChangingTheStack()
    {
        var renderer = new Recorder(layers: true);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var observedDepths = new List<int>();
        ui.RegisterElementInstancer("custom-layer", _ => new Behavior(draw =>
        {
            var inherited = draw.State;
            observedDepths.Add(renderer.Layers.Count);
            Assert.True(inherited.TopLayer.Matches(renderer.Layers.Count == 0 ? 0 : renderer.Layers[^1]));
            Assert.True(inherited.NextLayer.Matches(renderer.Layers.Count < 2 ? 0 : renderer.Layers[^2]));
            Assert.Equal(renderer.Layers.Count == 0, inherited.TopLayer.IsBaseLayer);
            Assert.Equal(renderer.Layers.Count < 2, inherited.NextLayer.IsBaseLayer);
            draw.IntersectScissor(new(0, 0, 12, 12));
            draw.Draw(Triangle, [0, 1, 2]);
            draw.RestoreDrawingState();
            Assert.Equal(inherited, draw.State);
        }));
        using var context = ui.CreateContext("layer-state", 160, 120);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            custom-layer { display:block; width:12px; height:12px; }
            .layer { filter:opacity(0.5); }
            </style></head><body>
            <custom-layer/>
            <div class="layer">
                <custom-layer/>
                <div class="layer"><custom-layer/></div>
                <custom-layer/>
            </div>
            <custom-layer/>
            </body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal([0, 0, 1, 1, 2], observedDepths.Order());
        Assert.Equal(5, renderer.Draws.Count);
        Assert.Empty(renderer.Layers);
    }

    [Fact]
    public void FirstScissorUsesViewportWhenClippingIsDisabled()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var expected = new RmlClip(2, 1, 22, 15);
        ui.RegisterElementInstancer("custom-unclipped", _ => new Behavior(draw =>
        {
            Assert.Null(draw.State.Scissor);
            draw.IntersectScissor(new(2, 1, int.MaxValue, int.MaxValue));
            Assert.Equal(expected, draw.State.Scissor);
            draw.Draw(Triangle, [0, 1, 2]);
            draw.RestoreDrawingState();
            Assert.Null(draw.State.Scissor);
            draw.IntersectScissor(new(0, 0, 1, 1));
        }));
        using var context = ui.CreateContext("no-inherited-scissor", 24, 16);
        using var doc = context.LoadDocumentFromMemory(
            "<rml><body><custom-unclipped style='clip: none;'/></body></rml>").Show();
        context.Update().Render();
        Assert.Equal(expected, Assert.Single(renderer.Draws).Scissor);
        Assert.Null(renderer.Scissor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScissorAndTransformOverridesStayInsideTheCallback(bool fail)
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RmlElementRenderState? inherited = null;
        RmlElementRenderState? sibling = null;
        var error = new InvalidOperationException("Render callback failed.");
        var translation = Matrix4x4.CreateTranslation(3, -4, 17);
        var inside = new RmlClip(2, 3, 5, 6);
        ui.RegisterElementInstancer("custom-state", _ => new Behavior(context =>
        {
            inherited = context.State;
            Assert.Equal(new Vector2(63, 64), inherited.Value.ViewportSize);
            Assert.Equal(new RmlClip(0, 0, 12, 14), inherited.Value.Scissor);
            Assert.Equal(Matrix4x4.Identity, inherited.Value.Transform);
            Assert.False(inherited.Value.HasClipMask);

            context.IntersectScissor(new(0, 0, int.MaxValue, int.MaxValue));
            Assert.Equal(inherited, context.State);
            context.IntersectScissor(new(int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue));
            Assert.Equal(new RmlClip(12, 14, 0, 0), context.State.Scissor);
            context.RestoreDrawingState();
            Assert.Equal(inherited, context.State);

            context.SetTransform(translation);
            context.IntersectScissor(inside);
            Assert.Equal(translation, context.State.Transform);
            Assert.Equal(inside, context.State.Scissor);
            context.Draw(Triangle, [0, 1, 2]);
            if (fail) throw error;
        }));
        ui.RegisterElementInstancer("custom-sibling", _ => new Behavior(context =>
        {
            sibling = context.State;
            context.Draw(Triangle, [0, 1, 2]);
        }));
        using var context = ui.CreateContext("drawing-state", 63, 64);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body { margin: 0; }
            #clip { display: block; width:12px; height:14px; overflow:hidden; }
            custom-state, custom-sibling { display:block; width:25px; height:5px; }
            </style></head><body><div id="clip"><custom-state/><custom-sibling/></div></body></rml>
            """).Show();
        context.Update();
        if (fail) Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        else context.Render();

        Assert.NotNull(inherited);
        Assert.Equal(inherited, sibling);
        Assert.Equal(new[] { ((RmlClip?)inside, translation), (inherited.Value.Scissor, Matrix4x4.Identity) }, renderer.Draws);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
        Assert.Null(renderer.Scissor);
    }

    [Fact]
    public void ReportsAnInheritedClipMaskWithoutChangingIt()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        bool? hasMask = null;
        ui.RegisterElementInstancer("custom-masked", _ => new Behavior(context =>
        {
            hasMask = context.State.HasClipMask;
            context.IntersectScissor(new(2, 2, 4, 4));
            Assert.True(context.State.HasClipMask);
            context.RestoreDrawingState();
            Assert.True(context.State.HasClipMask);
        }));
        using var context = ui.CreateContext("mask-state", 48, 48);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body {margin:0;}
            #clip {display:block;width:12px;height:12px;border-radius:6px;overflow:hidden;}
            custom-masked {display:block;width:24px;height:24px;}
            </style></head><body><div id="clip"><custom-masked/></div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.True(hasMask);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeOwnAndAncestorClippingRestoresActualMasks(bool fail)
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        RmlElementRenderState? inherited = null;
        RmlElementRenderState? sibling = null;
        int originalMaskOperations = 0;
        var error = new InvalidOperationException("Mask callback failed.");
        ui.RegisterElementInstancer("custom-clip-target", _ => new Behavior(draw =>
        {
            inherited = draw.State;
            originalMaskOperations = renderer.ActiveMask.Count;
            Assert.True(inherited.Value.HasClipMask);
            Assert.Equal(1, originalMaskOperations);
            Assert.True(draw.TryApplyElementClipping(forceClipSelf: true));
            Assert.True(draw.State.HasClipMask);
            Assert.Equal(2, renderer.ActiveMask.Count);
            Assert.Equal(RmlClipMaskOperation.Intersect, renderer.ActiveMask[1]);
            draw.Draw(Triangle, [0, 1, 2]);
            Assert.True(draw.TryApplyElementClipping(ancestorDepth: 1));
            Assert.False(draw.State.HasClipMask);
            Assert.Empty(renderer.ActiveMask);
            draw.RestoreDrawingState();
            Assert.Equal(inherited, draw.State);
            Assert.Equal(originalMaskOperations, renderer.ActiveMask.Count);
            Assert.False(draw.TryApplyElementClipping(int.MaxValue));
            try
            {
                draw.TryApplyElementClipping(-1);
                Assert.Fail("Negative ancestor depth must be rejected.");
            }
            catch (ArgumentOutOfRangeException exception)
            {
                Assert.Equal("ancestorDepth", exception.ParamName);
            }
            Assert.Equal(inherited, draw.State);
            Assert.True(draw.TryApplyElementClipping(forceClipSelf: true));
            if (fail) throw error;
        }));
        ui.RegisterElementInstancer("custom-clip-sibling", _ => new Behavior(draw =>
        {
            sibling = draw.State;
            Assert.Equal(originalMaskOperations, renderer.ActiveMask.Count);
            draw.Draw(Triangle, [0, 1, 2]);
        }));
        using var context = ui.CreateContext("native-clip-state", 48, 48);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body {margin:0;}
            #clip {display:block;width:24px;height:24px;border-radius:6px;overflow:hidden;}
            custom-clip-target {display:block;width:32px;height:12px;border-radius:3px;}
            custom-clip-sibling {display:block;width:32px;height:12px;}
            </style></head><body><div id="clip"><custom-clip-target/><custom-clip-sibling/></div></body></rml>
            """).Show();
        context.Update();
        if (fail) Assert.Same(error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        else context.Render();
        Assert.NotNull(inherited);
        Assert.Equal(inherited, sibling);
        Assert.Empty(renderer.ActiveMask);
    }

    [Fact]
    public void NativeTransformCanApplyCurrentAndAncestorCssMatrices()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        var parentTransform = Matrix4x4.CreateTranslation(3, 4, 0);
        var childTransform = Matrix4x4.CreateTranslation(8, 10, 0);
        ui.RegisterElementInstancer("custom-transform-target", _ => new Behavior(draw =>
        {
            Assert.Equal(childTransform, draw.State.Transform);
            Assert.True(draw.TryApplyElementTransform(ancestorDepth: 1));
            Assert.Equal(parentTransform, draw.State.Transform);
            Assert.False(draw.TryApplyElementTransform(int.MaxValue));
            try
            {
                draw.TryApplyElementTransform(-1);
                Assert.Fail("Negative ancestor depth must be rejected.");
            }
            catch (ArgumentOutOfRangeException exception)
            {
                Assert.Equal("ancestorDepth", exception.ParamName);
            }
            Assert.Equal(parentTransform, draw.State.Transform);
            draw.Draw(Triangle, [0, 1, 2]);
            Assert.True(draw.TryApplyElementTransform());
            Assert.Equal(childTransform, draw.State.Transform);
            draw.Draw(Triangle, [0, 1, 2]);
        }));
        using var context = ui.CreateContext("native-transform-state", 48, 48);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><head><style>
            body {margin:0;}
            #parent {display:block;transform:translate(3px,4px);transform-origin:0 0;}
            custom-transform-target {display:block;width:12px;height:12px;transform:translate(5px,6px);transform-origin:0 0;}
            </style></head><body><div id="parent"><custom-transform-target/></div></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Equal(new[] { parentTransform, childTransform }, renderer.Draws.Select(draw => draw.Transform));
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
    }

    [Fact]
    public void RestoresBeforeReleasingUnusedRetainedGeometry()
    {
        var renderer = new Recorder(compile: true);
        var mesh = new RmlElementGeometry(Triangle, [0, 1, 2]);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        int frames = 0;
        ui.RegisterElementInstancer("custom-retained", _ => new Behavior(context =>
        {
            if (++frames == 1) context.Draw(mesh);
            else
            {
                context.SetTransform(Matrix4x4.CreateTranslation(2, 3, 4));
                context.IntersectScissor(new RmlClip(1, 1, 2, 2));
            }
        }));
        using var context = ui.CreateContext("restore-before-release", 24, 24);
        using var doc = context.LoadDocumentFromMemory("<rml><body><custom-retained/></body></rml>").Show();
        context.Update().Render().Render();
        Assert.Equal(((RmlClip?)null, Matrix4x4.Identity), Assert.Single(renderer.Releases));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContextRenderResetsNativeClipAndTransformAfterTheLastDraw(bool fail)
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var clipped = ui.CreateContext("native-reset-clipped", 48, 48);
        using var plain = ui.CreateContext("native-reset-plain", 48, 48, renderer);
        using var clippedDocument = clipped.LoadDocumentFromMemory("""
            <rml><head><style>
            body {margin:0;}
            div {display:block;}
            #outer {width:20px;height:20px;overflow:hidden;}
            #rounded {width:24px;height:24px;border-radius:6px;overflow:hidden;}
            #fill {width:32px;height:32px;background-color:red;
                transform:translate(2px,3px);transform-origin:0 0;}
            </style></head>
            <body><div id="outer"><div id="rounded"><div id="fill"/></div></div></body></rml>
            """).Show();
        using var plainDocument = plain.LoadDocumentFromMemory("""
            <rml><body style="margin:0;width:8px;height:8px;background-color:blue"/></rml>
            """).Show();
        Assert.True(clipped.GetRenderManager().SharesResourcesWith(plain.GetRenderManager()));

        var error = new InvalidOperationException("Draw failed while native clipping was active.");
        renderer.OnDraw = () =>
        {
            Assert.NotNull(renderer.Scissor);
            Assert.NotEmpty(renderer.ActiveMask);
            Assert.Equal(Matrix4x4.CreateTranslation(2, 3, 0), renderer.Transform);
            if (fail) throw error;
        };
        clipped.Update();
        if (fail) Assert.Same(error, Assert.Throws<InvalidOperationException>(() => clipped.Render()));
        else clipped.Render();

        Assert.Single(renderer.Draws);
        Assert.Null(renderer.Scissor);
        Assert.Empty(renderer.ActiveMask);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);

        renderer.OnDraw = () => Assert.Empty(renderer.ActiveMask);
        renderer.Draws.Clear();
        plain.Update().Render();
        Assert.Equal(((RmlClip?)null, Matrix4x4.Identity), Assert.Single(renderer.Draws));
    }

    private static readonly RmlVertex[] Triangle =
    [
        new(new(1, 1), new(255, 0, 0, 255), default),
        new(new(4, 1), new(255, 0, 0, 255), default),
        new(new(1, 4), new(255, 0, 0, 255), default),
    ];

    private delegate void DrawCallback(RmlElementRenderContext context);

    private sealed class Behavior(DrawCallback draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder(bool compile = false, bool layers = false) : IRmlCompiledGeometryRenderer
    {
        private nuint _nextLayer = nuint.MaxValue;
        public RmlRendererCapabilities Capabilities => layers
            ? RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters
            : RmlRendererCapabilities.None;
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public RmlClip? Scissor { get; private set; }
        public Action? OnDraw { get; set; }
        public List<nuint> Layers { get; } = [];
        public List<(RmlClip? Scissor, Matrix4x4 Transform)> Draws { get; } = [];
        public List<(RmlClip? Scissor, Matrix4x4 Transform)> Releases { get; } = [];
        public List<RmlClipMaskOperation> ActiveMask { get; } = [];
        public void EnableClipMask(bool enable) => ActiveMask.Clear();
        public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices,
            ReadOnlySpan<int> indices, Vector2 translation)
        {
            Assert.NotEmpty(vertices.ToArray());
            Assert.NotEmpty(indices.ToArray());
            if (operation is RmlClipMaskOperation.Set or RmlClipMaskOperation.SetInverse) ActiveMask.Clear();
            ActiveMask.Add(operation);
        }


        public void SetScissor(RmlClip? region) => Scissor = region;
        public void SetTransform(Matrix4x4 transform) => Transform = transform;
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            Draws.Add((Scissor, Transform));
            OnDraw?.Invoke();
        }
        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices) => compile ? 1u : 0u;
        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture) => Draws.Add((Scissor, Transform));
        public void ReleaseGeometry(nuint geometry) => Releases.Add((Scissor, Transform));
        public nuint CompileFilter(string name, RmlFilterParameters parameters) => layers ? 1u : 0u;
        public nuint PushLayer()
        {
            var handle = _nextLayer--;
            Layers.Add(handle);
            return handle;
        }
        public void PopLayer() => Layers.RemoveAt(Layers.Count - 1);
    }
}
