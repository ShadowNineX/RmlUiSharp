using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class CompiledClipMaskTests
{
    private const string Markup = """
        <rml><body style="margin:0"><compiled-mask style="display:block;width:20px;height:20px;clip:none"/></body></rml>
        """;
    private static readonly RmlVertex[] Triangle =
        [new(new(0, 0), new(255, 0, 0)), new(new(1, 0), new(255, 0, 0)), new(new(0, 1), new(255, 0, 0))];
    private static readonly int[] Indices = [0, 1, 2];
    private static readonly RmlClip Narrow = new(1, 1, 10, 10);
    private static readonly RmlClip Wide = new(0, 0, 20, 20);
    private static readonly Matrix4x4 MaskTransform = Matrix4x4.CreateTranslation(3, 4, 0);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CompiledMasksReplayWithTheSameHandleOrBorrowedMeshWhenScissorExpands(bool compile)
    {
        var renderer = new Recorder(compile);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("compiled-mask", _ => new MaskElement(expandScissor: true));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update().Render();

        Assert.Equal(1, renderer.Compiles);
        var handle = compile ? Recorder.Handle : 0;
        Assert.Collection(renderer.Masks,
            first => Assert.Equal(new MaskDraw(handle, RmlClipMaskOperation.SetInverse, new(2, 1), Narrow, MaskTransform), first),
            second => Assert.Equal(new MaskDraw(handle, RmlClipMaskOperation.SetInverse, new(2, 1), Wide, MaskTransform), second));
        if (compile) Assert.Equal(Recorder.Handle, Assert.Single(renderer.Released));
        else Assert.Empty(renderer.Released);
        Assert.False(renderer.MaskEnabled);
        Assert.Null(renderer.Scissor);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);
    }

    [Fact]
    public void CompiledMaskCallbackFailureReleasesTheHandleAndRestoresState()
    {
        var renderer = new Recorder(compile: true) { FailMask = true };
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        ui.RegisterElementInstancer("compiled-mask", _ => new MaskElement(expandScissor: false));
        using var context = ui.CreateContext("canvas", 40, 30);
        using var document = context.LoadDocumentFromMemory(Markup).Show();

        context.Update();
        Assert.Same(renderer.Error, Assert.Throws<InvalidOperationException>(() => context.Render()));
        Assert.Equal(Recorder.Handle, Assert.Single(renderer.Masks).Handle);
        Assert.Equal(Recorder.Handle, Assert.Single(renderer.Released));
        Assert.Null(renderer.Scissor);
        Assert.False(renderer.MaskEnabled);
        Assert.Equal(Matrix4x4.Identity, renderer.Transform);

        renderer.FailMask = false;
        context.Render();
        Assert.Equal(2, renderer.Compiles);
        Assert.Equal(2, renderer.Released.Count);
    }

    private sealed class MaskElement(bool expandScissor) : IRmlCustomElement
    {
        public void OnRender(RmlElementRenderContext draw)
        {
            draw.SetScissor(Narrow);
            draw.ApplyClipMask(RmlClipMaskOperation.SetInverse, Triangle, Indices, new(2.4f, 1.4f), MaskTransform);
            if (expandScissor) draw.SetScissor(Wide);
        }
    }

    private readonly record struct MaskDraw(nuint Handle, RmlClipMaskOperation Operation, Vector2 Translation,
        RmlClip? Scissor, Matrix4x4 Transform);

    private sealed class Recorder(bool compile) : IRmlCompiledClipMaskRenderer
    {
        internal static nuint Handle => 731;
        private bool _handleActive;
        public int Compiles { get; private set; }
        public bool MaskEnabled { get; private set; }
        public RmlClip? Scissor { get; private set; }
        public Matrix4x4 Transform { get; private set; } = Matrix4x4.Identity;
        public bool FailMask { get; set; }
        public InvalidOperationException Error { get; } = new("The compiled mask draw failed.");
        public List<MaskDraw> Masks { get; } = [];
        public List<nuint> Released { get; } = [];

        public nuint CompileGeometry(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices)
        {
            Assert.Equal(Triangle, vertices.ToArray());
            Assert.Equal(Indices, indices.ToArray());
            Assert.False(_handleActive);
            Compiles++;
            _handleActive = compile;
            return compile ? Handle : 0;
        }

        public void SetScissor(RmlClip? region) => Scissor = region;
        public void EnableClipMask(bool enable) => MaskEnabled = enable;
        public void SetTransform(Matrix4x4 transform) => Transform = transform;

        public void RenderCompiledToClipMask(RmlClipMaskOperation operation, nuint geometry, Vector2 translation)
        {
            Assert.True(_handleActive);
            Assert.Equal(Handle, geometry);
            RecordMask(geometry, operation, translation);
        }

        public void RenderToClipMask(RmlClipMaskOperation operation, ReadOnlySpan<RmlVertex> vertices,
            ReadOnlySpan<int> indices, Vector2 translation)
        {
            Assert.False(_handleActive);
            Assert.Equal(Triangle, vertices.ToArray());
            Assert.Equal(Indices, indices.ToArray());
            RecordMask(0, operation, translation);
        }

        private void RecordMask(nuint handle, RmlClipMaskOperation operation, Vector2 translation)
        {
            Assert.True(MaskEnabled);
            Masks.Add(new(handle, operation, translation, Scissor, Transform));
            if (FailMask) throw Error;
        }

        public void ReleaseGeometry(nuint geometry)
        {
            Assert.True(_handleActive);
            Assert.False(MaskEnabled);
            Assert.Equal(Handle, geometry);
            _handleActive = false;
            Released.Add(geometry);
        }

        public void RenderGeometry(nuint geometry, Vector2 translation, nuint texture) { }
        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }
    }
}
