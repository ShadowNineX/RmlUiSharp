using RmlUiSharp.Direct3D11;

namespace RmlUiSharp.Direct3D11.Tests;

[Collection("RmlUi")]
public sealed class RendererEffectTests
{
    [Theory]
    [InlineData("opacity(0.5) opacity(0.5)", 64, 0, 0)]
    [InlineData("brightness(0.5)", 128, 0, 0)]
    [InlineData("contrast(0.5)", 191, 64, 64)]
    [InlineData("invert(1)", 0, 255, 255)]
    [InlineData("grayscale(1)", 54, 54, 54)]
    [InlineData("sepia(1)", 100, 89, 69)]
    [InlineData("saturate(0)", 54, 54, 54)]
    [InlineData("hue-rotate(90deg)", 0, 91, 0)]
    public void FiltersTheElementWithoutChangingTheBackdrop(string effect, int red, int green, int blue)
    {
        RequiresWarp();
        using var graphics = new WarpTarget();
        Render(graphics, $"background-color:red; filter:{effect};");
        AssertPixel(graphics, 32, 32, red, green, blue);
        AssertPixel(graphics, 22, 32, 0, 0, 0);
    }

    [Theory]
    [InlineData(1, 255, 15)]
    [InlineData(3, 255, 94)]
    [InlineData(7, 149, 83)]
    public void SpreadsBlurHorizontallyAndVertically(int sigma, int center, int edge)
    {
        RequiresWarp();
        using var graphics = new WarpTarget();
        Render(graphics, $"background-color:red; filter:blur({sigma}px);");
        AssertPixel(graphics, 32, 32, center, 0, 0, tolerance: 8);
        AssertPixel(graphics, 22, 32, edge, 0, 0, tolerance: 8);
        AssertPixel(graphics, 32, 22, edge, 0, 0, tolerance: 8);
    }

    [Fact]
    public void LargeFiniteBlurMatchesTheSaturatedRadius()
    {
        RequiresWarp();
        using var saturated = new WarpTarget();
        Render(saturated, "background-color:red; filter:blur(3072px);", "#380000");
        using var beyond = new WarpTarget();
        Render(beyond, "background-color:red; filter:blur(4096px);", "#380000");
        Assert.Equal(saturated.ReadPixel(32, 32), beyond.ReadPixel(32, 32));
        Assert.Equal(saturated.ReadPixel(22, 32), beyond.ReadPixel(22, 32));
    }

    [Theory]
    [InlineData("lime 0px 8px 0px", 32, 42, 255)]
    [InlineData("lime -8px -8px 0px", 20, 20, 255)]
    [InlineData("lime 8px 0px 3px", 42, 32, 249)]
    public void PaintsTheDropShadowAtItsOffset(string shadow, int x, int y, int green)
    {
        RequiresWarp();
        using var graphics = new WarpTarget();
        Render(graphics, $"background-color:red; filter:drop-shadow({shadow});");
        AssertPixel(graphics, 32, 32, 255, 0, 0);
        AssertPixel(graphics, x, y, 0, green, 0, tolerance: 8);
        AssertPixel(graphics, 56, 56, 0, 0, 0);
    }

    [Fact]
    public void MasksWithAGradient()
    {
        RequiresWarp();
        using var graphics = new WarpTarget();
        Render(graphics, "background-color:red; mask-image:linear-gradient(to right, black 49%, transparent 51%);");
        AssertPixel(graphics, 26, 32, 255, 0, 0);
        AssertPixel(graphics, 38, 32, 0, 0, 0);
    }

    [Fact]
    public void CapturesTheBlurredBoxShadowAsATexture()
    {
        RequiresWarp();
        using var graphics = new WarpTarget();
        Render(graphics, "background-color:red; box-shadow:blue 8px 0px 2px 0px;");
        AssertPixel(graphics, 32, 32, 255, 0, 0);
        AssertPixel(graphics, 42, 32, 0, 0, 254);
        AssertPixel(graphics, 56, 56, 0, 0, 0);
    }

    [Fact]
    public void InvertsTheBackdropWithinTheFilteredElement()
    {
        RequiresWarp();
        using var graphics = new WarpTarget();
        Render(graphics, "backdrop-filter:invert(1);", "#380000");
        AssertPixel(graphics, 32, 32, 199, 255, 255);
        AssertPixel(graphics, 22, 32, 56, 0, 0);
    }

    private static void Render(WarpTarget graphics, string style, string backdrop = "black")
    {
        var renderer = new Direct3D11Renderer(graphics.Device);
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("warp-effects", 64, 64);
        using var document = context.LoadDocumentFromMemory($$"""
            <rml><head><style>
                body { margin: 0; width: 64px; height: 64px; background-color: {{backdrop}}; }
                #item { display: block; position: absolute; left: 24px; top: 24px; width: 16px; height: 16px; {{style}} }
            </style></head><body><div id="item"/></body></rml>
            """).Show();
        context.Update();
        renderer.BeginFrame(64, 64);
        context.Render();
        renderer.EndFrame(graphics.View);
    }

    private static void RequiresWarp()
    {
        if (!OperatingSystem.IsWindows()) Assert.Skip("Direct3D 11 WARP is available on Windows only.");
    }

    private static void AssertPixel(WarpTarget graphics, int x, int y, int red, int green, int blue, int tolerance = 2)
    {
        var pixel = graphics.ReadPixel(x, y);
        Assert.InRange((int)pixel.Red, red - tolerance, red + tolerance);
        Assert.InRange((int)pixel.Green, green - tolerance, green + tolerance);
        Assert.InRange((int)pixel.Blue, blue - tolerance, blue + tolerance);
        Assert.Equal(255, pixel.Alpha);
    }
}
