using System.Numerics;

namespace RmlUiSharp.Tests;

[Collection("RmlUi")]
public sealed class NumericBoundaryTests
{
    [Theory]
    [InlineData("3e38deg", 3e38f)]
    [InlineData("-3e38deg", -3e38f)]
    public void RcssNumericParserPreservesFiniteAnglesAndDeclinesNonFiniteValues(string input, float expected)
    {
        using var ui = RmlUi.Create();
        var id = ui.RegisterStyleProperty("sweep-angle", "0deg", "angle");
        Assert.False(ui.TryParseProperty(id, "1e80deg", out _));
        Assert.False(ui.TryParseProperty(id, "-1e80deg", out _));
        Assert.True(ui.TryParseProperty(id, input, out var property));
        using (property) Assert.Equal(new RmlNumericValue(expected, RmlUnit.Deg), property.Value.NumericValue);
    }

    [Theory]
    [InlineData("filter", "1e38px")]
    [InlineData("backdrop-filter", "2e38px")]
    public void FilterInkIsClippedBeforeNarrowingToIntegerScissors(string property, string sigma)
    {
        var renderer = new ScissorRecorder();
        using var ui = RmlUi.CreateBuilder().WithRenderer(renderer).Build();
        using var context = ui.CreateContext("filter-numeric-bounds", 160, 100);
        using var document = context.LoadDocumentFromMemory($$"""
            <rml><head><style>
              body { margin: 0; }
              #box { display:block; position:absolute; left:20px; top:20px; width:30px; height:15px;
                     background-color:red; {{property}}:blur({{sigma}}); }
            </style></head><body><div id="box"/></body></rml>
            """).Show();
        context.Update().Render();
        Assert.Contains(new RmlClip(0, 0, 160, 100), renderer.Regions);
        Assert.All(renderer.Regions, clip =>
        {
            Assert.InRange(clip.X, 0, 160);
            Assert.InRange(clip.Y, 0, 100);
            Assert.InRange(clip.Width, 0, 160 - clip.X);
            Assert.InRange(clip.Height, 0, 100 - clip.Y);
        });
    }

    private sealed class ScissorRecorder : IRmlRenderer
    {
        private nuint _nextLayer;
        public List<RmlClip> Regions { get; } = [];
        public RmlRendererCapabilities Capabilities => RmlRendererCapabilities.Scissor | RmlRendererCapabilities.Layers | RmlRendererCapabilities.Filters;

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture) { }

        public nuint PushLayer() => ++_nextLayer;

        public void SetScissor(RmlClip? region)
        {
            if (region is { } clip) Regions.Add(clip);
        }
    }
}
