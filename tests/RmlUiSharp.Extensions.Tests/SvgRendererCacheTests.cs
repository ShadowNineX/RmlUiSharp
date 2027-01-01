using System.Numerics;

namespace RmlUiSharp.Extensions.Tests;

[Collection("RmlUi")]
public sealed class SvgRendererCacheTests
{
    [Fact]
    public void SharedSvgSourceKeepsTexturesAndDrawsWithTheirRenderManagers()
    {
        const string path = "views/icon.svg";
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="13" height="9"><rect width="13" height="9" fill="red"/></svg>
            """;
        const string icon = """<svg id="icon" src="icon.svg"/>""";
        var firstRenderer = new Renderer(31);
        var secondRenderer = new Renderer(71);
        var paths = new List<string>();
        using var ui = RmlUi.CreateBuilder().WithSvg().WithFileInterface(source =>
        {
            paths.Add(source);
            return source == path ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svg)) : null;
        }).Build();
        using var first = ui.CreateContext("svg-first", 120, 100, renderer: firstRenderer);
        using var second = ui.CreateContext("svg-second", 120, 100, renderer: secondRenderer);
        using var firstDocument = Load(first, icon);
        using var secondDocument = Load(second, icon + """
            <svg src="icon.svg"/><svg src="icon.svg" style="image-color: #80ff80;"/>
            """);
        Assert.False(first.GetRenderManager().SharesResourcesWith(second.GetRenderManager()));

        first.Update().Render();
        Assert.Equal([31u], firstRenderer.Uploads);
        Assert.Equal([31u], firstRenderer.Draws);
        Assert.Empty(secondRenderer.Draws);

        second.Update().Render();
        Assert.Equal([path], paths);
        Assert.Equal([31u], firstRenderer.Draws);
        Assert.Equal([71u], secondRenderer.Uploads);
        Assert.Equal([71u, 71u, 71u], secondRenderer.Draws);

        var detached = firstDocument.Root.RemoveChild(firstDocument["icon"]);
        Assert.True(detached.IsDetached);
        first.Dispose();
        ui.ReleaseRenderManagers();
        Assert.False(detached.IsAlive);
        Assert.Equal([31u], firstRenderer.Releases);
        Assert.Empty(secondRenderer.Releases);

        secondRenderer.Draws.Clear();
        second.Render();
        Assert.Equal([71u, 71u, 71u], secondRenderer.Draws);
        Assert.Equal([71u], secondRenderer.Uploads);
        Assert.Equal([path], paths);
        second.Dispose();
        Assert.Equal([31u], firstRenderer.Releases);
        Assert.Equal([71u], secondRenderer.Releases);

        static RmlDocument Load(RmlContext context, string contents) => context.LoadDocumentFromMemory($$"""
            <rml><head><style>
              body { margin: 0; }
              svg { display: block; width: 24px; height: 18px; }
            </style></head><body>{{contents}}</body></rml>
            """, "views/panel.rml").Show();
    }

    private sealed class Renderer(nuint firstHandle) : IRmlRenderer
    {
        public List<nuint> Uploads { get; } = [];
        public List<nuint> Draws { get; } = [];
        public List<nuint> Releases { get; } = [];

        public nuint GenerateTexture(ReadOnlySpan<byte> pixels, int width, int height)
        {
            var handle = firstHandle + (nuint)Uploads.Count;
            Uploads.Add(handle);
            return handle;
        }

        public void Draw(ReadOnlySpan<RmlVertex> vertices, ReadOnlySpan<int> indices, Vector2 translation, nuint texture)
        {
            if (texture != 0) Draws.Add(texture);
        }

        public void ReleaseTexture(nuint texture) => Releases.Add(texture);
    }
}
