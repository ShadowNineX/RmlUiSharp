using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class MaskedLayerDrawingTests
{
    [Fact]
    public void MaskIsCapturedAfterContentAndAppendedAfterExistingFilters()
    {
        var renderer = new Recorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        using var filter = Assert.IsType<RmlCompiledFilter>(context.GetRenderManager().CompileFilter("opacity",
            new Dictionary<string, object?> { ["value"] = .5f }));
        var result = false;
        var narrow = new RmlClip(1, 2, 15, 17);
        ui.RegisterElementInstancer("mask-layer", _ => new Behavior(draw =>
        {
            draw.SetScissor(narrow);
            result = draw.TryDrawMaskedLayer(content =>
            {
                Assert.Equal(narrow, content.State.Scissor);
                content.Draw(Triangle, [0, 1, 2]);
                content.SetScissor(new(5, 6, 9, 10));
                content.SetTransform(Matrix4x4.CreateTranslation(3, 5, 0));
            }, alpha =>
            {
                Assert.Equal(narrow, alpha.State.Scissor);
                Assert.Equal(Matrix4x4.Identity, alpha.State.Transform);
                alpha.ApplyClipMask(RmlClipMaskOperation.Set, Triangle, [0, 1, 2]);
                alpha.Draw(Triangle, [0, 1, 2]);
            }, [filter]);
            Assert.Equal(narrow, draw.State.Scissor);
            Assert.False(draw.State.HasClipMask);
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update().Render();
        Assert.True(result);
        Assert.Equal(["push:1", "draw:1", "push:2", "draw:2", "capture:2", "pop:2", "composite:1:0", "pop:1", "release:91"],
            renderer.Actions);
        Assert.Equal([(nuint)51, 91], renderer.CompositeFilters);
        Assert.Equal(narrow, renderer.CompositeScissor);
        Assert.Equal([new RmlClip(0, 0, 40, 30), new RmlClip(0, 0, 40, 30)], renderer.ClearRegions);
        Assert.Equal(new RmlClip(0, 0, 40, 30), renderer.CaptureScissor);
        Assert.False(renderer.CaptureUsedStencil);
        Assert.Null(renderer.Scissor);
        Assert.Empty(renderer.Layers);
    }

    [Theory]
    [InlineData("push")]
    [InlineData("capture")]
    [InlineData("capture-error")]
    [InlineData("mask-error")]
    [InlineData("composite-error")]
    public void FailedDrawingAlwaysPopsOwnedLayersAndReleasesAnyCapturedMask(string failure)
    {
        var renderer = new Recorder { Failure = failure };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("canvas", 40, 30);
        var result = false;
        ui.RegisterElementInstancer("mask-layer", _ => new Behavior(draw =>
        {
            result = draw.TryDrawMaskedLayer(content => content.Draw(Triangle, [0, 1, 2]), alpha =>
            {
                if (failure == "mask-error") throw renderer.Error;
                alpha.Draw(Triangle, [0, 1, 2]);
            });
        }));
        using var document = context.LoadDocumentFromMemory(Markup).Show();
        context.Update();
        if (failure.EndsWith("-error", StringComparison.Ordinal))
            Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        else
            context.Render();
        Assert.False(result);
        Assert.Empty(renderer.Layers);
        Assert.Equal(failure == "composite-error" ? 1 : 0, renderer.Actions.Count(item => item == "release:91"));
        Assert.Equal(failure == "composite-error" ? 1 : 0, renderer.Actions.Count(item => item.StartsWith("composite", StringComparison.Ordinal)));
        Assert.Null(renderer.Scissor);
    }

    private const string Markup = """
        <rml><body style="margin:0"><mask-layer style="display:block;width:24px;height:24px;clip:none"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(1, 0), new(255, 0, 0)), new(new(0, 1), new(255, 0, 0))];
    private sealed class Behavior(RmlElementLayerDraw draw) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext context) => draw(context);
    }

    private sealed class Recorder : IRmlRenderer
    {
        private bool _mask;
        public string? Failure { get; init; }
        public List<nuint> Layers { get; } = [];
        public List<string> Actions { get; } = [];
        public List<RmlClip?> ClearRegions { get; } = [];
        public nuint[] CompositeFilters { get; private set; } = [];
        public RmlClip? CompositeScissor { get; private set; }
        public RmlClip? CaptureScissor { get; private set; }
        public bool CaptureUsedStencil { get; private set; }
        public RmlClip? Scissor { get; private set; }
        public InvalidOperationException Error { get; } = new("The mask layer operation failed.");
        public void SetScissor(RmlClip? region) => Scissor = region;
        public void EnableClipMask(bool enable) => _mask = enable;
        public nuint PushLayer()
        {
            if (Failure == "push" && Layers.Count == 1) return 0;
            var handle = (nuint)(Layers.Count + 1);
            Layers.Add(handle);
            Actions.Add($"push:{handle}");
            ClearRegions.Add(Scissor);
            return handle;
        }

        public void PopLayer()
        {
            Actions.Add($"pop:{Layers[^1]}");
            Layers.RemoveAt(Layers.Count - 1);
        }

        public nuint CompileFilter(string name, RmlFilterParameters parameters) => name == "opacity" ? 51u : 0u;
        public void ReleaseFilter(nuint filter) => Actions.Add($"release:{filter}");
        public nuint SaveLayerAsMaskImage()
        {
            Actions.Add($"capture:{Layers[^1]}");
            CaptureScissor = Scissor;
            CaptureUsedStencil = _mask;
            if (Failure == "capture-error") throw Error;
            return Failure == "capture" ? 0u : 91u;
        }

        public void CompositeLayers(nuint source, nuint destination, RmlBlendMode blendMode, ReadOnlySpan<nuint> filters)
        {
            Actions.Add($"composite:{source}:{destination}");
            CompositeFilters = filters.ToArray();
            CompositeScissor = Scissor;
            if (Failure == "composite-error") throw Error;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) =>
            Actions.Add($"draw:{Layers[^1]}");
    }
}
