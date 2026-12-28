using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class BackdropDrawingTests
{
    [Fact]
    public void SameTargetUsesATemporaryLayerAndSeparatesReadRegionFromFinalClipping()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("blur",
            new Dictionary<string, object?> { ["sigma"] = 2f }));
        var finalClip = new RmlClip(5, 6, 8, 9);
        var transform = Matrix4x4.CreateTranslation(2, 3, 0);
        ui.RegisterElementInstancer("backdrop-effect", _ => new Behavior(draw =>
        {
            draw.SetScissor(finalClip);
            draw.SetTransform(transform);
            draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2]);
            var before = draw.State;
            Assert.True(draw.TryCompositeBackdrop(new(-1, 2, 23, 24), [filter]));
            Assert.Equal(before, draw.State);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Collection(renderer.Composites, read =>
        {
            Assert.Equal(((nuint)0, (nuint)1), (read.Source, read.Destination));
            Assert.Equal(new RmlClip(0, 2, 22, 24), read.Clip);
            Assert.False(read.Mask);
            Assert.Equal([(nuint)39], read.Filters);
        }, output =>
        {
            Assert.Equal(((nuint)1, (nuint)0), (output.Source, output.Destination));
            Assert.Equal(finalClip, output.Clip);
            Assert.True(output.Mask);
            Assert.Equal(transform, output.Transform);
            Assert.Empty(output.Filters);
        });
        Assert.Empty(renderer.Layers);
        Assert.False(renderer.Mask);
        Assert.Null(renderer.Clip);
    }

    [Fact]
    public void EnclosingLayerCanSupplyBackdropButAPartiallyClearedSourceCannot()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("backdrop-effect", _ => new Behavior(draw =>
        {
            Assert.False(draw.TryCompositeBackdrop(new(0, 0, 20, 20), source: RmlBackdropSource.EnclosingLayer));
            draw.SetScissor(new(1, 2, 7, 8));
            Assert.True(draw.TryDrawLayer(layer =>
            {
                Assert.False(layer.TryCompositeBackdrop(new(0, 0, 20, 20)));
                Assert.True(layer.TryCompositeBackdrop(new(0, 0, 20, 20), source: RmlBackdropSource.EnclosingLayer));
            }));
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.Equal([((nuint)0, (nuint)2), ((nuint)2, (nuint)1), ((nuint)1, (nuint)0)],
            renderer.Composites.Select(pass => (pass.Source, pass.Destination)));
        Assert.Empty(renderer.Layers);
        Assert.Null(renderer.Clip);
    }

    [Fact]
    public void FailedReadPassSkipsFinalCompositeAndRestoresState()
    {
        var renderer = new Recorder { FailRead = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("backdrop-effect", _ => new Behavior(draw =>
        {
            draw.SetScissor(new(1, 2, 7, 8));
            draw.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2]);
            var before = draw.State;
            Assert.False(draw.TryCompositeBackdrop(new(0, 0, 22, 24)));
            Assert.Equal(before, draw.State);
        }));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Single(renderer.Composites);
        Assert.Empty(renderer.Layers);
        Assert.False(renderer.Mask);
        Assert.Null(renderer.Clip);
    }

    private const string Markup = """
        <rml><body style="margin:0"><backdrop-effect style="display:block;width:24px;height:24px;clip:none"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(1, 0), new(255, 0, 0)), new(new(0, 1), new(255, 0, 0))];
    private sealed class Behavior(RmlElementLayerDraw draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlRenderer
    {
        private readonly List<nuint> _layers = [];
        private readonly List<(nuint Source, nuint Destination, RmlClip? Clip, Matrix4x4 Transform, bool Mask, nuint[] Filters)> _composites = [];
        public IReadOnlyList<nuint> Layers => _layers;
        public IReadOnlyList<(nuint Source, nuint Destination, RmlClip? Clip, Matrix4x4 Transform, bool Mask, nuint[] Filters)> Composites => _composites;
        public RmlClip? Clip { get; private set; }
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public bool Mask { get; private set; }
        public bool FailRead { get; init; }
        public InvalidOperationException Error { get; } = new("The backdrop read failed.");
        public void SetScissor(RmlClip? region) => Clip = region;
        public void SetTransform(Matrix4x4 transform) => Transform = transform;
        public void EnableClipMask(bool enable) => Mask = enable;
        public nuint PushLayer()
        {
            var handle = (nuint)(_layers.Count + 1);
            _layers.Add(handle);
            return handle;
        }

        public void PopLayer() => _layers.RemoveAt(_layers.Count - 1);
        public nuint CompileFilter(string name, RmlFilterParameters parameters) => name == "blur" ? 39u : 0u;
        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters)
        {
            _composites.Add((source, destination, Clip, Transform, Mask, filters.ToArray()));
            if (FailRead) throw Error;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
