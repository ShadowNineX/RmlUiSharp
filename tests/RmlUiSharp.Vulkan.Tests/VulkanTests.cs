using System.Numerics;
using Vortice.Vulkan;
using static Vortice.Vulkan.Vulkan;

namespace RmlUiSharp.Vulkan.Tests;

[Collection("Vulkan")]
public sealed class VulkanTests
{
    [Fact]
    public void RejectsNullHostHandles() =>
        Assert.Throws<ArgumentException>(() => new VulkanRenderer(default, default, default, default));

    [Fact]
    public void SecondaryRendererCannotRetireDuringFrameCapture()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        using var ui = RmlUi.Create();
        using var context = ui.CreateContext("vulkan-retirement", 32, 32, renderer);

        host.Submit(frame, () =>
        {
            context.Dispose();
            Assert.False(ui.TryReleaseRenderer(renderer));
        });
        Assert.True(ui.TryReleaseRenderer(renderer));
    }

    [Fact]
    public void EnforcesFrameAndRendererLifetime()
    {
        using var host = new OffscreenHost();
        var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        var frame = renderer.CreateFrame();
        Assert.Throws<InvalidOperationException>(renderer.Dispose);
        Assert.Throws<ArgumentException>(() => frame.Prepare(default, 1, 1, () => { }));
        Assert.Throws<ArgumentOutOfRangeException>(() => frame.Prepare(default, 0, 1, () => { }));
        Assert.Throws<ArgumentNullException>(() => frame.Prepare(default, 1, 1, null!));
        frame.Dispose();
        frame.Dispose();
        Assert.Throws<ObjectDisposedException>(() => frame.Prepare(default, 1, 1, () => { }));
        renderer.Dispose();
        renderer.Dispose();
        Assert.Throws<ObjectDisposedException>(renderer.CreateFrame);
        Assert.Throws<ObjectDisposedException>(() => renderer.Draw([], [], default, 0));
        Assert.Throws<ObjectDisposedException>(() => renderer.LoadTexture("missing"));
        Assert.Throws<ObjectDisposedException>(() => renderer.GenerateTexture([0, 0, 0, 0], 1, 1));
        Assert.Throws<ObjectDisposedException>(() => renderer.ReleaseTexture(0));
        Assert.Throws<ObjectDisposedException>(() => renderer.SetScissor(null));
        Assert.Throws<ObjectDisposedException>(() => renderer.SetTransform(Matrix4x4.Identity));
        Assert.Throws<ObjectDisposedException>(() => renderer.CompileFilter("blur", default));
        Assert.Throws<ObjectDisposedException>(() => renderer.ReleaseFilter(0));
        Assert.Throws<ObjectDisposedException>(() => renderer.PushLayer());
    }

    [Fact]
    public void DefaultTgaLoaderUsesTheFileInterfaceAndPremultipliesPixels()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        byte[] tga = [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 32, 40, 0, 0, 255, 128];
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithFileInterface(path =>
            path == "red.tga" ? new MemoryStream(tga) : new MemoryStream(tga[..^1])).Build();
        Assert.Equal(default, renderer.LoadTexture("short.tga"));
        var image = renderer.LoadTexture("red.tga");
        Assert.Equal(1, image.Width);
        Assert.Equal(1, image.Height);
        RmlColor white = new(255, 255, 255);
        RmlVertex[] triangle = [new(new(0, 0), white), new(new(16, 0), white), new(new(0, 16), white)];
        var pixels = host.Submit(frame, () => renderer.Draw(triangle, [0, 1, 2], default, image.Handle));
        Assert.Equal(new byte[] { 128, 0, 0, 128 }, Pixel(pixels, 2, 2));
        renderer.ReleaseTexture(image.Handle);
    }

    [Fact]
    public void RecordsDrawsIntoHostPassAndReadsBackTextureClipAndTransform()
    {
        using var host = new OffscreenHost();
        byte[] sourcePixels = [0, 128, 0, 128];
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass,
            loadTexture: source => source == "atlas" ? new(1, 1, sourcePixels) : null);
        using var frame = renderer.CreateFrame();
        Assert.Throws<InvalidOperationException>(renderer.Dispose);
        Assert.Throws<InvalidOperationException>(frame.RecordDraws);
        Assert.Throws<ArgumentException>(() => renderer.GenerateTexture([1], 1, 1));
        Assert.Throws<InvalidOperationException>(() => renderer.Draw([], [], default, 0));
        Assert.Equal(RmlRendererCapabilities.Textures | RmlRendererCapabilities.Scissor |
            RmlRendererCapabilities.Transform | RmlRendererCapabilities.Shaders |
            RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters, renderer.Capabilities);
        Assert.Equal(default, renderer.LoadTexture("missing"));
        var atlas = renderer.LoadTexture("atlas");
        Array.Clear(sourcePixels);
        var white = new RmlColor(255, 255, 255);
        RmlVertex[] triangle = [new(new(0, 0), white), new(new(16, 0), white), new(new(0, 16), white)];
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("gpu", 32, 32);
        using var doc = context.LoadDocumentFromMemory("""
            <rml><body style="margin:0"><div style="display:block;width:8px;height:8px;background-color:#ff0000"/></body></rml>
            """).Show();
        context.Update();

        for (int i = 0; i < 2; i++)
        {
            var pixels = host.Submit(frame, () =>
            {
                context.Render();
                renderer.SetScissor(new(8, 8, 5, 6));
                renderer.SetTransform(Matrix4x4.CreateTranslation(4, 6, 0));
                renderer.Draw(triangle, [0, 1, 2], new(4, 2), atlas.Handle);
                renderer.SetTransform(Matrix4x4.Identity);
                renderer.SetScissor(null);
            });
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 2, 2));
            Assert.Equal(new byte[] { 0, 128, 0, 128 }, Pixel(pixels, 9, 9));
            Assert.Equal(new byte[4], Pixel(pixels, 14, 9));
            Assert.Equal(new byte[4], Pixel(pixels, 9, 15));
        }
        renderer.ReleaseTexture(atlas.Handle);
        Assert.Throws<ArgumentException>(() => host.Submit(frame, () => renderer.Draw(triangle, [0, 1, 2], default, atlas.Handle)));
        var empty = host.Submit(frame, () => { });
        Assert.All(empty, value => Assert.Equal(0, value));
        frame.Dispose();
        Assert.Throws<ObjectDisposedException>(frame.RecordDraws);
    }

    [Fact]
    public void GradientShadersRenderAndFrameOwnsCapturedParameters()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        RmlColorStop[] stops = [new(0, new(255, 0, 0)), new(1, new(0, 0, 255))];
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, new(.5f, .5f), new(.5f, .5f), 0, "", Vector2.One, stops);
        var shader = renderer.CompileShader("linear-gradient", parameters);
        Assert.NotEqual((nuint)0, shader);
        stops[0] = new(0, new(0, 255, 0));
        RmlVertex[] quad = [new(new(0, 0), new(255, 255, 255), new(0, 0)), new(new(16, 0), new(255, 255, 255), new(1, 0)),
            new(new(16, 16), new(255, 255, 255), new(1, 1)), new(new(0, 16), new(255, 255, 255), new(0, 1))];
        int[] indices = [0, 1, 2, 0, 2, 3];
        Assert.Throws<InvalidOperationException>(() => renderer.RenderShader(shader, quad, indices, default, 0));
        var pixels = host.Submit(frame, () =>
        {
            renderer.RenderShader(shader, quad, indices, default, 999);
            renderer.ReleaseShader(shader);
        });
        var left = Pixel(pixels, 1, 8); var right = Pixel(pixels, 14, 8);
        Assert.True(left[0] > 200 && left[1] < 5 && left[2] < 50);
        Assert.True(right[2] > 200 && right[0] < 50);
        Assert.Throws<ArgumentException>(() => host.Submit(frame, () => renderer.RenderShader(shader, quad, indices, default, 0)));
        Assert.Equal((nuint)0, renderer.CompileShader("unsupported", parameters));
    }

    [Fact]
    public void CreationShaderMatchesReferenceAndCapturesFrameState()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var parameters = new RmlShaderParameters(false, default, default, default, default, 0, "creation", new(16, 16), []);
        Assert.Equal((nuint)0, renderer.CompileShader("shader", parameters with { Value = "unknown" }));
        Assert.Equal((nuint)0, renderer.CompileShader("shader", parameters with { Dimensions = new(0, 16) }));
        Assert.Equal((nuint)0, renderer.CompileShader("shader", parameters with { Dimensions = new(float.NaN, 16) }));
        var shader = renderer.CompileShader("shader", parameters);
        Assert.NotEqual((nuint)0, shader);
        RmlVertex[] quad = [new(new(0, 0), new(0, 0, 0, 128), new(0, 0)), new(new(16, 0), new(0, 0, 0, 128), new(1, 0)),
            new(new(16, 16), new(0, 0, 0, 128), new(1, 1)), new(new(0, 16), new(0, 0, 0, 128), new(0, 1))];
        int[] indices = [0, 1, 2, 0, 2, 3];
        Assert.Throws<InvalidOperationException>(() => renderer.RenderShader(shader, quad, indices, default, 0, 1.25));
        var pixels = host.Submit(frame, () =>
        {
            renderer.SetScissor(new(0, 0, 12, 16));
            renderer.RenderShader(shader, quad, indices, default, 0, 1.25);
            renderer.ReleaseShader(shader);
        });
        var actual = Pixel(pixels, 3, 5);
        var expected = CreationReference(new(3.5f / 16, 5.5f / 16), 1.25f, Vector2.One);
        for (int i = 0; i < 3; i++) Assert.InRange(Math.Abs(actual[i] - expected[i]), 0, 3);
        Assert.InRange(actual[3], (byte)127, (byte)129);
        Assert.Equal(new byte[4], Pixel(pixels, 13, 5));
        Assert.Throws<ArgumentException>(() => host.Submit(frame, () => renderer.RenderShader(shader, quad, indices, default, 0, 1)));
    }

    [Fact]
    public void RmlCreationDecoratorUsesTheSystemClock()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var clock = new TestClock();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).WithSystemInterface(clock).Build();
        using var context = ui.CreateContext("vulkan-creation", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; }
            #effect { display: block; width: 16px; height: 16px; decorator: shader("creation"); }
            </style></head><body><div id="effect"></div></body></rml>
            """).Show();
        clock.Seconds = 0;
        context.Update();
        var first = host.Submit(frame, () => context.Render());
        clock.Seconds = 1.25;
        context.Update();
        var second = host.Submit(frame, () => context.Render());
        Assert.Equal((byte)255, Pixel(first, 3, 5)[3]);
        Assert.Equal((byte)255, Pixel(second, 3, 5)[3]);
        Assert.NotEqual(Pixel(first, 3, 5), Pixel(second, 3, 5));
        Assert.Equal(new byte[4], Pixel(second, 20, 5));
    }

    [Fact]
    public void CreationShaderRespectsStencilClipMask()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var shader = renderer.CompileShader("shader", new(false, default, default, default, default, 0, "creation", new(16, 16), []));
        Assert.NotEqual((nuint)0, shader);
        var white = new RmlColor(255, 255, 255);
        var pixels = host.Submit(frame, () =>
        {
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, Quad(4, 4, 8, 8, white), QuadIndices, default);
            renderer.RenderShader(shader, Quad(0, 0, 16, 16, white), QuadIndices, default, 0, .5);
            renderer.EnableClipMask(false);
        });
        Assert.Equal((byte)255, Pixel(pixels, 6, 6)[3]);
        Assert.Equal(new byte[4], Pixel(pixels, 2, 6));
        renderer.ReleaseShader(shader);
    }

    private sealed class TestClock : IRmlSystemInterface
    {
        public double Seconds { get; set; }
        public double? GetElapsedTime() => Seconds;
    }

    private static byte[] CreationReference(Vector2 uv, float time, Vector2 dimensions)
    {
        var p = uv - new Vector2(.5f);
        p.X *= dimensions.X / dimensions.Y;
        var length = MathF.Max(p.Length(), .000001f);
        var result = new byte[3];
        for (int i = 0; i < 3; i++)
        {
            float z = time + i * .07f;
            var sample = uv + p / length * ((MathF.Sin(z) + 1) * MathF.Abs(MathF.Sin(length * 9 - z - z)));
            sample = new(sample.X - MathF.Floor(sample.X) - .5f, sample.Y - MathF.Floor(sample.Y) - .5f);
            var value = .01f / MathF.Max(sample.Length(), .000001f) / length;
            result[i] = (byte)Math.Clamp((int)MathF.Round(value * 255), 0, 255);
        }
        return result;
    }

    [Theory]
    [InlineData("radial-gradient")]
    [InlineData("conic-gradient")]
    public void RadialAndConicGradientsProduceExpectedPixels(string name)
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, new(.5f, .5f), new(.5f, .5f), 0, "", Vector2.One,
            [new(0, new(255, 0, 0)), new(1, new(0, 0, 255))]);
        var shader = renderer.CompileShader(name, parameters);
        Assert.NotEqual((nuint)0, shader);
        RmlVertex[] quad = [new(new(0, 0), new(255, 255, 255), new(0, 0)), new(new(16, 0), new(255, 255, 255), new(1, 0)),
            new(new(16, 16), new(255, 255, 255), new(1, 1)), new(new(0, 16), new(255, 255, 255), new(0, 1))];
        var pixels = host.Submit(frame, () => renderer.RenderShader(shader, quad, [0, 1, 2, 0, 2, 3], default, 0));
        if (name == "radial-gradient")
        {
            Assert.True(Pixel(pixels, 8, 8)[0] > Pixel(pixels, 8, 8)[2]);
            Assert.True(Pixel(pixels, 1, 1)[2] > Pixel(pixels, 1, 1)[0]);
        }
        else
        {
            Assert.True(Pixel(pixels, 12, 8)[0] > Pixel(pixels, 12, 8)[2]);
            Assert.True(Pixel(pixels, 3, 8)[2] > Pixel(pixels, 3, 8)[0]);
        }
        renderer.ReleaseShader(shader);
    }

    [Fact]
    public void RepeatingGradientsPreservePremultipliedStops()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var parameters = new RmlShaderParameters(true, Vector2.Zero, new(.25f, 0), Vector2.Zero, Vector2.One, 0, "", Vector2.One,
            [new(0, new(128, 0, 0, 128)), new(1, new(0, 0, 0, 0))]);
        var shader = renderer.CompileShader("linear-gradient", parameters);
        RmlVertex[] quad = [new(new(0, 0), new(255, 255, 255), new(0, 0)), new(new(16, 0), new(255, 255, 255), new(1, 0)),
            new(new(16, 16), new(255, 255, 255), new(1, 1)), new(new(0, 16), new(255, 255, 255), new(0, 1))];
        var pixels = host.Submit(frame, () => renderer.RenderShader(shader, quad, [0, 1, 2, 0, 2, 3], default, 0));
        var first = Pixel(pixels, 1, 8); var second = Pixel(pixels, 5, 8);
        Assert.InRange(Math.Abs(first[0] - second[0]), 0, 1);
        Assert.InRange(Math.Abs(first[3] - second[3]), 0, 1);
        Assert.InRange(first[0], (byte)80, (byte)95);
        Assert.Equal(first[0], first[3]);
        renderer.ReleaseShader(shader);
    }

    [Fact]
    public void RmlContextRendersGradientIntoHostRenderPass()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("vulkan-gradient", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; }
            #gradient { display:block; width:16px; height:16px; decorator: linear-gradient(to right, red, blue); }
            </style></head><body><div id="gradient"></div></body></rml>
            """).Show();
        context.Update();
        var pixels = host.Submit(frame, () => context.Render());
        var left = Pixel(pixels, 1, 8); var right = Pixel(pixels, 14, 8);
        Assert.True(left[0] > left[2] && left[3] == 255, $"Left: {Convert.ToHexString(left)}");
        Assert.True(right[2] > right[0] && right[3] == 255, $"Right: {Convert.ToHexString(right)}");
        Assert.Equal(new byte[4], Pixel(pixels, 20, 8));
    }

    [Theory]
    [InlineData("radial-gradient")]
    [InlineData("conic-gradient")]
    public void RepeatingRadialAndConicGradientsRepeatTheirStopInterval(string name)
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var center = name == "conic-gradient" ? new Vector2(8.5f / 16, 8.5f / 16) : Vector2.Zero;
        var parameters = new RmlShaderParameters(true, Vector2.Zero, Vector2.UnitX, center, new(.25f, .25f), MathF.PI / 4, "", Vector2.One,
            [new(0, new(255, 0, 0)), new(.25f, new(0, 0, 255))]);
        var shader = renderer.CompileShader(name, parameters);
        Assert.NotEqual((nuint)0, shader);
        float bottomV = name == "radial-gradient" ? 0 : 1;
        RmlVertex[] quad = [new(new(0, 0), new(255, 255, 255), new(0, 0)), new(new(16, 0), new(255, 255, 255), new(1, 0)),
            new(new(16, 16), new(255, 255, 255), new(1, bottomV)), new(new(0, 16), new(255, 255, 255), new(0, bottomV))];
        var pixels = host.Submit(frame, () => renderer.RenderShader(shader, quad, [0, 1, 2, 0, 2, 3], default, 0));
        var first = name == "radial-gradient" ? Pixel(pixels, 1, 8) : Pixel(pixels, 12, 8);
        var second = name == "radial-gradient" ? Pixel(pixels, 2, 8) : Pixel(pixels, 8, 12);
        Assert.InRange(Math.Abs(first[0] - second[0]), 0, 2);
        Assert.InRange(Math.Abs(first[2] - second[2]), 0, 2);
        renderer.ReleaseShader(shader);
    }

    [Fact]
    public void GradientSupportsSixteenStopsAndRejectsInvalidInputs()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        RmlColorStop[] stops = Enumerable.Range(0, 16)
            .Select(i => new RmlColorStop(i / 15f, i < 8 ? new(255, 0, 0) : new(0, 0, 255))).ToArray();
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, Vector2.Zero, Vector2.One, 0, "", Vector2.One, stops);
        var shader = renderer.CompileShader("linear-gradient", parameters);
        RmlVertex[] quad = [new(new(0, 0), new(255, 255, 255), new(0, 0)), new(new(16, 0), new(255, 255, 255), new(1, 0)),
            new(new(16, 16), new(255, 255, 255), new(1, 1)), new(new(0, 16), new(255, 255, 255), new(0, 1))];
        var pixels = host.Submit(frame, () => renderer.RenderShader(shader, quad, [0, 1, 2, 0, 2, 3], default, 0));
        Assert.True(Pixel(pixels, 2, 8)[0] > 240);
        Assert.True(Pixel(pixels, 14, 8)[2] > 240);
        renderer.ReleaseShader(shader);
        Assert.Equal((nuint)0, renderer.CompileShader("linear-gradient", parameters with { P1 = Vector2.Zero }));
        Assert.Equal((nuint)0, renderer.CompileShader("radial-gradient", parameters with { Radius = Vector2.Zero }));
        Assert.Equal((nuint)0, renderer.CompileShader("linear-gradient", parameters with { ColorStops = [] }));
        Assert.Equal((nuint)0, renderer.CompileShader("linear-gradient", parameters with { Repeating = true, ColorStops = [new(0, default), new(0, default)] }));
    }

    [Fact]
    public void SeparateFramesKeepTheirOwnGradientUniformsUntilSubmission()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var firstFrame = renderer.CreateFrame();
        using var secondFrame = renderer.CreateFrame();
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, Vector2.Zero, Vector2.One, 0, "", Vector2.One,
            [new(0, new(255, 0, 0)), new(1, new(255, 0, 0))]);
        var red = renderer.CompileShader("linear-gradient", parameters);
        var blue = renderer.CompileShader("linear-gradient", parameters with { ColorStops = [new(0, new(0, 0, 255)), new(1, new(0, 0, 255))] });
        RmlVertex[] quad = [new(new(0, 0), new(255, 255, 255), new(0, 0)), new(new(16, 0), new(255, 255, 255), new(1, 0)),
            new(new(16, 16), new(255, 255, 255), new(1, 1)), new(new(0, 16), new(255, 255, 255), new(0, 1))];
        int[] indices = [0, 1, 2, 0, 2, 3];
        var (first, second) = host.SubmitPair(firstFrame, secondFrame,
            () => renderer.RenderShader(red, quad, indices, default, 0),
            () => { renderer.RenderShader(blue, quad, indices, default, 0); renderer.ReleaseShader(red); renderer.ReleaseShader(blue); });
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(first, 4, 4));
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel(second, 4, 4));
    }

    [Fact]
    public void GradientRespectsTranslationTransformAndScissor()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, Vector2.Zero, Vector2.One, 0, "", Vector2.One,
            [new(0, new(255, 0, 0)), new(1, new(255, 0, 0))]);
        var shader = renderer.CompileShader("linear-gradient", parameters);
        RmlVertex[] quad = [new(new(0, 0), new(255, 255, 255), new(0, 0)), new(new(8, 0), new(255, 255, 255), new(1, 0)),
            new(new(8, 8), new(255, 255, 255), new(1, 1)), new(new(0, 8), new(255, 255, 255), new(0, 1))];
        var pixels = host.Submit(frame, () =>
        {
            renderer.SetTransform(Matrix4x4.CreateTranslation(4, 4, 0));
            renderer.SetScissor(new RmlClip(8, 6, 4, 6));
            renderer.RenderShader(shader, quad, [0, 1, 2, 0, 2, 3], new(2, 2), 0);
        });
        Assert.Equal(new byte[4], Pixel(pixels, 7, 7));
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 9, 7));
        Assert.Equal(new byte[4], Pixel(pixels, 12, 7));
        renderer.ReleaseShader(shader);
    }

    private static byte[] Pixel(byte[] pixels, int x, int y)
    {
        var offset = (y * 32 + x) * 4;
        return pixels[offset..(offset + 4)];
    }

    private static RmlVertex[] Quad(float x, float y, float width, float height, RmlColor color) =>
    [new(new(x, y), color, new(0, 0)), new(new(x + width, y), color, new(1, 0)),
     new(new(x + width, y + height), color, new(1, 1)), new(new(x, y + height), color, new(0, 1))];

    private static readonly int[] QuadIndices = [0, 1, 2, 0, 2, 3];

    [Fact]
    public void StencilIsOptionalAndDisabledWithoutAnAttachment()
    {
        using var host = new OffscreenHost();
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass);
        using var frame = renderer.CreateFrame();
        Assert.False(renderer.Capabilities.HasFlag(RmlRendererCapabilities.ClipMask));
        var pixels = host.Submit(frame, () =>
        {
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, Quad(0, 0, 4, 4, new(255, 255, 255)), QuadIndices, default);
            renderer.Draw(Quad(0, 0, 16, 16, new(255, 0, 0)), QuadIndices, default, 0);
            renderer.EnableClipMask(false);
        });
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 10, 10));
    }

    [Fact]
    public void StencilMaskRejectsInvalidSequenceAndGeometry()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var geometry = Quad(0, 0, 8, 8, new(255, 255, 255));
        Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, geometry, QuadIndices, default));
        renderer.EnableClipMask(true);
        Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, geometry, QuadIndices, default));
        var pixels = host.Submit(frame, () =>
        {
            Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, geometry, QuadIndices, default));
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderToClipMask((RmlClipMaskOperation)99, geometry, QuadIndices, default));
            Assert.Throws<ArgumentException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, geometry, [0, 1], default));
            Assert.Throws<ArgumentOutOfRangeException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Set, geometry, [0, 1, 4], default));
            Assert.Throws<InvalidOperationException>(() => renderer.Draw(geometry, QuadIndices, default, 0));
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, geometry, QuadIndices, default);
            renderer.Draw(geometry, QuadIndices, default, 0);
            renderer.EnableClipMask(false);
        });
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(pixels, 2, 2));
        Assert.Equal(new byte[4], Pixel(pixels, 10, 10));
    }

    [Fact]
    public void StencilIntersectionLimitCanBeResetBySettingANewMask()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var geometry = Quad(0, 0, 8, 8, new(255, 255, 255));
        var pixels = host.Submit(frame, () =>
        {
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, geometry, QuadIndices, default);
            for (int i = 0; i < 254; i++)
                renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, geometry, QuadIndices, default);
            Assert.Throws<InvalidOperationException>(() => renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, geometry, QuadIndices, default));
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, geometry, QuadIndices, default);
            renderer.Draw(geometry, QuadIndices, default, 0);
            renderer.EnableClipMask(false);
        });
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(pixels, 2, 2));
        Assert.Equal(new byte[4], Pixel(pixels, 10, 10));
    }

    [Fact]
    public void StencilMaskSetAndIntersectApplyTransformsAndCanBeDisabled()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        Assert.True(renderer.Capabilities.HasFlag(RmlRendererCapabilities.ClipMask));
        var white = new RmlColor(255, 255, 255);
        var pixels = host.Submit(frame, () =>
        {
            renderer.EnableClipMask(true);
            renderer.SetTransform(Matrix4x4.CreateTranslation(4, 4, 0));
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, Quad(0, 0, 20, 20, white), QuadIndices, new(2, 0));
            renderer.SetTransform(Matrix4x4.Identity);
            renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, Quad(10, 0, 12, 16, white), QuadIndices, default);
            renderer.Draw(Quad(0, 0, 32, 32, new(255, 0, 0)), QuadIndices, default, 0);
            renderer.EnableClipMask(false);
            renderer.Draw(Quad(24, 24, 8, 8, new(0, 0, 255)), QuadIndices, default, 0);
        });
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 12, 8));
        Assert.Equal(new byte[4], Pixel(pixels, 8, 8));
        Assert.Equal(new byte[4], Pixel(pixels, 12, 18));
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel(pixels, 28, 28));
    }

    [Fact]
    public void OverlappingTrianglesIntersectTheExistingMaskOnlyOncePerPixel()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var white = new RmlColor(255, 255, 255);
        var pixels = host.Submit(frame, () =>
        {
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, Quad(0, 0, 16, 16, white), QuadIndices, default);
            renderer.RenderToClipMask(RmlClipMaskOperation.Intersect, Quad(8, 0, 16, 16, white),
                [.. QuadIndices, .. QuadIndices], default);
            renderer.Draw(Quad(0, 0, 32, 32, white), QuadIndices, default, 0);
            renderer.EnableClipMask(false);
        });
        Assert.Equal(new byte[4], Pixel(pixels, 4, 7));
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(pixels, 12, 7));
        Assert.Equal(new byte[4], Pixel(pixels, 20, 7));
    }

    [Fact]
    public void InverseAndEmptyMasksHonorScissorAndClearOnlyStencil()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var white = new RmlColor(255, 255, 255);
        var pixels = host.Submit(frame, () =>
        {
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.SetInverse, Quad(4, 4, 8, 8, white), QuadIndices, default);
            renderer.Draw(Quad(0, 0, 16, 16, new(0, 255, 0)), QuadIndices, default, 0);
            renderer.SetScissor(new RmlClip(16, 0, 16, 16));
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, [], [], default);
            renderer.Draw(Quad(16, 0, 16, 16, new(0, 0, 255)), QuadIndices, default, 0);
            renderer.RenderToClipMask(RmlClipMaskOperation.SetInverse, [], [], default);
            renderer.Draw(Quad(16, 0, 16, 16, new(255, 0, 0)), QuadIndices, default, 0);
            renderer.EnableClipMask(false);
            renderer.SetScissor(null);
        });
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, Pixel(pixels, 2, 2));
        Assert.Equal(new byte[4], Pixel(pixels, 6, 6));
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 20, 5));
        Assert.Equal(new byte[4], Pixel(pixels, 20, 20));
    }

    [Fact]
    public void StencilClipsTexturedAndGradientPipelines()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        var texture = renderer.GenerateTexture([0, 255, 0, 255], 1, 1);
        var parameters = new RmlShaderParameters(false, Vector2.Zero, Vector2.UnitX, Vector2.Zero, Vector2.One, 0, "", Vector2.One,
            [new(0, new(0, 0, 255)), new(1, new(0, 0, 255))]);
        var shader = renderer.CompileShader("linear-gradient", parameters);
        var white = new RmlColor(255, 255, 255);
        var pixels = host.Submit(frame, () =>
        {
            renderer.EnableClipMask(true);
            renderer.RenderToClipMask(RmlClipMaskOperation.Set, Quad(4, 4, 16, 8, white), QuadIndices, default);
            renderer.Draw(Quad(0, 0, 12, 16, white), QuadIndices, default, texture);
            renderer.RenderShader(shader, Quad(12, 0, 12, 16, white), QuadIndices, default, 0);
            renderer.EnableClipMask(false);
        });
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, Pixel(pixels, 6, 6));
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel(pixels, 16, 6));
        Assert.Equal(new byte[4], Pixel(pixels, 2, 6));
        Assert.Equal(new byte[4], Pixel(pixels, 16, 2));
        renderer.ReleaseShader(shader);
        renderer.ReleaseTexture(texture);
    }

    [Fact]
    public void RmlRoundedOverflowUsesStencilAcrossFrames()
    {
        using var host = new OffscreenHost(stencil: true);
        using var renderer = new VulkanRenderer(host.Instance, host.Physical, host.Device, host.Pass, enableStencilClipMask: true);
        using var frame = renderer.CreateFrame();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("vulkan-stencil", 32, 32);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; }
            #clip { display:block; width:16px; height:16px; border-radius:8px; overflow:hidden; }
            #fill { display:block; width:16px; height:16px; background-color:red; }
            </style></head><body><div id="clip"><div id="fill"></div></div></body></rml>
            """).Show();
        context.Update();
        for (int i = 0; i < 2; i++)
        {
            var pixels = host.Submit(frame, () => context.Render());
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(pixels, 8, 8));
            Assert.Equal(new byte[4], Pixel(pixels, 0, 0));
            Assert.Equal(new byte[4], Pixel(pixels, 20, 8));
        }
    }
}

// A tiny external Vulkan host. The renderer does not own any of these objects.
internal sealed unsafe class OffscreenHost : IDisposable
{
    internal readonly VkInstance Instance;
    internal readonly VkPhysicalDevice Physical;
    internal readonly VkDevice Device;
    internal readonly VkRenderPass Pass;
    private readonly VkInstanceApi _instance;
    private readonly VkDeviceApi _api;
    private readonly VkQueue _queue;
    private readonly VkCommandPool _pool;
    private readonly VkCommandBuffer _cmd;
    private readonly VkImage _image;
    private readonly VkDeviceMemory _imageMemory;
    private readonly VkImageView _view;
    private readonly VkImage _stencilImage;
    private readonly VkDeviceMemory _stencilMemory;
    private readonly VkImageView _stencilView;
    private readonly bool _hasStencil;
    private readonly VkFramebuffer _framebuffer;
    private readonly VkBuffer _buffer;
    private readonly VkDeviceMemory _bufferMemory;
    private const int Bytes = 32 * 32 * 4;

    private static void Check(VkResult result) => Assert.Equal(VkResult.Success, result);

    public OffscreenHost(bool stencil = false)
    {
        _hasStencil = stencil;
        try
        {
            if (vkInitialize() != VkResult.Success) Assert.Skip("No Vulkan loader available.");
        }
        catch (DllNotFoundException) { Assert.Skip("No Vulkan loader available."); }
        catch (EntryPointNotFoundException) { Assert.Skip("The Vulkan loader has no required entry point."); }
        VkInstanceCreateInfo instance = new();
        var result = vkCreateInstance(&instance, out Instance);
        if (result == VkResult.ErrorIncompatibleDriver)
        {
            vkShutdown();
            Assert.Skip("No Vulkan driver available.");
        }
        Check(result);
        _instance = GetApi(Instance);
        uint count;
        Check(_instance.vkEnumeratePhysicalDevices(&count, null));
        if (count == 0)
        {
            _instance.vkDestroyInstance();
            vkShutdown();
            Assert.Skip("No Vulkan physical device.");
        }
        var devices = new VkPhysicalDevice[count];
        fixed (VkPhysicalDevice* p = devices)
            Check(_instance.vkEnumeratePhysicalDevices(&count, p));
        Physical = devices[0];
        _instance.vkGetPhysicalDeviceQueueFamilyProperties(Physical, &count, null);
        var queues = new VkQueueFamilyProperties[count];
        fixed (VkQueueFamilyProperties* q = queues)
            _instance.vkGetPhysicalDeviceQueueFamilyProperties(Physical, &count, q);
        uint family = checked((uint)Array.FindIndex(queues, q => q.queueFlags.HasFlag(VkQueueFlags.Graphics)));
        float priority = 1;
        VkDeviceQueueCreateInfo queue = new() { queueCount = 1, queueFamilyIndex = family, pQueuePriorities = &priority };
        VkDeviceCreateInfo device = new() { queueCreateInfoCount = 1, pQueueCreateInfos = &queue };
        Check(_instance.vkCreateDevice(Physical, &device, out Device));
        _api = GetApi(Instance, Device);
        _api.vkGetDeviceQueue(family, 0, out _queue);
        Check(_api.vkCreateCommandPool(family, out _pool));
        VkCommandBufferAllocateInfo alloc = new() { commandBufferCount = 1, commandPool = _pool };
        VkCommandBuffer cmd;
        Check(_api.vkAllocateCommandBuffers(&alloc, &cmd));
        _cmd = cmd;

        VkImageCreateInfo image = new()
        {
            imageType = VkImageType.Image2D, extent = new(32, 32, 1), format = VkFormat.R8G8B8A8Unorm,
            mipLevels = 1, arrayLayers = 1, samples = VkSampleCountFlags.Count1,
            usage = VkImageUsageFlags.ColorAttachment | VkImageUsageFlags.TransferSrc
        };
        Check(_api.vkCreateImage(&image, out _image));
        _api.vkGetImageMemoryRequirements(_image, out var requirement);
        _imageMemory = Allocate(requirement, VkMemoryPropertyFlags.DeviceLocal);
        Check(_api.vkBindImageMemory(_image, _imageMemory, 0));
        VkImageViewCreateInfo view = new()
        {
            image = _image, viewType = VkImageViewType.Image2D, format = image.format,
            subresourceRange = new(VkImageAspectFlags.Color, 0, 1, 0, 1)
        };
        Check(_api.vkCreateImageView(&view, out _view));
        VkAttachmentDescription color = new()
        {
            format = image.format, samples = image.samples, loadOp = VkAttachmentLoadOp.Clear, storeOp = VkAttachmentStoreOp.Store,
            finalLayout = VkImageLayout.TransferSrcOptimal
        };
        VkAttachmentReference attachment = new() { layout = VkImageLayout.ColorAttachmentOptimal };
        VkSubpassDescription subpass = new() { colorAttachmentCount = 1, pColorAttachments = &attachment };
        VkAttachmentDescription* attachments = stackalloc VkAttachmentDescription[2];
        attachments[0] = color;
        VkImageView* views = stackalloc VkImageView[2];
        views[0] = _view;
        VkAttachmentReference stencilReference = new() { attachment = 1, layout = VkImageLayout.DepthStencilAttachmentOptimal };
        if (stencil)
        {
            VkFormat stencilFormat = VkFormat.Undefined;
            foreach (var candidate in new[] { VkFormat.D24UnormS8Uint, VkFormat.D32SfloatS8Uint })
            {
                _instance.vkGetPhysicalDeviceFormatProperties(Physical, candidate, out var properties);
                if ((properties.optimalTilingFeatures & VkFormatFeatureFlags.DepthStencilAttachment) != 0) { stencilFormat = candidate; break; }
            }
            if (stencilFormat == VkFormat.Undefined)
            {
                Dispose();
                Assert.Skip("No supported 8-bit depth/stencil attachment format.");
            }
            VkImageCreateInfo stencilImage = new()
            {
                imageType = VkImageType.Image2D, extent = new(32, 32, 1), format = stencilFormat,
                mipLevels = 1, arrayLayers = 1, samples = VkSampleCountFlags.Count1,
                usage = VkImageUsageFlags.DepthStencilAttachment
            };
            Check(_api.vkCreateImage(&stencilImage, out _stencilImage));
            _api.vkGetImageMemoryRequirements(_stencilImage, out var stencilRequirement);
            _stencilMemory = Allocate(stencilRequirement, VkMemoryPropertyFlags.DeviceLocal);
            Check(_api.vkBindImageMemory(_stencilImage, _stencilMemory, 0));
            VkImageViewCreateInfo stencilView = new()
            {
                image = _stencilImage, viewType = VkImageViewType.Image2D, format = stencilFormat,
                subresourceRange = new(VkImageAspectFlags.Depth | VkImageAspectFlags.Stencil, 0, 1, 0, 1)
            };
            Check(_api.vkCreateImageView(&stencilView, out _stencilView));
            views[1] = _stencilView;
            attachments[1] = new VkAttachmentDescription
            {
                format = stencilFormat, samples = VkSampleCountFlags.Count1,
                loadOp = VkAttachmentLoadOp.DontCare, storeOp = VkAttachmentStoreOp.DontCare,
                stencilLoadOp = VkAttachmentLoadOp.Clear, stencilStoreOp = VkAttachmentStoreOp.DontCare,
                finalLayout = VkImageLayout.DepthStencilAttachmentOptimal
            };
            subpass.pDepthStencilAttachment = &stencilReference;
        }
        VkRenderPassCreateInfo pass = new()
        {
            attachmentCount = stencil ? 2u : 1u, pAttachments = attachments, subpassCount = 1, pSubpasses = &subpass
        };
        Check(_api.vkCreateRenderPass(&pass, out Pass));
        VkFramebufferCreateInfo framebuffer = new()
        {
            renderPass = Pass, attachmentCount = stencil ? 2u : 1u, pAttachments = views, width = 32, height = 32, layers = 1
        };
        Check(_api.vkCreateFramebuffer(&framebuffer, out _framebuffer));
        VkBufferCreateInfo buffer = new() { size = Bytes, usage = VkBufferUsageFlags.TransferDst };
        Check(_api.vkCreateBuffer(&buffer, out _buffer));
        _api.vkGetBufferMemoryRequirements(_buffer, out requirement);
        _bufferMemory = Allocate(requirement, VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent);
        Check(_api.vkBindBufferMemory(_buffer, _bufferMemory, 0));
    }

    private VkDeviceMemory Allocate(VkMemoryRequirements requirements, VkMemoryPropertyFlags flags)
    {
        _instance.vkGetPhysicalDeviceMemoryProperties(Physical, out var memory);
        for (int i = 0; i < memory.memoryTypeCount; i++)
        {
            if ((requirements.memoryTypeBits & (1u << i)) == 0 || !memory.memoryTypes[i].propertyFlags.HasFlag(flags))
                continue;
            VkMemoryAllocateInfo info = new() { allocationSize = requirements.size, memoryTypeIndex = (uint)i };
            Check(_api.vkAllocateMemory(&info, out var result));
            return result;
        }
        throw new NotSupportedException($"No matching memory type for {flags}.");
    }

    internal byte[] Submit(VulkanFrame frame, Action render, int width = 32, int height = 32)
    {
        Check(_api.vkResetCommandPool(_pool, 0));
        VkCommandBufferBeginInfo begin = new();
        Check(_api.vkBeginCommandBuffer(_cmd, &begin));
        frame.Prepare(_cmd, width, height, render);
        RecordAndCopy(_cmd, frame);
        return SubmitRecorded(_cmd);
    }

    internal (byte[] First, byte[] Second) SubmitPair(VulkanFrame first, VulkanFrame second, Action firstRender, Action secondRender)
    {
        Check(_api.vkResetCommandPool(_pool, 0));
        VkCommandBufferAllocateInfo allocation = new() { commandBufferCount = 1, commandPool = _pool };
        VkCommandBuffer extra;
        Check(_api.vkAllocateCommandBuffers(&allocation, &extra));
        VkCommandBufferBeginInfo begin = new();
        Check(_api.vkBeginCommandBuffer(_cmd, &begin));
        first.Prepare(_cmd, 32, 32, firstRender);
        Check(_api.vkBeginCommandBuffer(extra, &begin));
        second.Prepare(extra, 32, 32, secondRender);
        RecordAndCopy(_cmd, first);
        RecordAndCopy(extra, second);
        var firstPixels = SubmitRecorded(_cmd);
        var secondPixels = SubmitRecorded(extra);
        return (firstPixels, secondPixels);
    }

    private void RecordAndCopy(VkCommandBuffer command, VulkanFrame frame)
    {
        VkClearValue* clears = stackalloc VkClearValue[2];
        clears[0] = new(0, 0, 0, 0);
        clears[1] = new(1, 0u);
        VkRenderPassBeginInfo pass = new()
        {
            renderPass = Pass, framebuffer = _framebuffer, renderArea = new(0, 0, 32, 32),
            clearValueCount = _hasStencil ? 2u : 1u, pClearValues = clears
        };
        _api.vkCmdBeginRenderPass(command, &pass, VkSubpassContents.Inline);
        frame.RecordDraws();
        _api.vkCmdEndRenderPass(command);
        VkMemoryBarrier barrier = new() { srcAccessMask = VkAccessFlags.ColorAttachmentWrite, dstAccessMask = VkAccessFlags.TransferRead };
        _api.vkCmdPipelineBarrier(command, VkPipelineStageFlags.ColorAttachmentOutput, VkPipelineStageFlags.Transfer, 0, 1, &barrier, 0, null, 0, null);
        VkBufferImageCopy copy = new() { imageSubresource = new(VkImageAspectFlags.Color, 0, 0, 1), imageExtent = new(32, 32, 1) };
        _api.vkCmdCopyImageToBuffer(command, _image, VkImageLayout.TransferSrcOptimal, _buffer, 1, &copy);
        barrier.srcAccessMask = VkAccessFlags.TransferWrite;
        barrier.dstAccessMask = VkAccessFlags.HostRead;
        _api.vkCmdPipelineBarrier(command, VkPipelineStageFlags.Transfer, VkPipelineStageFlags.Host, 0, 1, &barrier, 0, null, 0, null);
        Check(_api.vkEndCommandBuffer(command));
    }

    private byte[] SubmitRecorded(VkCommandBuffer command)
    {
        VkSubmitInfo submit = new() { commandBufferCount = 1, pCommandBuffers = &command };
        Check(_api.vkQueueSubmit(_queue, 1, &submit, default));
        Check(_api.vkDeviceWaitIdle());
        void* data;
        Check(_api.vkMapMemory(_bufferMemory, 0, Bytes, 0, &data));
        try { return new ReadOnlySpan<byte>(data, Bytes).ToArray(); }
        finally { _api.vkUnmapMemory(_bufferMemory); }
    }

    public void Dispose()
    {
        _api.vkDestroyBuffer(_buffer);
        _api.vkFreeMemory(_bufferMemory);
        _api.vkDestroyFramebuffer(_framebuffer);
        _api.vkDestroyRenderPass(Pass);
        _api.vkDestroyImageView(_view);
        _api.vkDestroyImage(_image);
        _api.vkFreeMemory(_imageMemory);
        _api.vkDestroyImageView(_stencilView);
        _api.vkDestroyImage(_stencilImage);
        _api.vkFreeMemory(_stencilMemory);
        _api.vkDestroyCommandPool(_pool);
        _api.vkDestroyDevice();
        _instance.vkDestroyInstance();
        vkShutdown();
    }
}
