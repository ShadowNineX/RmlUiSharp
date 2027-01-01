using System.Numerics;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class LottieSchedulingTests
{
    [Fact]
    public void LottieSchedulesTheNextDisplayedFrameAndReleasesReplacedTextures()
    {
        const string animation = """
            {"v":"5.7.4","fr":8,"ip":0,"op":2,"w":16,"h":16,"layers":[
              {"ty":1,"ind":1,"ip":0,"op":3,"st":0,"sr":1,"sw":16,"sh":16,"sc":"#ff0000",
                "ks":{"o":{"a":1,"k":[{"t":0,"s":[100],"h":1},{"t":1,"s":[25],"h":1},{"t":2,"s":[50]}]},
                      "p":{"a":0,"k":[0,0,0]},"a":{"a":0,"k":[0,0,0]},"s":{"a":0,"k":[100,100,100]}}}]}
            """;
        var clock = new Clock();
        var renderer = new Renderer();
        using var ui = RmlUi.CreateBuilder().WithLottie().WithSystemInterface(clock).WithRenderer(renderer)
            .WithFileInterface(path => path == "frames.json" ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(animation)) : null)
            .Build();
        using var context = ui.CreateContext("lottie-deadlines", 100, 100);
        using var document = context.LoadDocumentFromMemory("""
            <rml><head><style>body { margin: 0; }</style></head>
            <body><lottie id="animation" src="frames.json" style="display: block; width: 16px; height: 16px;"/></body></rml>
            """).Show();

        context.Update().Render();
        // The extra update holds the clock still while the document settles.
        context.Update().Render();
        Assert.Equal(255, Assert.Single(renderer.Uploads).Alpha);
        Assert.Equal([1u, 1u], renderer.Draws);
        Assert.Empty(renderer.Releases);

        AdvanceToDeadline(0.0625);
        Assert.Equal(2, renderer.Uploads.Count);
        Assert.InRange(renderer.Uploads[1].Alpha, 62, 65);
        Assert.Equal(2u, renderer.Draws[^1]);
        Assert.Equal([1u], renderer.Releases);

        AdvanceToDeadline(0.125);
        Assert.Equal(3, renderer.Uploads.Count);
        Assert.InRange(renderer.Uploads[2].Alpha, 126, 129);
        Assert.Equal(3u, renderer.Draws[^1]);

        AdvanceToDeadline(0.0625);
        Assert.Equal((16, 16, (byte)255), renderer.Uploads[3]);
        Assert.Equal(4u, renderer.Draws[^1]);
        Assert.Equal([1u, 2u, 3u], renderer.Releases);

        document["animation"].SetStyle("width", "24px");
        context.Update().Render();
        Assert.Equal((24, 16, (byte)255), renderer.Uploads[4]);
        Assert.Equal(5u, renderer.Draws[^1]);
        Assert.Equal([1u, 2u, 3u, 4u], renderer.Releases);

        document.Hide();
        context.Update().Update();
        Assert.Equal(double.PositiveInfinity, context.NextUpdateDelay);
        document.Close();
        context.Update();
        Assert.Equal(5, renderer.Uploads.Count);
        Assert.Equal([1u, 2u, 3u, 4u, 5u], renderer.Releases);

        void AdvanceToDeadline(double expected)
        {
            var delay = context.NextUpdateDelay;
            Assert.Equal(expected, delay, precision: 12);
            clock.Now += delay;
            context.Update().Render();
        }
    }

    private sealed class Clock : IRmlSystemInterface
    {
        public double Now { get; set; } = 8;
        public double? GetElapsedTime() => Now;
    }

    private sealed class Renderer : IRmlRenderer
    {
        public List<(int Width, int Height, byte Alpha)> Uploads { get; } = [];
        public List<nuint> Draws { get; } = [];
        public List<nuint> Releases { get; } = [];

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            var center = 4 * (width * (height / 2) + width / 2);
            Uploads.Add((width, height, pixels[center + 3]));
            return (nuint)Uploads.Count;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (texture != 0) Draws.Add(texture);
        }

        public void ReleaseTexture(nuint texture) => Releases.Add(texture);
    }
}
